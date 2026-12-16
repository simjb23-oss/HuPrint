// 윈도우 기본 블루투스(WinRT)로 프린터 찾기 · 연결 · 보내기. 따로 깔 것이 없다.
// .NET Framework csc 로 빌드하므로 await 대신 Wait() 로 기다린다(모두 뒤쪽 스레드에서 부른다).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Devices.Enumeration;
using Windows.Networking.Sockets;
using Windows.Foundation;
using Windows.Storage.Streams;

public class Found { public ulong Address; public string Name; public short Rssi; public bool HasService; public string RfcommId; public override string ToString() { return Name; } }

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

    public static void Wait(IAsyncAction op, int timeoutMs = 15000)
    {
        DateTime end = DateTime.Now.AddMilliseconds(timeoutMs);
        while (op.Status == AsyncStatus.Started) { if (DateTime.Now > end) { try { op.Cancel(); } catch { } throw new TimeoutException("프린터가 답하지 않습니다"); } Thread.Sleep(20); }
        op.GetResults();
    }

    // 윈도우에 짝지어 둔 블루투스 클래식(SPP) 프린터. G4 · G4HD 같은 咕咕机 큰 기종은 ff00 BLE 통로가 없고 이 길로 받는다.
    public static List<Found> PairedClassic()
    {
        List<Found> list = new List<Found>();
        try
        {
            DeviceInformationCollection all = Wait(DeviceInformation.FindAllAsync(RfcommDeviceService.GetDeviceSelector(RfcommServiceId.SerialPort)), 8000);
            foreach (DeviceInformation d in all)
            {
                string n = d.Name ?? "";
                try { RfcommDeviceService s = Wait(RfcommDeviceService.FromIdAsync(d.Id), 5000); if (s != null) { if (s.Device != null && !string.IsNullOrEmpty(s.Device.Name)) n = s.Device.Name; s.Dispose(); } } catch { }
                if (LooksLikePrinter(n)) list.Add(new Found { Name = n, RfcommId = d.Id, HasService = true });
            }
        }
        catch { }
        return list;
    }
    public static bool LooksLikePrinter(string name)
    {
        string n = (name ?? "").ToLowerInvariant();
        return NameHints.Any(h => n.Contains(h)) || System.Text.RegularExpressions.Regex.IsMatch(n, @"^(g\d|go\b|t1\b|teen)");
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
    public string Name { get { return sock != null ? classicName : dev == null ? "" : dev.Name; } }
    public bool Connected { get { return sock != null ? !closing : dev != null && dev.ConnectionStatus == BluetoothConnectionStatus.Connected; } }
    public bool Classic { get { return sock != null; } }

    // 블루투스 클래식(RFCOMM) 연결
    StreamSocket sock; DataWriter sw; volatile bool closing; string classicName = "";
    const string ClassicHelp = "이 프린터는 블루투스 클래식으로 연결합니다. 윈도우 설정 › 블루투스 및 장치 › [장치 추가]에서 프린터를 먼저 짝지은 뒤(PIN 을 물으면 0000) [찾기]를 다시 눌러 주세요. 휴대폰 앱이 붙잡고 있으면 앱을 끄세요.";

    public void Connect(Found f)
    {
        if (f.RfcommId != null)
        {
            RfcommDeviceService s = Wait(RfcommDeviceService.FromIdAsync(f.RfcommId));
            if (s == null) throw new Exception(ClassicHelp);
            ConnectClassic(s, f.Name);
            return;
        }
        try { Connect(f.Address); }
        catch (NoFf00Exception nx)
        {
            string chan = nx.Message.Contains("[통로:") ? " " + nx.Message.Substring(nx.Message.IndexOf("[통로:")) : "";
            Dispose();
            // 같은 주소로 클래식 SPP 를 찾아 본다(듀얼 모드 기종)
            RfcommDeviceService s = null;
            try
            {
                BluetoothDevice bd = Wait(BluetoothDevice.FromBluetoothAddressAsync(f.Address));
                if (bd != null)
                {
                    RfcommDeviceServicesResult r = Wait(bd.GetRfcommServicesForIdAsync(RfcommServiceId.SerialPort, BluetoothCacheMode.Uncached));
                    if (r.Error == BluetoothError.Success && r.Services.Count > 0) s = r.Services[0];
                }
            }
            catch { }
            if (s == null) throw new Exception(ClassicHelp + chan);
            try { ConnectClassic(s, f.Name); }
            catch (Exception ex) { throw new Exception(ex.Message + chan); }
        }
    }

    void ConnectClassic(RfcommDeviceService s, string name)
    {
        classicName = s.Device != null && !string.IsNullOrEmpty(s.Device.Name) ? s.Device.Name : name;
        StreamSocket k = new StreamSocket();
        try { Wait(k.ConnectAsync(s.ConnectionHostName, s.ConnectionServiceName, SocketProtectionLevel.BluetoothEncryptionAllowNullAuthentication), 20000); }
        catch (Exception ex) { k.Dispose(); throw new Exception("클래식 연결 실패: " + ex.Message + " — " + ClassicHelp); }
        sock = k; sw = new DataWriter(k.OutputStream); closing = false;
        Thread t = new Thread(() =>
        {
            DataReader r = new DataReader(k.InputStream) { InputStreamOptions = InputStreamOptions.Partial };
            try
            {
                while (!closing)
                {
                    uint n = Wait(r.LoadAsync(1024), int.MaxValue);
                    if (n == 0) break;
                    byte[] b = new byte[n]; r.ReadBytes(b);
                    Got(b);
                }
            }
            catch { }
            if (!closing) { closing = true; Action h = OnLost; if (h != null) h(); }
        });
        t.IsBackground = true; t.Start();
        Thread.Sleep(600);
        lock (frames) frames.Clear();
    }

    void Got(byte[] b)
    {
        List<byte[]> got;
        lock (rx) got = rx.Push(b);
        foreach (byte[] f in got) { lock (frames) { frames.Add(f); if (frames.Count > 200) frames.RemoveAt(0); } Action<byte[]> h = OnFrame; if (h != null) h(f); }
    }

    class NoFf00Exception : Exception { public NoFf00Exception(string m) : base(m) { } }

    // ff00 이 없을 때 다른 통로에서 쓰기 · 알림 특성을 고른다(memobird-pocket-printer ble-util.js 와 같은 순서)
    static readonly Guid IsscWrite = new Guid("49535343-8841-43f4-a8d4-ecbe34729bb3");
    static readonly Guid IsscNotify = new Guid("49535343-1e4d-4bd9-ba61-23c647249616");
    string channelList = "";
    static string Short(Guid g) { string t = g.ToString(); return t.EndsWith("-0000-1000-8000-00805f9b34fb") ? t.Substring(4, 4) : t.Substring(0, 8); }
    void PickOtherChannel()
    {
        GattDeviceServicesResult all = Wait(dev.GetGattServicesAsync(BluetoothCacheMode.Uncached));
        if (all.Status != GattCommunicationStatus.Success) { channelList = "서비스 읽기 실패 " + all.Status; return; }
        List<GattCharacteristic> chars = new List<GattCharacteristic>();
        List<string> names = new List<string>();
        foreach (GattDeviceService s in all.Services)
        {
            string sn = Short(s.Uuid);
            if (sn == "1800" || sn == "1801" || sn == "180a" || sn == "180f") { names.Add(sn); continue; }
            GattCharacteristicsResult cr = Wait(s.GetCharacteristicsAsync(BluetoothCacheMode.Uncached));
            List<string> cn = new List<string>();
            if (cr.Status == GattCommunicationStatus.Success)
                foreach (GattCharacteristic c in cr.Characteristics)
                {
                    chars.Add(c);
                    GattCharacteristicProperties pr = c.CharacteristicProperties;
                    cn.Add(Short(c.Uuid) + ((pr & (GattCharacteristicProperties.Write | GattCharacteristicProperties.WriteWithoutResponse)) != 0 ? "w" : "") + ((pr & (GattCharacteristicProperties.Notify | GattCharacteristicProperties.Indicate)) != 0 ? "n" : ""));
                }
            else cn.Add(cr.Status.ToString());
            names.Add(sn + "(" + string.Join(" ", cn) + ")");
        }
        channelList = string.Join(", ", names);
        Func<GattCharacteristic, bool> canW = c => (c.CharacteristicProperties & (GattCharacteristicProperties.Write | GattCharacteristicProperties.WriteWithoutResponse)) != 0;
        Func<GattCharacteristic, bool> canN = c => (c.CharacteristicProperties & (GattCharacteristicProperties.Notify | GattCharacteristicProperties.Indicate)) != 0;
        wr = chars.FirstOrDefault(c => c.Uuid == Proto.WriteChr) ?? chars.FirstOrDefault(c => c.Uuid == IsscWrite) ?? chars.FirstOrDefault(canW);
        nt = chars.FirstOrDefault(c => c.Uuid == Proto.NotifyChr) ?? chars.FirstOrDefault(c => c.Uuid == IsscNotify) ?? chars.FirstOrDefault(canN);
        if (wr != null) svc = wr.Service;
    }
    public string Channel { get { return sock != null ? "SPP" : wr == null ? "" : Short(wr.Uuid); } }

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
        if (sr.Status == GattCommunicationStatus.Success && sr.Services.Count > 0)
        {
            svc = sr.Services[0];
            GattCharacteristicsResult cr = Wait(svc.GetCharacteristicsAsync(BluetoothCacheMode.Uncached));
            foreach (GattCharacteristic c in cr.Characteristics)
            {
                if (c.Uuid == Proto.WriteChr) wr = c;
                if (c.Uuid == Proto.NotifyChr) nt = c;
            }
        }
        if (wr == null) PickOtherChannel();   // G4 같은 기종: ff00 이 없고 ff80 · fee7 · ISSC 투과 통로를 쓴다
        if (wr == null) throw new NoFf00Exception("이 기기에는 프린터 신호 통로가 없습니다. 휴대폰의 有道打印机 앱이 붙잡고 있으면 앱을 끄고 다시 해 주세요. [통로: " + channelList + "]");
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
                Got(b);
            };
            Wait(nt.WriteClientCharacteristicConfigurationDescriptorAsync((nt.CharacteristicProperties & GattCharacteristicProperties.Notify) != 0 ? GattClientCharacteristicConfigurationDescriptorValue.Notify : GattClientCharacteristicConfigurationDescriptorValue.Indicate));
        }
        dev.ConnectionStatusChanged += (d, o) => { if (d.ConnectionStatus == BluetoothConnectionStatus.Disconnected) { Action h = OnLost; if (h != null) h(); } };
        Thread.Sleep(600);   // 연결 직후 지난번 남은 알림이 먼저 올 수 있다
        lock (frames) frames.Clear();
    }

    public void Write(byte[] data)
    {
        if (sock != null)
        {
            lock (sw) { sw.WriteBytes(data); Wait(sw.StoreAsync()); }
            return;
        }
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
        if (sock != null) { Write(new byte[1024]); Thread.Sleep(100); Write(new byte[1024]); Thread.Sleep(100); }   // 클래식 기종은 0 덩이 두 번으로 깨운다
        else { Write(new byte[Proto.Preheat]); Thread.Sleep(120); }
        int mark = Mark();
        for (int i = 0; i < job.Count; i++)
        {
            Write(job[i]);
            Thread.Sleep(sock != null ? 50 : 30);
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
        closing = true;
        try { if (sock != null) sock.Dispose(); } catch { }
        sock = null; sw = null;
        try { if (svc != null) svc.Dispose(); } catch { }
        try { if (dev != null) dev.Dispose(); } catch { }
        svc = null; dev = null; wr = nt = null;
    }
}
