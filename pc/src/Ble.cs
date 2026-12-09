// 윈도우 기본 블루투스(WinRT)로 프린터 찾기 · 연결 · 보내기. 따로 깔 것이 없다.
// .NET Framework csc 로 빌드하므로 await 대신 Wait() 로 기다린다(모두 뒤쪽 스레드에서 부른다).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using Windows.Storage.Streams;

public class Found { public ulong Address; public string Name; public short Rssi; public bool HasService; public override string ToString() { return Name; } }

public class Ble : IDisposable
{
    static readonly string[] NameHints = { "memobird", "gugu", "gt1", "printer", "yd", "youdao", "口袋", "咕咕", "有道" };

    public static T Wait<T>(IAsyncOperation<T> op, int timeoutMs = 15000)
    {
        DateTime end = DateTime.Now.AddMilliseconds(timeoutMs);
        while (op.Status == AsyncStatus.Started)
        {
            if (DateTime.Now > end) { try { op.Cancel(); } catch { } throw new TimeoutException("블루투스 응답이 없습니다"); }
            Thread.Sleep(5);
        }
        if (op.Status == AsyncStatus.Error) throw op.ErrorCode;
        if (op.Status == AsyncStatus.Canceled) throw new OperationCanceledException();
        return op.GetResults();
    }

    public static bool HasAdapter()
    {
        try { BluetoothAdapter a = Wait(BluetoothAdapter.GetDefaultAsync(), 5000); return a != null && a.IsLowEnergySupported; }
        catch { return false; }
    }

    // seconds 동안 주변을 훑어 프린터로 보이는 것을 먼저 놓는다
    public static List<Found> Scan(int seconds, bool all)
    {
        Dictionary<ulong, Found> seen = new Dictionary<ulong, Found>();
        BluetoothLEAdvertisementWatcher w = new BluetoothLEAdvertisementWatcher();
        w.ScanningMode = BluetoothLEScanningMode.Active;
        w.Received += (s, e) =>
        {
            lock (seen)
            {
                Found f;
                if (!seen.TryGetValue(e.BluetoothAddress, out f)) { f = new Found { Address = e.BluetoothAddress, Name = "" }; seen[e.BluetoothAddress] = f; }
                if (!string.IsNullOrEmpty(e.Advertisement.LocalName)) f.Name = e.Advertisement.LocalName;
                f.Rssi = e.RawSignalStrengthInDBm;
                if (e.Advertisement.ServiceUuids.Contains(Proto.Service)) f.HasService = true;
            }
        };
        w.Start();
        Thread.Sleep(seconds * 1000);
        w.Stop();
        lock (seen)
        {
            return seen.Values
                .Where(f => all || f.HasService || NameHints.Any(h => f.Name.ToLowerInvariant().Contains(h)))
                .OrderByDescending(f => f.HasService).ThenByDescending(f => f.Rssi).ToList();
        }
    }

    BluetoothLEDevice dev;
    GattDeviceService svc;
    GattCharacteristic wr, nt;
    GattWriteOption wopt = GattWriteOption.WriteWithoutResponse;
    Proto.Reassembler rx = new Proto.Reassembler();
    List<byte[]> frames = new List<byte[]>();
    public int Chunk = 180;
    public event Action<byte[]> OnFrame;
    public event Action OnLost;
    public string Name { get { return dev == null ? "" : dev.Name; } }
    public bool Connected { get { return dev != null && dev.ConnectionStatus == BluetoothConnectionStatus.Connected; } }

    public void Connect(ulong address)
    {
        dev = Wait(BluetoothLEDevice.FromBluetoothAddressAsync(address));
        if (dev == null) throw new Exception("프린터를 열지 못했습니다");
        GattDeviceServicesResult sr = null;
        for (int i = 0; i < 3 && (sr == null || sr.Status != GattCommunicationStatus.Success || sr.Services.Count == 0); i++)
        {
            sr = Wait(dev.GetGattServicesForUuidAsync(Proto.Service, BluetoothCacheMode.Uncached));
            if (sr.Status != GattCommunicationStatus.Success || sr.Services.Count == 0) Thread.Sleep(800);
        }
        if (sr.Status != GattCommunicationStatus.Success || sr.Services.Count == 0)
            throw new Exception("이 기기에는 프린터 신호 통로(ff00)가 없습니다. 휴대폰의 有道打印机 앱이 붙잡고 있으면 앱을 끄고 다시 해 주세요.");
        svc = sr.Services[0];
        GattCharacteristicsResult cr = Wait(svc.GetCharacteristicsAsync(BluetoothCacheMode.Uncached));
        foreach (GattCharacteristic c in cr.Characteristics)
        {
            if (c.Uuid == Proto.WriteChr) wr = c;
            if (c.Uuid == Proto.NotifyChr) nt = c;
        }
        if (wr == null) throw new Exception("쓰기 통로(ff02)를 찾지 못했습니다");
        if ((wr.CharacteristicProperties & GattCharacteristicProperties.WriteWithoutResponse) == 0) wopt = GattWriteOption.WriteWithResponse;
        try
        {
            GattSession s = Wait(GattSession.FromDeviceIdAsync(dev.BluetoothDeviceId));
            if (s != null) Chunk = Math.Max(20, Math.Min(180, s.MaxPduSize - 3));
        }
        catch { Chunk = 20; }
        if (nt != null)
        {
            nt.ValueChanged += (c, a) =>
            {
                DataReader r = DataReader.FromBuffer(a.CharacteristicValue);
                byte[] b = new byte[r.UnconsumedBufferLength]; r.ReadBytes(b);
                List<byte[]> got;
                lock (rx) got = rx.Push(b);
                foreach (byte[] f in got) { lock (frames) { frames.Add(f); if (frames.Count > 200) frames.RemoveAt(0); } Action<byte[]> h = OnFrame; if (h != null) h(f); }
            };
            Wait(nt.WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify));
        }
        dev.ConnectionStatusChanged += (d, o) => { if (d.ConnectionStatus == BluetoothConnectionStatus.Disconnected) { Action h = OnLost; if (h != null) h(); } };
        Thread.Sleep(600);   // 연결 직후 지난번 남은 알림이 먼저 올 수 있다
        lock (frames) frames.Clear();
    }

    public void Write(byte[] data)
    {
        for (int i = 0; i < data.Length; i += Chunk)
        {
            int n = Math.Min(Chunk, data.Length - i);
            DataWriter w = new DataWriter();
            byte[] piece = new byte[n]; System.Buffer.BlockCopy(data, i, piece, 0, n);
            w.WriteBytes(piece);
            GattCommunicationStatus st = Wait(wr.WriteValueAsync(w.DetachBuffer(), wopt));
            if (st != GattCommunicationStatus.Success)
            {
                DataWriter w2 = new DataWriter(); w2.WriteBytes(piece);
                st = Wait(wr.WriteValueAsync(w2.DetachBuffer(), GattWriteOption.WriteWithResponse));
                if (st != GattCommunicationStatus.Success) throw new Exception("보내기 실패(" + st + ")");
            }
            if (Chunk <= 20 && (i / Chunk) % 8 == 0) Thread.Sleep(4);
        }
    }

    public int Mark() { lock (frames) return frames.Count; }
    public List<byte[]> Since(int mark) { lock (frames) return frames.Skip(Math.Min(mark, frames.Count)).ToList(); }
    public void ClearFrames() { lock (frames) frames.Clear(); }

    // 프레임 하나 보내고 waitMs 동안 온 답을 모은다
    public List<byte[]> Query(byte[] frame, int waitMs)
    {
        int m = Mark(); Write(frame); Thread.Sleep(waitMs); return Since(m);
    }

    public Proto.Status ReadStatus()
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            foreach (byte[] f in Query(Proto.StatusFrame(), 1200 + attempt * 400))
            {
                byte cmd; Dictionary<int, byte[]> t;
                if (Proto.TryParse(f, out cmd, out t) && (cmd == 0x01 || cmd == 0x02 || cmd == 0x0A)) return Proto.ParseStatus(t);
            }
        }
        return null;
    }

    // 한 묶음(프레임들)을 보내고, 프린터가 다 받았다고 할 때까지 기다린 뒤 마무리 신호
    // 결과: true=다 받음, false=확인 못 함, null=프린터가 중단(대개 종이 없음)
    public bool? SendJob(List<byte[]> job, Action<double> progress)
    {
        Write(new byte[Proto.Preheat]);
        Thread.Sleep(120);
        int mark = Mark();
        for (int i = 0; i < job.Count; i++)
        {
            Write(job[i]);
            Thread.Sleep(30);
            if (progress != null) progress((i + 1) / (double)job.Count);
        }
        bool? ok = false;
        DateTime end = DateTime.Now.AddSeconds(8);
        while (DateTime.Now < end)
        {
            int total = -1, got = -1;
            foreach (byte[] f in Since(mark))
            {
                byte cmd; Dictionary<int, byte[]> t; byte[] v;
                if (!Proto.TryParse(f, out cmd, out t) || cmd != Proto.CmdPrint) continue;
                if (t.TryGetValue(0x0B, out v) && v.Length > 0) total = v[0] | (v.Length > 1 ? v[1] << 8 : 0);
                if (t.TryGetValue(0x0C, out v) && v.Length > 0) got = v[0] | (v.Length > 1 ? v[1] << 8 : 0);
            }
            if (total == 0 && got > 0) { ok = null; break; }
            if (total > 0 && got >= total) { ok = true; break; }
            Thread.Sleep(60);
        }
        Thread.Sleep(150);
        Write(Proto.StatusFrame());   // 마무리: 0x01 로 끝내면 연결이 유지된다(0x08 은 끊긴다)
        return ok;
    }

    public void Dispose()
    {
        try { if (svc != null) svc.Dispose(); } catch { }
        try { if (dev != null) dev.Dispose(); } catch { }
        svc = null; dev = null; wr = nt = null;
    }
}
