using System.IO.Compression;
using EnWallPaper.Core;
using SkiaSharp;

namespace EnWallPaper.Core.Tests;

public class ColorManagementTests
{
    [Fact]
    public void EmbeddedNonSrgbProfileIsConvertedToSrgbWhenDecoding()
    {
        using var bitmap = ColorManagement.DecodeSrgb(NonSrgbRedPng());
        var pixel = bitmap.GetPixel(0, 0);

        // The fixture's linear-gamma ICC profile uses half the sRGB red primary.
        // Input 128/255 therefore becomes linear sRGB 0.25098, independently encoded as:
        // 1.055 * 0.25098^(1/2.4) - 0.055 = 0.53807, or byte 137.
        Assert.InRange(pixel.Red, 136, 138);
        Assert.Equal(0, pixel.Green);
        Assert.Equal(0, pixel.Blue);
    }

    private static byte[] NonSrgbRedPng()
    {
        var profile = IccProfile();
        var iccp = System.Text.Encoding.ASCII.GetBytes("fixture\0\0").Concat(Zlib(profile)).ToArray();
        var ihdr = Concat(
            UInt32(1), UInt32(1), new byte[] { 8, 2, 0, 0, 0 });
        var scanline = Zlib(new byte[] { 0, 128, 0, 0 });
        return Concat(
            new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 },
            Chunk("IHDR", ihdr), Chunk("iCCP", iccp), Chunk("IDAT", scanline), Chunk("IEND", []));
    }

    private static byte[] IccProfile()
    {
        static byte[] Xyz(double x, double y, double z) => Concat(System.Text.Encoding.ASCII.GetBytes("XYZ "), new byte[4], Fixed(x), Fixed(y), Fixed(z));
        static byte[] GammaOne() => Concat(System.Text.Encoding.ASCII.GetBytes("curv"), new byte[4], UInt32(1), new byte[] { 1, 0, 0, 0 });

        var matrix = new[]
        {
            0.4360 * .5, 0.3851, 0.1431,
            0.2225 * .5, 0.7169, 0.0606,
            0.0139 * .5, 0.0971, 0.7141,
        };
        var tags = new List<(string Signature, byte[] Data)>
        {
            ("rXYZ", Xyz(matrix[0], matrix[3], matrix[6])),
            ("gXYZ", Xyz(matrix[1], matrix[4], matrix[7])),
            ("bXYZ", Xyz(matrix[2], matrix[5], matrix[8])),
            ("wtpt", Xyz(.9642, 1, .8249)),
            ("rTRC", GammaOne()), ("gTRC", GammaOne()), ("bTRC", GammaOne()),
        };
        var offset = 128 + 4 + tags.Count * 12;
        var entries = new List<byte[]>();
        var bodies = new List<byte[]>();
        var bodyLength = 0;
        foreach (var tag in tags)
        {
            while ((offset + bodyLength) % 4 != 0) { bodies.Add(new byte[1]); bodyLength++; }
            entries.Add(Concat(System.Text.Encoding.ASCII.GetBytes(tag.Signature), UInt32((uint)(offset + bodyLength)), UInt32((uint)tag.Data.Length)));
            bodies.Add(tag.Data);
            bodyLength += tag.Data.Length;
        }
        var size = offset + bodyLength;
        var header = new byte[128];
        Write(header, 0, UInt32((uint)size));
        Write(header, 8, UInt32(0x02100000));
        Write(header, 12, System.Text.Encoding.ASCII.GetBytes("mntr"));
        Write(header, 16, System.Text.Encoding.ASCII.GetBytes("RGB "));
        Write(header, 20, System.Text.Encoding.ASCII.GetBytes("XYZ "));
        Write(header, 24, new byte[] { 0x07, 0xE8, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0 });
        Write(header, 36, System.Text.Encoding.ASCII.GetBytes("acsp"));
        Write(header, 68, Fixed(.9642)); Write(header, 72, Fixed(1)); Write(header, 76, Fixed(.8249));
        return Concat(header, UInt32((uint)tags.Count), Concat(entries), Concat(bodies));
    }

    private static byte[] Chunk(string type, byte[] data)
    {
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        return Concat(UInt32((uint)data.Length), typeBytes, data, UInt32(Crc32(Concat(typeBytes, data))));
    }

    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return crc ^ 0xFFFFFFFFu;
    }

    private static byte[] Zlib(byte[] input)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.NoCompression, leaveOpen: true)) zlib.Write(input);
        return output.ToArray();
    }

    private static byte[] UInt32(uint value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
    private static byte[] Fixed(double value)
    {
        var v = (int)Math.Round(value * 65536);
        return UInt32((uint)v);
    }
    private static void Write(byte[] target, int offset, byte[] value) => Array.Copy(value, 0, target, offset, value.Length);
    private static byte[] Concat(params byte[][] arrays) => arrays.SelectMany(x => x).ToArray();
    private static byte[] Concat(IEnumerable<byte[]> arrays) => arrays.SelectMany(x => x).ToArray();
}
