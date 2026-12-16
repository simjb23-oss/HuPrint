// QR 코드 만들기(바이트 모드 · 오류 정정 M · 판 1~40). 짜임은 Nayuki 의 QR Code generator(MIT)를 따랐다.
using System;
using System.Collections.Generic;
using System.Text;

public static class Qr
{
    static readonly int[] EccPerBlockM = { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28 };
    static readonly int[] BlocksM = { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49 };

    // 결과: [y, x] true=검정. 너무 길면 null
    public static bool[,] Encode(string text)
    {
        byte[] data = Encoding.UTF8.GetBytes(text ?? "");
        int ver = 1;
        for (; ver <= 40; ver++)
        {
            int cap = DataCodewords(ver) * 8;
            int need = 4 + (ver <= 9 ? 8 : 16) + data.Length * 8;
            if (need <= cap) break;
        }
        if (ver > 40) return null;
        List<bool> bits = new List<bool>();
        Action<int, int> put = (v, n) => { for (int i = n - 1; i >= 0; i--) bits.Add(((v >> i) & 1) != 0); };
        put(4, 4); put(data.Length, ver <= 9 ? 8 : 16);
        foreach (byte b in data) put(b, 8);
        int capBits = DataCodewords(ver) * 8;
        put(0, Math.Min(4, capBits - bits.Count));
        put(0, (8 - bits.Count % 8) % 8);
        for (int pad = 0xEC; bits.Count < capBits; pad ^= 0xEC ^ 0x11) put(pad, 8);
        byte[] dc = new byte[bits.Count / 8];
        for (int i = 0; i < bits.Count; i++) if (bits[i]) dc[i >> 3] |= (byte)(1 << (7 - (i & 7)));
        byte[] all = AddEcc(dc, ver);

        int size = ver * 4 + 17;
        bool[,] m = new bool[size, size], fn = new bool[size, size];
        Action<int, int, bool> set = (x, y, v) => { m[y, x] = v; fn[y, x] = true; };
        for (int i = 0; i < size; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); }
        foreach (int[] c in new[] { new[] { 3, 3 }, new[] { size - 4, 3 }, new[] { 3, size - 4 } })
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int x = c[0] + dx, y = c[1] + dy;
                    if (x < 0 || y < 0 || x >= size || y >= size) continue;
                    int d = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    set(x, y, d != 2 && d != 4);
                }
        int[] al = AlignPos(ver, size);
        for (int i = 0; i < al.Length; i++)
            for (int j = 0; j < al.Length; j++)
            {
                if ((i == 0 && j == 0) || (i == 0 && j == al.Length - 1) || (i == al.Length - 1 && j == 0)) continue;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++) set(al[i] + dx, al[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            }
        DrawFormat(m, fn, size, 0);
        if (ver >= 7)
        {
            int rem = ver;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            long vb = (long)ver << 12 | (long)rem;
            for (int i = 0; i < 18; i++)
            {
                bool bit = ((vb >> i) & 1) != 0;
                int a = size - 11 + i % 3, b = i / 3;
                set(a, b, bit); set(b, a, bit);
            }
        }
        // 데이터 놓기(지그재그)
        int k = 0;
        for (int right = size - 1; right >= 1; right -= 2)
        {
            if (right == 6) right = 5;
            for (int vert = 0; vert < size; vert++)
                for (int j = 0; j < 2; j++)
                {
                    int x = right - j;
                    bool up = ((right + 1) & 2) == 0;
                    int y = up ? size - 1 - vert : vert;
                    if (!fn[y, x] && k < all.Length * 8) { m[y, x] = ((all[k >> 3] >> (7 - (k & 7))) & 1) != 0; k++; }
                }
        }
        // 무늬 8개 중 벌점이 가장 낮은 것
        bool[,] best = null; long bestP = long.MaxValue;
        for (int mask = 0; mask < 8; mask++)
        {
            bool[,] t = (bool[,])m.Clone();
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (!fn[y, x] && MaskBit(mask, x, y)) t[y, x] = !t[y, x];
            DrawFormat(t, fn, size, mask);
            long p = Penalty(t, size);
            if (p < bestP) { bestP = p; best = t; }
        }
        return best;
    }

    static bool MaskBit(int mask, int x, int y)
    {
        switch (mask)
        {
            case 0: return (x + y) % 2 == 0;
            case 1: return y % 2 == 0;
            case 2: return x % 3 == 0;
            case 3: return (x + y) % 3 == 0;
            case 4: return (x / 3 + y / 2) % 2 == 0;
            case 5: return x * y % 2 + x * y % 3 == 0;
            case 6: return (x * y % 2 + x * y % 3) % 2 == 0;
            default: return ((x + y) % 2 + x * y % 3) % 2 == 0;
        }
    }

    static void DrawFormat(bool[,] m, bool[,] fn, int size, int mask)
    {
        int data = 0 << 3 | mask;   // 오류 정정 M = 0
        int rem = data;
        for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
        int bits = (data << 10 | rem) ^ 0x5412;
        Action<int, int, bool> set = (x, y, v) => { m[y, x] = v; fn[y, x] = true; };
        Func<int, bool> b = i => ((bits >> i) & 1) != 0;
        for (int i = 0; i <= 5; i++) set(8, i, b(i));
        set(8, 7, b(6)); set(8, 8, b(7)); set(7, 8, b(8));
        for (int i = 9; i < 15; i++) set(14 - i, 8, b(i));
        for (int i = 0; i < 8; i++) set(size - 1 - i, 8, b(i));
        for (int i = 8; i < 15; i++) set(8, size - 15 + i, b(i));
        set(8, size - 8, true);
    }

    static long Penalty(bool[,] m, int size)
    {
        long p = 0;
        for (int pass = 0; pass < 2; pass++)
            for (int a = 0; a < size; a++)
            {
                int run = 1;
                for (int b = 1; b < size; b++)
                {
                    bool c = pass == 0 ? m[a, b] : m[b, a], prev = pass == 0 ? m[a, b - 1] : m[b - 1, a];
                    if (c == prev) { run++; if (run == 5) p += 3; else if (run > 5) p++; }
                    else run = 1;
                }
            }
        for (int y = 0; y < size - 1; y++)
            for (int x = 0; x < size - 1; x++)
                if (m[y, x] == m[y, x + 1] && m[y, x] == m[y + 1, x] && m[y, x] == m[y + 1, x + 1]) p += 3;
        int dark = 0;
        foreach (bool v in m) if (v) dark++;
        int total = size * size;
        int k = (Math.Abs(dark * 20 - total * 10) + total - 1) / total - 1;
        p += Math.Max(0, k) * 10;
        return p;
    }

    static int[] AlignPos(int ver, int size)
    {
        if (ver == 1) return new int[0];
        int n = ver / 7 + 2;
        int step = (ver * 8 + n * 3 + 5) / (n * 4 - 4) * 2;
        int[] r = new int[n];
        r[0] = 6;
        for (int i = n - 1, pos = size - 7; i >= 1; i--, pos -= step) r[i] = pos;
        return r;
    }

    static int RawModules(int ver)
    {
        int r = (16 * ver + 128) * ver + 64;
        if (ver >= 2) { int n = ver / 7 + 2; r -= (25 * n - 10) * n - 55; if (ver >= 7) r -= 36; }
        return r;
    }
    static int DataCodewords(int ver) { return RawModules(ver) / 8 - EccPerBlockM[ver] * BlocksM[ver]; }

    static byte[] AddEcc(byte[] data, int ver)
    {
        int nb = BlocksM[ver], ecl = EccPerBlockM[ver];
        int raw = RawModules(ver) / 8;
        int nShort = nb - raw % nb, shortLen = raw / nb;
        byte[] div = RsDivisor(ecl);
        List<byte[]> blocks = new List<byte[]>();
        for (int i = 0, k = 0; i < nb; i++)
        {
            int dl = shortLen - ecl + (i < nShort ? 0 : 1);
            byte[] dat = new byte[dl]; Array.Copy(data, k, dat, 0, dl); k += dl;
            byte[] ecc = RsRemainder(dat, div);
            byte[] blk = new byte[shortLen + 1];
            if (i < nShort) { Array.Copy(dat, 0, blk, 0, dl); Array.Copy(ecc, 0, blk, dl + 1, ecl); }
            else { Array.Copy(dat, 0, blk, 0, dl); Array.Copy(ecc, 0, blk, dl, ecl); }
            blocks.Add(blk);
        }
        List<byte> res = new List<byte>();
        for (int i = 0; i < shortLen + 1; i++)
            for (int j = 0; j < nb; j++)
                if (i != shortLen - ecl || j >= nShort) res.Add(blocks[j][i]);
        return res.ToArray();
    }

    static byte[] RsDivisor(int degree)
    {
        byte[] r = new byte[degree]; r[degree - 1] = 1;
        int root = 1;
        for (int i = 0; i < degree; i++)
        {
            for (int j = 0; j < degree; j++) { r[j] = (byte)Mul(r[j], root); if (j + 1 < degree) r[j] ^= r[j + 1]; }
            root = Mul(root, 2);
        }
        return r;
    }
    static byte[] RsRemainder(byte[] data, byte[] div)
    {
        byte[] r = new byte[div.Length];
        foreach (byte b in data)
        {
            int f = b ^ r[0];
            Array.Copy(r, 1, r, 0, r.Length - 1); r[r.Length - 1] = 0;
            for (int i = 0; i < r.Length; i++) r[i] ^= (byte)Mul(div[i], f);
        }
        return r;
    }
    static int Mul(int x, int y)
    {
        int z = 0;
        for (int i = 7; i >= 0; i--) { z = (z << 1) ^ ((z >> 7) * 0x11D); z ^= ((y >> i) & 1) * x; }
        return z & 0xFF;
    }
}
