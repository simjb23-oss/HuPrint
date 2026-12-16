// 有道(유다오) 口袋 프린터 · 咕咕机(Memobird) BLE 프린터 신호.
// 신호 정리는 공개 자료 lanyangyin/memobird-pocket-printer (MIT, 有道打印机 3.2.9 분석)를 따랐다.
//   프레임: AA | LEN(2B LE) | CMD | TLV... | SUM,  SUM = (0x56 - Σ(LEN,CMD,TLV)) & 0xFF
//   TLV   : TAG | LEN(2B LE) | VALUE
//   인쇄  : 예열 0x00 2048B → BMP 파일을 1024B 씩 tag 0x08 로(0x0B 총 개수 · 0x0C 순번) → 받음 신호(cmd 0x04, 0x0C=총 개수) → 마무리 cmd 0x01
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

public static class Proto
{
    public static int Width = 384;           // 인쇄 폭(점). 작은 기종 203dpi = 8점/mm, 폭 48mm · G4 같은 HD 기종은 576점(300dpi)
    public static double DotsPerMm { get { return Width >= 576 ? 11.8 : 8.0; } }
    // 기종 이름으로 폭을 정한다(memobird-offline README 의 기종표: G4 · G4HD · G5SE · YD G4 · TeenHD · Toaster 는 576점)
    public static int WidthFor(string name)
    {
        string n = (name ?? "").ToUpperInvariant();
        foreach (string k in new[] { "G4", "G5", "TEENHD", "TOASTER" }) if (n.Contains(k)) return 576;
        return 384;
    }
    public const int MaxRowsPerJob = 1200;   // 한 번에 보낼 최대 줄 수(넘으면 나눠 보낸다)
    public const int BmpChunk = 1024;
    public const int Preheat = 2048;
    public static readonly Guid Service = new Guid("0000ff00-0000-1000-8000-00805f9b34fb");
    public static readonly Guid WriteChr = new Guid("0000ff02-0000-1000-8000-00805f9b34fb");
    public static readonly Guid NotifyChr = new Guid("0000ff01-0000-1000-8000-00805f9b34fb");

    public const byte CmdStatus = 0x01, CmdControl = 0x03, CmdPrint = 0x04;

    public static byte[] Frame(byte cmd, byte[] payload)
    {
        payload = payload ?? new byte[0];
        int len = payload.Length + 1;
        byte[] f = new byte[payload.Length + 5];
        f[0] = 0xAA; f[1] = (byte)(len & 0xFF); f[2] = (byte)(len >> 8); f[3] = cmd;
        Buffer.BlockCopy(payload, 0, f, 4, payload.Length);
        int sum = 0;
        for (int i = 1; i < f.Length - 1; i++) sum += f[i];
        f[f.Length - 1] = (byte)((0x56 - sum) & 0xFF);
        return f;
    }

    public static byte[] Tlv(byte tag, byte[] value)
    {
        byte[] r = new byte[value.Length + 3];
        r[0] = tag; r[1] = (byte)(value.Length & 0xFF); r[2] = (byte)(value.Length >> 8);
        Buffer.BlockCopy(value, 0, r, 3, value.Length);
        return r;
    }
    static byte[] U16(int v) { return new byte[] { (byte)(v & 0xFF), (byte)((v >> 8) & 0xFF) }; }
    static byte[] Cat(params byte[][] parts)
    {
        MemoryStream ms = new MemoryStream();
        foreach (byte[] p in parts) ms.Write(p, 0, p.Length);
        return ms.ToArray();
    }

    public static byte[] StatusFrame() { return Frame(CmdStatus, null); }                       // aa 01 00 01 54
    public static byte[] DensityFrame(int d) { return Frame(CmdControl, Tlv(0x02, new byte[] { (byte)Math.Max(1, Math.Min(10, d)) })); }
    public static byte[] LedFrame(bool on) { return Frame(CmdControl, Tlv(0x03, new byte[] { (byte)(on ? 1 : 0) })); }

    // 데이터를 1024B 씩 잘라 인쇄 프레임들로
    public static List<byte[]> ChunkJob(byte[] data)
    {
        List<byte[]> frames = new List<byte[]>();
        int count = Math.Max(1, (data.Length + BmpChunk - 1) / BmpChunk);
        for (int i = 0; i < count; i++)
        {
            int n = Math.Min(BmpChunk, data.Length - i * BmpChunk);
            byte[] piece = new byte[Math.Max(0, n)];
            if (n > 0) Buffer.BlockCopy(data, i * BmpChunk, piece, 0, n);
            frames.Add(Frame(CmdPrint, Cat(Tlv(0x0B, U16(count)), Tlv(0x0C, U16(i + 1)), Tlv(0x08, piece))));
        }
        return frames;
    }

    // 1bpp 점 배열(1=검정, 왼쪽이 높은 비트, 줄마다 바이트 맞춤) → 프린터가 받는 BMP(공식 앱과 같은 모양)
    //   팔레트 0=검정 1=흰색 이라 비트를 뒤집고, 높이는 양수지만 줄은 위에서부터 쓴다.
    public static byte[] RawToBmp(int w, int h, byte[] raw)
    {
        int rowBytes = ((w + 31) / 32) * 4, srcRb = (w + 7) / 8;
        byte[] body = new byte[rowBytes * h];
        for (int y = 0; y < h; y++)
            for (int i = 0; i < srcRb; i++) body[y * rowBytes + i] = (byte)(raw[y * srcRb + i] ^ 0xFF);
        MemoryStream ms = new MemoryStream();
        BinaryWriter bw = new BinaryWriter(ms);
        int off = 14 + 40 + 8;
        bw.Write((byte)'B'); bw.Write((byte)'M'); bw.Write(off + body.Length); bw.Write((short)0); bw.Write((short)0); bw.Write(off);
        bw.Write(40); bw.Write(w); bw.Write(h); bw.Write((short)1); bw.Write((short)1); bw.Write(0); bw.Write(body.Length);
        bw.Write(3780); bw.Write(3780); bw.Write(2); bw.Write(2);
        bw.Write(0x00000000); bw.Write(0x00FFFFFF);
        bw.Write(body);
        bw.Flush();
        return ms.ToArray();
    }

    // 회색(0=검정..255=흰색, 폭 w) → 1bpp. dither: 플로이드-스타인버그, 아니면 문턱값
    public static byte[] Dither(byte[] gray, int w, int h, bool dither, int threshold)
    {
        int rb = (w + 7) / 8;
        byte[] raw = new byte[rb * h];
        if (!dither)
        {
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    if (gray[y * w + x] < threshold) raw[y * rb + (x >> 3)] |= (byte)(0x80 >> (x & 7));
            return raw;
        }
        float[] cur = new float[w + 2], next = new float[w + 2];
        for (int x = 0; x < w; x++) cur[x + 1] = gray[x];
        for (int y = 0; y < h; y++)
        {
            Array.Clear(next, 0, next.Length);
            if (y + 1 < h) for (int x = 0; x < w; x++) next[x + 1] = gray[(y + 1) * w + x];
            for (int x = 0; x < w; x++)
            {
                float old = cur[x + 1];
                float nw = old < 128 ? 0 : 255;
                if (nw == 0) raw[y * rb + (x >> 3)] |= (byte)(0x80 >> (x & 7));
                float err = old - nw;
                cur[x + 2] += err * 7 / 16;
                next[x] += err * 3 / 16;
                next[x + 1] += err * 5 / 16;
                next[x + 2] += err * 1 / 16;
            }
            float[] t = cur; cur = next; next = t;
        }
        return raw;
    }

    // 한 장(1bpp)을 보낼 순서대로: 프레임 목록
    public static List<List<byte[]>> PagesToJobs(byte[] raw, int w, int h)
    {
        List<List<byte[]>> jobs = new List<List<byte[]>>();
        int rb = (w + 7) / 8;
        for (int y = 0; y < h; y += MaxRowsPerJob)
        {
            int rows = Math.Min(MaxRowsPerJob, h - y);
            byte[] part = new byte[rb * rows];
            Buffer.BlockCopy(raw, y * rb, part, 0, part.Length);
            jobs.Add(ChunkJob(RawToBmp(w, rows, part)));
        }
        return jobs;
    }

    // ── 받은 신호 해석 ──
    public static bool TryParse(byte[] f, out byte cmd, out Dictionary<int, byte[]> tlv)
    {
        cmd = 0; tlv = new Dictionary<int, byte[]>();
        if (f.Length < 5 || f[0] != 0xAA) return false;
        int len = f[1] | (f[2] << 8);
        if (f.Length < len + 4) return false;
        cmd = f[3];
        int i = 4, end = 3 + len;
        while (i + 3 <= end)
        {
            int tag = f[i], l = f[i + 1] | (f[i + 2] << 8);
            if (i + 3 + l > end) break;
            byte[] v = new byte[l]; Buffer.BlockCopy(f, i + 3, v, 0, l);
            tlv[tag] = v; i += 3 + l;
        }
        return true;
    }

    public class Status { public double Volt = -1; public bool? PaperOut; public int Density = -1; public string Serial; }
    public static Status ParseStatus(Dictionary<int, byte[]> t)
    {
        Status s = new Status();
        byte[] v;
        if (t.TryGetValue(0x04, out v) && v.Length > 0) s.Volt = v[0] * 0.05;
        if (t.TryGetValue(0x06, out v) && v.Length > 0) s.PaperOut = v[0] != 0;
        if (t.TryGetValue(0x02, out v) && v.Length > 0) s.Density = v[0];
        if (t.TryGetValue(0x0F, out v)) s.Serial = Encoding.ASCII.GetString(v).TrimEnd('\0', ' ');
        return s;
    }
    // 3.4V=0%, 4.1V=100% 로 대강 셈(±10%)
    public static int BatteryPct(double volt) { return volt < 0 ? -1 : (int)Math.Round(Math.Max(0, Math.Min(100, (volt - 3.4) / 0.7 * 100))); }

    // 알림이 20B 씩 쪼개져 오므로 AA/LEN 으로 다시 이어 붙인다
    public class Reassembler
    {
        List<byte> buf = new List<byte>();
        public List<byte[]> Push(byte[] data)
        {
            List<byte[]> outp = new List<byte[]>();
            buf.AddRange(data);
            while (buf.Count >= 5)
            {
                if (buf[0] != 0xAA) { buf.RemoveAt(0); continue; }
                int total = 3 + (buf[1] | (buf[2] << 8)) + 1;
                if (buf.Count < total) break;
                outp.Add(buf.GetRange(0, total).ToArray());
                buf.RemoveRange(0, total);
            }
            return outp;
        }
    }

    public static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", " ").ToLowerInvariant(); }
}
