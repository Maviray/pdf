using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Builds JPEG files segment by segment, starting with <c>SOI</c>. The reader never decodes a scan's data, so scan data
/// is any bytes a test gives. <see cref="End"/> adds <c>EOI</c>; a test that wants a file without one leaves it out.
/// </summary>
internal sealed class TestJpegBuilder
{
    private readonly List<byte> _bytes = [0xFF, 0xD8];

    /// <summary>The offset the next part starts at, for messages that name a byte.</summary>
    public int Length => _bytes.Count;

    /// <summary>A segment: <c>FF</c>, its marker, a length of 2 plus the payload's, and the payload.</summary>
    public TestJpegBuilder Segment(byte marker, ReadOnlySpan<byte> payload)
    {
        _bytes.Add(0xFF);
        _bytes.Add(marker);
        _bytes.Add((byte)((payload.Length + 2) >> 8));
        _bytes.Add((byte)(payload.Length + 2));
        _bytes.AddRange(payload);
        return this;
    }

    /// <summary>A JFIF <c>APP0</c>, version 1.02, with an RGB thumbnail of <paramref name="thumbnail"/> pixels.</summary>
    public TestJpegBuilder Jfif(byte units = 1, ushort x = 72, ushort y = 72, (byte Width, byte Height) thumbnail = default)
    {
        var payload = new List<byte>();
        payload.AddRange("JFIF\0"u8);
        payload.AddRange([1, 2, units, (byte)(x >> 8), (byte)x, (byte)(y >> 8), (byte)y, thumbnail.Width, thumbnail.Height]);
        payload.AddRange(Enumerable.Repeat((byte)0x7F, thumbnail.Width * thumbnail.Height * 3));
        return Segment(0xE0, [.. payload]);
    }

    /// <summary>A JFXX <c>APP0</c> holding a JPEG thumbnail.</summary>
    public TestJpegBuilder Jfxx() => Segment(0xE0, [.. "JFXX\0"u8, 0x10, 0xFF, 0xD8, 0xFF, 0xD9]);

    /// <summary>An Adobe <c>APP14</c>, version 100, with <paramref name="transform"/>.</summary>
    public TestJpegBuilder Adobe(byte transform = 1) => Segment(0xEE, [.. "Adobe"u8, 0, 100, 0, 0, 0, 0, transform]);

    /// <summary>An Exif <c>APP1</c> with the tags given (see <see cref="ExifPayload"/>).</summary>
    public TestJpegBuilder Exif(
        ushort? orientation = null,
        (uint Numerator, uint Denominator)? xResolution = null,
        (uint Numerator, uint Denominator)? yResolution = null,
        ushort? unit = null,
        bool bigEndian = false) =>
        Segment(0xE1, ExifPayload(orientation, xResolution, yResolution, unit, bigEndian));

    /// <summary>An <c>APPn</c> segment.</summary>
    public TestJpegBuilder App(int n, params byte[] payload) => Segment((byte)(0xE0 + n), payload);

    /// <summary>A <c>COM</c> segment.</summary>
    public TestJpegBuilder Comment(string text) => Segment(0xFE, Encoding.ASCII.GetBytes(text));

    /// <summary>A <c>DQT</c> with one table of 64 bytes, and a <c>DHT</c> with one small table.</summary>
    public TestJpegBuilder Tables()
    {
        Segment(0xDB, [0, .. Enumerable.Repeat((byte)1, 64)]);
        return Segment(0xC4, [0x00, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x00]);
    }

    /// <summary>A frame header: components with ids <paramref name="ids"/>, or 1 to <paramref name="components"/>.</summary>
    public TestJpegBuilder Frame(int width, int height, int components = 3, byte marker = 0xC0, byte precision = 8, byte[]? ids = null)
    {
        var payload = new List<byte> { precision, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, (byte)components };
        for (var i = 0; i < components; i++)
        {
            payload.AddRange([ids?[i] ?? (byte)(i + 1), 0x11, 0]);
        }

        return Segment(marker, [.. payload]);
    }

    /// <summary>A scan header for component 1, then <paramref name="data"/> as the scan's bytes.</summary>
    public TestJpegBuilder Scan(params byte[] data)
    {
        Segment(0xDA, [1, 1, 0x00, 0, 63, 0]);
        _bytes.AddRange(data);
        return this;
    }

    /// <summary>Bytes as they are.</summary>
    public TestJpegBuilder Raw(params byte[] bytes)
    {
        _bytes.AddRange(bytes);
        return this;
    }

    /// <summary><c>EOI</c>.</summary>
    public TestJpegBuilder End() => Raw(0xFF, 0xD9);

    public byte[] Build() => [.. _bytes];

    /// <summary>
    /// An Exif <c>APP1</c> payload: <c>Exif\0\0</c>, a TIFF header, and IFD0 with the tags given, in tag order, the
    /// rationals after it.
    /// </summary>
    public static byte[] ExifPayload(
        ushort? orientation = null,
        (uint Numerator, uint Denominator)? xResolution = null,
        (uint Numerator, uint Denominator)? yResolution = null,
        ushort? unit = null,
        bool bigEndian = false)
    {
        var entries = new List<(ushort Tag, ushort Type, uint Value)>();
        var rationals = new List<(uint, uint)>();
        var count = (orientation is null ? 0 : 1) + (xResolution is null ? 0 : 1) + (yResolution is null ? 0 : 1) + (unit is null ? 0 : 1);
        var dataStart = (uint)(8 + 2 + (count * 12) + 4);
        if (orientation is { } o)
        {
            entries.Add((0x0112, 3, o));
        }

        foreach (var (tag, rational) in new[] { ((ushort)0x011A, xResolution), ((ushort)0x011B, yResolution) })
        {
            if (rational is { } r)
            {
                entries.Add((tag, 5, dataStart + (uint)(rationals.Count * 8)));
                rationals.Add(r);
            }
        }

        if (unit is { } u)
        {
            entries.Add((0x0128, 3, u));
        }

        var tiff = new byte[dataStart + (rationals.Count * 8)];
        void U16(int at, ushort value)
        {
            if (bigEndian)
            {
                BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(at), value);
            }
            else
            {
                BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(at), value);
            }
        }

        void U32(int at, uint value)
        {
            if (bigEndian)
            {
                BinaryPrimitives.WriteUInt32BigEndian(tiff.AsSpan(at), value);
            }
            else
            {
                BinaryPrimitives.WriteUInt32LittleEndian(tiff.AsSpan(at), value);
            }
        }

        tiff[0] = tiff[1] = bigEndian ? (byte)'M' : (byte)'I';
        U16(2, 42);
        U32(4, 8);
        U16(8, (ushort)entries.Count);
        for (var i = 0; i < entries.Count; i++)
        {
            var at = 10 + (i * 12);
            U16(at, entries[i].Tag);
            U16(at + 2, entries[i].Type);
            U32(at + 4, 1);
            if (entries[i].Type == 3)
            {
                U16(at + 8, (ushort)entries[i].Value);
            }
            else
            {
                U32(at + 8, entries[i].Value);
            }
        }

        for (var i = 0; i < rationals.Count; i++)
        {
            U32((int)dataStart + (i * 8), rationals[i].Item1);
            U32((int)dataStart + (i * 8) + 4, rationals[i].Item2);
        }

        return [.. "Exif\0\0"u8, .. tiff];
    }
}
