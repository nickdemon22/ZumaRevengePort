using System;
using System.IO;
using System.Text;

// Converts XNB Texture2D (SurfaceFormat.Color, raw RGBA) to DXT5 (SurfaceFormat.Dxt5).
// Keeps the XNB structure identical so MonoGame's ContentManager loads it unchanged.
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args[0] == "info")
        {
            for (int i = 1; i < args.Length; i++)
            {
                Info(args[i]);
            }
            return 0;
        }

        if (args.Length == 0)
        {
            Console.WriteLine("usage: xnbdxt <file-or-dir> [...]");
            return 1;
        }

        long before = 0, after = 0;
        int converted = 0, skipped = 0;
        foreach (string arg in args)
        {
            if (Directory.Exists(arg))
            {
                foreach (string file in Directory.GetFiles(arg, "*.xnb", SearchOption.AllDirectories))
                {
                    ConvertFile(file, ref before, ref after, ref converted, ref skipped);
                }
            }
            else if (File.Exists(arg))
            {
                ConvertFile(arg, ref before, ref after, ref converted, ref skipped);
            }
        }

        Console.WriteLine($"converted={converted} skipped={skipped} {before / 1048576.0:0.0} MB -> {after / 1048576.0:0.0} MB");
        return 0;
    }

    private static void Info(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        int pos = 6;
        pos += 4;
        int readers = Read7Bit(data, ref pos);
        var types = new List<string>();
        for (int i = 0; i < readers; i++)
        {
            int len = Read7Bit(data, ref pos);
            types.Add(Encoding.UTF8.GetString(data, pos, len));
            pos += len + 4;
        }
        int shared = Read7Bit(data, ref pos);
        for (int i = 0; i < shared; i++) Read7Bit(data, ref pos);
        int typeId = Read7Bit(data, ref pos);
        int format = BitConverter.ToInt32(data, pos);
        int w = BitConverter.ToInt32(data, pos + 4);
        int h = BitConverter.ToInt32(data, pos + 8);
        int mips = BitConverter.ToInt32(data, pos + 12);
        pos += 16;
        var sizes = new List<int>();
        for (int m = 0; m < mips; m++)
        {
            int s = BitConverter.ToInt32(data, pos);
            pos += 4 + s;
            sizes.Add(s);
        }
        Console.WriteLine($"{Path.GetFileName(path)}: reader={types[0]} shared={shared} typeId={typeId} fmt={format} {w}x{h} mips={mips} sizes=[{string.Join(",", sizes)}] len={data.Length}");
    }

    private static void ConvertFile(string path, ref long before, ref long after, ref int converted, ref int skipped)
    {
        byte[] data = File.ReadAllBytes(path);
        before += data.Length;

        int pos = 0;
        if (data.Length < 10 || data[0] != 'X' || data[1] != 'N' || data[2] != 'B')
        {
            skipped++;
            after += data.Length;
            return;
        }

        pos = 6; // magic + platform + version + flags
        pos += 4; // file size
        int readerCount = Read7Bit(data, ref pos);
        for (int i = 0; i < readerCount; i++)
        {
            int len = Read7Bit(data, ref pos);
            pos += len;
            pos += 4; // reader version
        }
        int sharedResources = Read7Bit(data, ref pos);
        for (int i = 0; i < sharedResources; i++)
        {
            pos += 4; // shared resource count is followed by object ids; atlases have none
        }
        int typeId = Read7Bit(data, ref pos);

        int payloadStart = pos;
        int format = BitConverter.ToInt32(data, pos);
        int width = BitConverter.ToInt32(data, pos + 4);
        int height = BitConverter.ToInt32(data, pos + 8);
        int mipCount = BitConverter.ToInt32(data, pos + 12);
        pos += 16;

        if (format != 0 || width <= 0 || height <= 0 || mipCount <= 0 || mipCount > 12)
        {
            skipped++;
            after += data.Length;
            return;
        }

        // MonoGame's DXT reader only accepts block-aligned sizes.
        if ((width % 4) != 0 || (height % 4) != 0)
        {
            skipped++;
            after += data.Length;
            return;
        }

        // Validate payload size before touching anything.
        int probe = pos;
        long expected = 0;
        for (int mip = 0; mip < mipCount; mip++)
        {
            if (probe + 4 > data.Length)
            {
                skipped++;
                after += data.Length;
                return;
            }
            int size = BitConverter.ToInt32(data, probe);
            probe += 4;
            if (size < 0 || probe + size > data.Length)
            {
                skipped++;
                after += data.Length;
                return;
            }
            expected += size;
            probe += size;
        }

        // Nothing to gain if the texture already is smaller than its DXT5 version.
        long dxtSize = 0;
        int w = width, h = height;
        for (int mip = 0; mip < mipCount; mip++)
        {
            dxtSize += Blocks(w) * Blocks(h) * 16;
            w = Math.Max(1, w / 2);
            h = Math.Max(1, h / 2);
        }
        if (dxtSize >= expected)
        {
            skipped++;
            after += data.Length;
            return;
        }

        MemoryStream output = new MemoryStream(data.Length);
        output.Write(data, 0, payloadStart);
        WriteInt(output, 6); // SurfaceFormat.Dxt5
        WriteInt(output, width);
        WriteInt(output, height);
        WriteInt(output, mipCount);

        w = width;
        h = height;
        for (int mip = 0; mip < mipCount; mip++)
        {
            int size = BitConverter.ToInt32(data, pos);
            pos += 4;
            byte[] rgba = new byte[size];
            Buffer.BlockCopy(data, pos, rgba, 0, size);
            pos += size;

            byte[] blocks = EncodeDxt5(rgba, w, h);
            WriteInt(output, blocks.Length);
            output.Write(blocks, 0, blocks.Length);

            w = Math.Max(1, w / 2);
            h = Math.Max(1, h / 2);
        }

        byte[] result = output.ToArray();
        int newSize = result.Length;
        result[6] = (byte)newSize;
        result[7] = (byte)(newSize >> 8);
        result[8] = (byte)(newSize >> 16);
        result[9] = (byte)(newSize >> 24);
        File.WriteAllBytes(path, result);
        after += newSize;
        converted++;
    }

    private static int Blocks(int v) => Math.Max(1, (v + 3) / 4);

    private static void WriteInt(Stream s, int v)
    {
        s.WriteByte((byte)v);
        s.WriteByte((byte)(v >> 8));
        s.WriteByte((byte)(v >> 16));
        s.WriteByte((byte)(v >> 24));
    }

    private static int Read7Bit(byte[] data, ref int pos)
    {
        int value = 0;
        int shift = 0;
        byte b;
        do
        {
            b = data[pos++];
            value |= (b & 0x7F) << shift;
            shift += 7;
        }
        while ((b & 0x80) != 0);
        return value;
    }

    private static byte[] EncodeDxt5(byte[] rgba, int width, int height)
    {
        int bw = Blocks(width);
        int bh = Blocks(height);
        byte[] outp = new byte[bw * bh * 16];
        int o = 0;
        byte[] rr = new byte[16], gg = new byte[16], bb = new byte[16], aa = new byte[16];
        Span<byte> r = rr, g = gg, b = bb, a = aa;
        for (int by = 0; by < bh; by++)
        {
            for (int bx = 0; bx < bw; bx++)
            {
                for (int y = 0; y < 4; y++)
                {
                    for (int x = 0; x < 4; x++)
                    {
                        int px = Math.Min(width - 1, bx * 4 + x);
                        int py = Math.Min(height - 1, by * 4 + y);
                        int src = (py * width + px) * 4;
                        int i = y * 4 + x;
                        r[i] = rgba[src];
                        g[i] = rgba[src + 1];
                        b[i] = rgba[src + 2];
                        a[i] = rgba[src + 3];
                    }
                }

                EncodeAlpha(a, outp, o, out int alphaBytes);
                o += 8;
                EncodeColor(r, g, b, outp, o);
                o += 8;
            }
        }
        return outp;
    }

    private static void EncodeAlpha(Span<byte> a, byte[] outp, int o, out int written)
    {
        byte min = 255, max = 0;
        for (int i = 0; i < 16; i++)
        {
            if (a[i] < min) min = a[i];
            if (a[i] > max) max = a[i];
        }
        outp[o] = max;
        outp[o + 1] = min;
        written = 2;

        if (max == min)
        {
            for (int k = 2; k < 8; k++) outp[o + k] = 0;
            return;
        }

        int[] palette = new int[8];
        palette[0] = max;
        palette[1] = min;
        for (int k = 1; k <= 6; k++)
        {
            palette[k + 1] = ((7 - k) * max + k * min) / 7;
        }

        ulong bits = 0;
        for (int i = 0; i < 16; i++)
        {
            int best = 0;
            int bestErr = int.MaxValue;
            for (int k = 0; k < 8; k++)
            {
                int err = Math.Abs(a[i] - palette[k]);
                if (err < bestErr)
                {
                    bestErr = err;
                    best = k;
                }
            }
            bits |= (ulong)best << (3 * i);
        }
        for (int k = 0; k < 6; k++)
        {
            outp[o + 2 + k] = (byte)(bits >> (8 * k));
        }
    }

    private static void EncodeColor(Span<byte> r, Span<byte> g, Span<byte> b, byte[] outp, int o)
    {
        int minR = 255, minG = 255, minB = 255;
        int maxR = 0, maxG = 0, maxB = 0;
        for (int i = 0; i < 16; i++)
        {
            if (r[i] < minR) minR = r[i];
            if (g[i] < minG) minG = g[i];
            if (b[i] < minB) minB = b[i];
            if (r[i] > maxR) maxR = r[i];
            if (g[i] > maxG) maxG = g[i];
            if (b[i] > maxB) maxB = b[i];
        }

        // Shrink the range slightly: reduces the blockiness of min/max endpoints.
        int insetR = (maxR - minR) / 16;
        int insetG = (maxG - minG) / 16;
        int insetB = (maxB - minB) / 16;
        int hiR = maxR - insetR, hiG = maxG - insetG, hiB = maxB - insetB;
        int loR = minR + insetR, loG = minG + insetG, loB = minB + insetB;

        int c0 = Pack565(hiR, hiG, hiB);
        int c1 = Pack565(loR, loG, loB);
        if (c0 < c1)
        {
            int t = c0; c0 = c1; c1 = t;
        }

        outp[o] = (byte)c0;
        outp[o + 1] = (byte)(c0 >> 8);
        outp[o + 2] = (byte)c1;
        outp[o + 3] = (byte)(c1 >> 8);

        int[] cr = new int[4];
        int[] cg = new int[4];
        int[] cb = new int[4];
        Unpack565(c0, out cr[0], out cg[0], out cb[0]);
        Unpack565(c1, out cr[1], out cg[1], out cb[1]);
        cr[2] = (2 * cr[0] + cr[1]) / 3;
        cg[2] = (2 * cg[0] + cg[1]) / 3;
        cb[2] = (2 * cb[0] + cb[1]) / 3;
        cr[3] = (cr[0] + 2 * cr[1]) / 3;
        cg[3] = (cg[0] + 2 * cg[1]) / 3;
        cb[3] = (cb[0] + 2 * cb[1]) / 3;

        uint indices = 0;
        for (int i = 0; i < 16; i++)
        {
            int best = 0;
            int bestErr = int.MaxValue;
            for (int k = 0; k < 4; k++)
            {
                int dr = r[i] - cr[k];
                int dg = g[i] - cg[k];
                int db = b[i] - cb[k];
                int err = dr * dr + dg * dg + db * db;
                if (err < bestErr)
                {
                    bestErr = err;
                    best = k;
                }
            }
            indices |= (uint)best << (2 * i);
        }
        for (int k = 0; k < 4; k++)
        {
            outp[o + 4 + k] = (byte)(indices >> (8 * k));
        }
    }

    private static int Pack565(int r, int g, int b)
    {
        return ((r * 31 / 255) << 11) | ((g * 63 / 255) << 5) | (b * 31 / 255);
    }

    private static void Unpack565(int c, out int r, out int g, out int b)
    {
        int r5 = (c >> 11) & 31;
        int g6 = (c >> 5) & 63;
        int b5 = c & 31;
        r = (r5 << 3) | (r5 >> 2);
        g = (g6 << 2) | (g6 >> 4);
        b = (b5 << 3) | (b5 >> 2);
    }
}