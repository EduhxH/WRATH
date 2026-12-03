using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

// PNG mínimo para o teste: decodifica (8 bits, tipos 0/2/3/4/6, sem entrelaçamento) e grava RGBA.
static class Png
{
    public static byte[] Decode(byte[] d, out int w, out int h, out string info)
    {
        if (d.Length < 8 || d[0] != 137 || d[1] != 80 || d[2] != 78 || d[3] != 71) throw new InvalidDataException("não é PNG");
        int pos = 8, bitDepth = 0, colorType = 0, interlace = 0;
        w = h = 0;
        byte[] plte = null, trns = null;
        var idat = new MemoryStream();
        while (pos + 8 <= d.Length)
        {
            int len = BE(d, pos); string type = Encoding.ASCII.GetString(d, pos + 4, 4); int o = pos + 8;
            if (type == "IHDR") { w = BE(d, o); h = BE(d, o + 4); bitDepth = d[o + 8]; colorType = d[o + 9]; interlace = d[o + 12]; }
            else if (type == "PLTE") plte = d.Skip(o).Take(len).ToArray();
            else if (type == "tRNS") trns = d.Skip(o).Take(len).ToArray();
            else if (type == "IDAT") idat.Write(d, o, len);
            else if (type == "IEND") break;
            pos = o + len + 4;
        }
        info = $"{w}x{h} bitDepth={bitDepth} colorType={colorType} interlace={interlace} palette={(plte?.Length ?? 0) / 3} tRNS={(trns?.Length ?? 0)}";
        if (interlace != 0) throw new InvalidDataException("PNG entrelaçado não suportado no teste");
        int ch = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => throw new InvalidDataException("colorType") };
        int bitsPerPixel = ch * bitDepth;
        int stride = (w * bitsPerPixel + 7) / 8, bpp = Math.Max(1, bitsPerPixel / 8);
        idat.Position = 0;
        var raw = new MemoryStream();
        using (var z = new ZLibStream(idat, CompressionMode.Decompress)) z.CopyTo(raw);
        var data = raw.ToArray();
        var cur = new byte[stride]; var prev = new byte[stride];
        var rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
        {
            int f = data[y * (stride + 1)];
            Buffer.BlockCopy(data, y * (stride + 1) + 1, cur, 0, stride);
            for (int i = 0; i < stride; i++)
            {
                int a = i >= bpp ? cur[i - bpp] : 0, b = prev[i], c = i >= bpp ? prev[i - bpp] : 0;
                int add = f switch { 0 => 0, 1 => a, 2 => b, 3 => (a + b) / 2, 4 => Paeth(a, b, c), _ => throw new InvalidDataException("filtro") };
                cur[i] = (byte)(cur[i] + add);
            }
            for (int x = 0; x < w; x++)
            {
                int dst = (y * w + x) * 4;
                byte r, g, bl, al = 255;
                if (colorType == 3)
                {
                    int idx = Sample(cur, x, bitDepth);
                    r = plte[idx * 3]; g = plte[idx * 3 + 1]; bl = plte[idx * 3 + 2];
                    if (trns != null && idx < trns.Length) al = trns[idx];
                }
                else
                {
                    int step = bitDepth / 8; // 8 ou 16 bits: usa o byte alto
                    int px = x * ch * step;
                    byte C(int k) => cur[px + k * step];
                    switch (colorType)
                    {
                        case 0: r = g = bl = C(0); break;
                        case 4: r = g = bl = C(0); al = C(1); break;
                        case 2: r = C(0); g = C(1); bl = C(2); break;
                        default: r = C(0); g = C(1); bl = C(2); al = C(3); break;
                    }
                }
                rgba[dst] = r; rgba[dst + 1] = g; rgba[dst + 2] = bl; rgba[dst + 3] = al;
            }
            (prev, cur) = (cur, prev);
        }
        return rgba;
    }

    static int Sample(byte[] row, int x, int bits)
    {
        if (bits == 8) return row[x];
        int perByte = 8 / bits, b = row[x / perByte], shift = (perByte - 1 - x % perByte) * bits;
        return (b >> shift) & ((1 << bits) - 1);
    }

    static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    static int BE(byte[] b, int o) => (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];

    public static void Write(string path, int w, int h, byte[] rgba)
    {
        using var fs = File.Create(path);
        fs.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var ihdr = new byte[13];
        PutBE(ihdr, 0, w); PutBE(ihdr, 4, h); ihdr[8] = 8; ihdr[9] = 6;
        Chunk(fs, "IHDR", ihdr);
        int stride = w * 4 + 1;
        var raw = new byte[h * stride];
        for (int y = 0; y < h; y++) Buffer.BlockCopy(rgba, y * w * 4, raw, y * stride + 1, w * 4);
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.Optimal, true)) z.Write(raw, 0, raw.Length);
        Chunk(fs, "IDAT", ms.ToArray());
        Chunk(fs, "IEND", Array.Empty<byte>());
    }

    static void PutBE(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4]; PutBE(len, 0, data.Length); s.Write(len);
        var t = Encoding.ASCII.GetBytes(type); s.Write(t); s.Write(data);
        uint crc = 0xFFFFFFFF;
        foreach (var x in t.Concat(data)) { crc ^= x; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1; }
        var cb = new byte[4]; PutBE(cb, 0, (int)(crc ^ 0xFFFFFFFF)); s.Write(cb);
    }
}
