using System.Buffers.Binary;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Builds BMP files from pixel values (P4.10 plan, Task 3): any header length, bits and masks, rows from the bottom or the
/// top, a palette, a gap before the pixels, and an embedded profile after them.
/// </summary>
internal sealed class TestBmpBuilder
{
    private const int FileHeaderLength = 14;
    private const uint Bitfields = 3;

    private readonly int _width;
    private readonly int _height;
    private readonly int _bits;
    private int _header = 40;
    private (byte R, byte G, byte B)[] _palette = [];
    private uint? _coloursUsed;
    private uint[] _masks = [];
    private uint _compression;
    private byte[] _data = [];
    private uint[]? _values;
    private bool _topDown;
    private (int X, int Y) _resolution;
    private int _gap;
    private uint? _offset;
    private (byte[] Bytes, uint Space)? _profile;

    public TestBmpBuilder(int width, int height, int bits)
    {
        _width = width;
        _height = height;
        _bits = bits;
    }

    /// <summary>The header's length: 12, or 40 and more.</summary>
    public TestBmpBuilder Header(int length)
    {
        _header = length;
        return this;
    }

    public TestBmpBuilder Palette(params (byte R, byte G, byte B)[] colours)
    {
        _palette = colours;
        return this;
    }

    /// <summary>The number of colours that the header gives, in place of the palette's.</summary>
    public TestBmpBuilder ColoursUsed(uint colours)
    {
        _coloursUsed = colours;
        return this;
    }

    /// <summary>The red, green, blue and, in a header of 56 bytes and more, alpha masks. Sets <c>BI_BITFIELDS</c>.</summary>
    public TestBmpBuilder Masks(params uint[] masks)
    {
        _masks = masks;
        return Compression(Bitfields);
    }

    public TestBmpBuilder Compression(uint compression)
    {
        _compression = compression;
        return this;
    }

    /// <summary>Each pixel's bits, row by row from the top.</summary>
    public TestBmpBuilder Values(params uint[] pixels)
    {
        _values = pixels;
        return this;
    }

    /// <summary>The pixel data, as given instead of made from the values.</summary>
    public TestBmpBuilder Data(params byte[] bytes)
    {
        (_values, _data) = (null, bytes);
        return this;
    }

    public TestBmpBuilder TopDown()
    {
        _topDown = true;
        return this;
    }

    /// <summary>Pixels a metre.</summary>
    public TestBmpBuilder Resolution(int x, int y)
    {
        _resolution = (x, y);
        return this;
    }

    /// <summary>Bytes of 0xEE between the palette and the pixels.</summary>
    public TestBmpBuilder Gap(int bytes)
    {
        _gap = bytes;
        return this;
    }

    /// <summary>Where the file header says that the pixels start, whatever is there.</summary>
    public TestBmpBuilder Offset(uint offset)
    {
        _offset = offset;
        return this;
    }

    /// <summary>A profile after the pixels, in a header of 124 bytes, with its colour space: <c>MBED</c>, <c>LINK</c> or 0.</summary>
    public TestBmpBuilder Profile(byte[] profile, uint space = 0x4D424544)
    {
        _profile = (profile, space);
        return this;
    }

    public byte[] Build()
    {
        var data = _values is null ? _data : Rows(_values);
        var masksAfter = _header == 40 && _compression == Bitfields ? 4 * _masks.Length : 0;
        byte[] palette = [.. _palette.SelectMany(colour => (byte[])[colour.B, colour.G, colour.R, .. _header == 12 ? [] : new byte[1]])];
        var pixels = FileHeaderLength + _header + masksAfter + palette.Length + _gap;
        var profile = _profile?.Bytes ?? [];

        var file = new byte[pixels + data.Length + profile.Length];
        "BM"u8.CopyTo(file);
        Put(2, (uint)file.Length);
        Put(10, _offset ?? (uint)pixels);
        Put(FileHeaderLength, (uint)_header);
        if (_header == 12)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(18), (ushort)_width);
            BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(20), (ushort)_height);
            file[22] = 1;
            file[24] = (byte)_bits;
        }
        else
        {
            Put(18, (uint)_width);
            Put(22, (uint)(_topDown ? -_height : _height));
            file[26] = 1;
            file[28] = (byte)_bits;
            Put(30, _compression);
            Put(34, (uint)data.Length);
            Put(38, (uint)_resolution.X);
            Put(42, (uint)_resolution.Y);
            Put(46, _coloursUsed ?? (uint)_palette.Length);
            for (var i = 0; i < _masks.Length; i++)
            {
                Put(54 + (4 * i), _masks[i]);
            }

            if (_profile is { } given)
            {
                Put(FileHeaderLength + 56, given.Space);
                Put(FileHeaderLength + 112, (uint)(pixels + data.Length - FileHeaderLength));
                Put(FileHeaderLength + 116, (uint)given.Bytes.Length);
            }
        }

        palette.CopyTo(file, pixels - _gap - palette.Length);
        file.AsSpan(pixels - _gap, _gap).Fill(0xEE);
        data.CopyTo(file, pixels);
        profile.CopyTo(file, pixels + data.Length);
        return file;

        void Put(int at, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(at), value);
    }

    /// <summary>
    /// Indices coded as <c>RLE8</c> or <c>RLE4</c>, from the bottom row: in runs, or with <paramref name="absolute"/> as they
    /// are wherever a row has three left that don't repeat, and with <paramref name="even"/> only in even counts.
    /// </summary>
    public static byte[] RunLengths(int bits, int width, byte[] indices, bool absolute, bool even = false)
    {
        var data = new List<byte>();
        foreach (var row in indices.Chunk(width).Reverse())
        {
            for (var x = 0; x < width;)
            {
                // A run of 4 bits holds two colours in turn.
                var (period, length) = (bits == 4 ? 2 : 1, 1);
                while (length < 255 && x + length < width && (length < period || row[x + length] == row[x + length - period]))
                {
                    length++;
                }

                var most = Math.Min(width - x, even ? 6 : 7);
                most -= even ? most % 2 : 0;
                if (absolute && length <= period && most >= 3)
                {
                    length = most;
                    var bytes = bits == 4 ? Packed(row.AsSpan(x, length)) : row[x..(x + length)];
                    data.AddRange([0, (byte)length, .. bytes, .. new byte[bytes.Length % 2]]);
                }
                else
                {
                    var second = x + 1 < width ? row[x + 1] : 0;
                    data.AddRange([(byte)length, (byte)(bits == 4 ? (row[x] << 4) | second : row[x])]);
                }

                x += length;
            }

            data.AddRange([0, 0]);
        }

        // The last row ends the bitmap.
        data[^1] = 1;
        return [.. data];

        static byte[] Packed(ReadOnlySpan<byte> nibbles)
        {
            var bytes = new byte[(nibbles.Length + 1) / 2];
            for (var i = 0; i < nibbles.Length; i++)
            {
                bytes[i / 2] |= (byte)(nibbles[i] << (i % 2 == 0 ? 4 : 0));
            }

            return bytes;
        }
    }

    private byte[] Rows(uint[] values)
    {
        var stride = ((_width * _bits) + 31) / 32 * 4;
        var data = new byte[stride * _height];
        for (var i = 0; i < values.Length; i++)
        {
            var (x, y) = (i % _width, i / _width);
            var row = data.AsSpan(stride * (_topDown ? y : _height - 1 - y), stride);
            if (_bits < 8)
            {
                row[x * _bits / 8] |= (byte)(values[i] << (8 - _bits - (x * _bits % 8)));
                continue;
            }

            for (var b = 0; b < _bits / 8; b++)
            {
                row[(x * _bits / 8) + b] = (byte)(values[i] >> (8 * b));
            }
        }

        return data;
    }
}
