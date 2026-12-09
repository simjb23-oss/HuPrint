// 프린터 없이 신호 만들기를 스스로 시험한다: HuPrint.exe --selftest [결과파일]
// 기준값은 공개 자료(memobird-pocket-printer docs/协议说明.md 1.6)에 실린 실제 프레임이다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

public static class SelfTest
{
    public static int Run(string outFile)
    {
        StringBuilder sb = new StringBuilder(); int fail = 0;
        Action<string, bool, string> ok = (n, c, note) => { sb.AppendLine((c ? "OK   " : "FAIL ") + n + (note != null ? "  — " + note : "")); if (!c) fail++; };

        string st = Proto.Hex(Proto.StatusFrame());
        ok("상태 요청 프레임", st == "aa 01 00 01 54", st);
        string led = Proto.Hex(Proto.LedFrame(true));
        ok("표시등 켜기 프레임", led == "aa 05 00 03 03 01 00 01 49", led);
        byte[] head = Proto.Frame(0x04, Concat(Proto.Tlv(0x0B, new byte[] { 5, 0 }), Proto.Tlv(0x0C, new byte[] { 1, 0 }), Proto.Tlv(0x0A, new byte[] { 0x29, 0 })));
        string hs = Proto.Hex(head);
        ok("인쇄 머리 프레임(체크섬 ec)", hs == "aa 10 00 04 0b 02 00 05 00 0c 02 00 01 00 0a 02 00 29 00 ec", hs);
        ok("진하기 6 프레임", Proto.Hex(Proto.DensityFrame(6)).StartsWith("aa 05 00 03 02 01 00 06"), Proto.Hex(Proto.DensityFrame(6)));

        // BMP: 384×3, 첫 줄 검정 → 첫 줄 바이트가 0 (팔레트 0=검정), 나머지 0xFF
        int w = 384, h = 3, rb = w / 8;
        byte[] raw = new byte[rb * h]; for (int i = 0; i < rb; i++) raw[i] = 0xFF;
        byte[] bmp = Proto.RawToBmp(w, h, raw);
        ok("BMP 머리 BM", bmp[0] == 'B' && bmp[1] == 'M', null);
        ok("BMP 크기 = 62 + 48×3", bmp.Length == 62 + 48 * 3, bmp.Length.ToString());
        ok("BMP 높이 양수", BitConverter.ToInt32(bmp, 22) == 3, null);
        ok("BMP 첫 줄(위) 검정=0x00", bmp[62] == 0x00 && bmp[62 + 47] == 0x00, null);
        ok("BMP 둘째 줄 흰색=0xFF", bmp[62 + 48] == 0xFF, null);

        // 나눠 보내기: 400 줄 → BMP 19262B → 19 프레임, 마지막 순번 19
        byte[] big = new byte[rb * 400];
        List<List<byte[]>> jobs = Proto.PagesToJobs(big, w, 400);
        ok("400줄 = 1묶음", jobs.Count == 1, null);
        int expect = (62 + 48 * 400 + 1023) / 1024;
        ok("1024B 씩 프레임 수", jobs[0].Count == expect, jobs[0].Count + "/" + expect);
        byte cmd; Dictionary<int, byte[]> t;
        ok("마지막 프레임 해석", Proto.TryParse(jobs[0][jobs[0].Count - 1], out cmd, out t) && cmd == 4 && t[0x0C][0] == expect && t[0x0B][0] == expect, null);
        ok("2500줄 = 3묶음(1200줄씩)", Proto.PagesToJobs(new byte[rb * 2500], w, 2500).Count == 3, null);

        // 알림 이어 붙이기: 83B 프레임을 20B 씩 쪼개 보냄
        byte[] payload = new byte[78]; payload[0] = 0x06; payload[1] = 1; payload[2] = 0; payload[3] = 1;
        byte[] fr = Proto.Frame(0x01, payload);
        Proto.Reassembler re = new Proto.Reassembler(); List<byte[]> got = new List<byte[]>();
        got.AddRange(re.Push(new byte[] { 0x00, 0x13 }));   // 앞에 찌꺼기
        for (int i = 0; i < fr.Length; i += 20) { int n = Math.Min(20, fr.Length - i); byte[] p = new byte[n]; Buffer.BlockCopy(fr, i, p, 0, n); got.AddRange(re.Push(p)); }
        ok("쪼개진 알림 이어 붙이기", got.Count == 1 && got[0].Length == fr.Length, got.Count.ToString());
        ok("종이 없음 읽기", Proto.TryParse(got[0], out cmd, out t) && Proto.ParseStatus(t).PaperOut == true, null);
        Dictionary<int, byte[]> sv = new Dictionary<int, byte[]>(); sv[0x04] = new byte[] { 80 };
        ok("배터리 4.0V ≈ 86%", Proto.BatteryPct(Proto.ParseStatus(sv).Volt) == 86, Proto.BatteryPct(Proto.ParseStatus(sv).Volt) + "%");

        // 점 섞기: 50% 회색 → 검정 점 약 절반
        byte[] g = new byte[384 * 64]; for (int i = 0; i < g.Length; i++) g[i] = 128;
        byte[] d = Proto.Dither(g, 384, 64, true, 150); int black = 0;
        foreach (byte b in d) for (int k = 0; k < 8; k++) if ((b & (0x80 >> k)) != 0) black++;
        double ratio = black / (384.0 * 64);
        ok("점 섞기 50% 회색 ≈ 절반 검정", ratio > 0.45 && ratio < 0.55, ratio.ToString("0.000"));

        string r = sb.ToString() + (fail == 0 ? "ALL PASS" : fail + " FAIL") + Environment.NewLine;
        if (outFile != null) File.WriteAllText(outFile, r, Encoding.UTF8); else Console.Write(r);
        return fail == 0 ? 0 : 1;
    }

    static byte[] Concat(params byte[][] a) { MemoryStream m = new MemoryStream(); foreach (byte[] x in a) m.Write(x, 0, x.Length); return m.ToArray(); }
}
