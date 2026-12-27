using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Builds GIF files from a frame's indices (P4.10 plan, Task 2): its place on the canvas, its tables, extensions and blocks.
/// The LZW writer is its own. The indices needn't fill the frame, so a file can say that it is large and hold little.
/// </summary>
internal sealed class TestGifBuilder
{
    private const int LargestCode = 4_095;

    private readonly int _width;
    private readonly int _height;
    private readonly byte[] _table;
    private readonly List<byte> _before = [];
    private readonly List<byte> _after = [];
    private (int Width, int Height)? _canvas;
    private (int X, int Y) _at;
    private string _version = "GIF89a";
    private int? _codeSize;
    private bool _interlaced;
    private bool _localTable;
    private bool _keepFullTable;
    private int _blockLength = 255;
    private byte[] _pixels = [];
    private byte[]? _imageData;

    /// <param name="width">The frame's width.</param>
    /// <param name="height">The frame's height.</param>
    /// <param name="table">2, 4, 8 and so on up to 256 colours, or none for a file without a colour table.</param>
    public TestGifBuilder(int width, int height, params (byte R, byte G, byte B)[] table)
    {
        _width = width;
        _height = height;
        _table = [.. table.SelectMany(colour => new[] { colour.R, colour.G, colour.B })];
    }

    /// <summary>The frame's indices, row by row from the top.</summary>
    public TestGifBuilder Pixels(params byte[] indices)
    {
        _pixels = indices;
        return this;
    }

    /// <summary>The image data, as given instead of coded from the pixels.</summary>
    public TestGifBuilder ImageData(params byte[] data)
    {
        _imageData = data;
        return this;
    }

    public TestGifBuilder Canvas(int width, int height)
    {
        _canvas = (width, height);
        return this;
    }

    /// <summary>The frame's place on the canvas.</summary>
    public TestGifBuilder At(int x, int y)
    {
        _at = (x, y);
        return this;
    }

    public TestGifBuilder Version(string version)
    {
        _version = version;
        return this;
    }

    /// <summary>The code size written, in place of the one that goes with the table: its bits, at least 2.</summary>
    public TestGifBuilder CodeSize(int size)
    {
        _codeSize = size;
        return this;
    }

    /// <summary>A graphic control extension before the image, with a transparent index.</summary>
    public TestGifBuilder Transparent(byte index) => Before(GraphicControl(index));

    public TestGifBuilder Interlaced()
    {
        _interlaced = true;
        return this;
    }

    /// <summary>The colour table goes with the frame, not with the file.</summary>
    public TestGifBuilder LocalTable()
    {
        _localTable = true;
        return this;
    }

    /// <summary>A full code table is kept to the end, not cleared.</summary>
    public TestGifBuilder KeepFullTable()
    {
        _keepFullTable = true;
        return this;
    }

    /// <summary>Blocks between the screen's colour table and the image.</summary>
    public TestGifBuilder Before(params byte[] blocks)
    {
        _before.AddRange(blocks);
        return this;
    }

    /// <summary>Blocks between the image and the trailer.</summary>
    public TestGifBuilder After(params byte[] blocks)
    {
        _after.AddRange(blocks);
        return this;
    }

    /// <summary>The image data's bytes in each of its blocks, 1 to 255.</summary>
    public TestGifBuilder BlockLength(int bytes)
    {
        _blockLength = bytes;
        return this;
    }

    public byte[] Build()
    {
        var entries = _table.Length / 3;
        var bits = entries == 0 ? 0 : int.Log2(entries);
        var tableFlags = entries == 0 ? 0 : 0x80 | (bits - 1);
        var size = _codeSize ?? Math.Max(2, bits);
        var canvas = _canvas ?? (_width, _height);
        return
        [
            .. Encoding.ASCII.GetBytes(_version),
            .. Words(canvas.Width, canvas.Height),
            (byte)(_localTable ? 0 : tableFlags), 0, 0,
            .. _localTable ? [] : _table,
            .. _before,
            0x2C, .. Words(_at.X, _at.Y, _width, _height),
            (byte)((_localTable ? tableFlags : 0) | (_interlaced ? 0x40 : 0)),
            .. _localTable ? _table : [],
            (byte)size,
            .. Blocks(_blockLength, _imageData ?? Coded(size)),
            .. _after,
            0x3B,
        ];
    }

    /// <summary>A graphic control extension, with a transparent index or without one.</summary>
    public static byte[] GraphicControl(byte? transparent) =>
        [0x21, 0xF9, 4, (byte)(transparent is null ? 0 : 1), 0, 0, transparent ?? 0, 0];

    /// <summary>Data in blocks of at most <paramref name="length"/> bytes, and the empty one that ends them.</summary>
    public static byte[] Blocks(int length, params byte[] data) =>
        [.. data.Chunk(length).SelectMany(block => (byte[])[(byte)block.Length, .. block]), 0];

    /// <summary>Codes packed as LZW writes them, given in full, a clear code to start with too. Each is as wide as a reader
    /// expects it.</summary>
    public static byte[] Codes(int codeSize, params int[] codes)
    {
        var (clear, writer) = (1 << codeSize, new List<byte>());
        var (width, next, first) = (codeSize + 1, clear + 2, true);
        var (held, bits) = (0, 0);
        foreach (var code in codes)
        {
            held |= code << bits;
            for (bits += width; bits >= 8; bits -= 8)
            {
                writer.Add((byte)held);
                held >>= 8;
            }

            // A reader adds a string for each code but the first after a clear code.
            if (code == clear)
            {
                (width, next, first) = (codeSize + 1, clear + 2, true);
            }
            else if (first)
            {
                first = false;
            }
            else if (next <= LargestCode && ++next == 1 << width && width < 12)
            {
                width++;
            }
        }

        if (bits > 0)
        {
            writer.Add((byte)held);
        }

        return [.. writer];
    }

    private static byte[] Words(params int[] values)
    {
        var bytes = new byte[2 * values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2 * i), (ushort)values[i]);
        }

        return bytes;
    }

    // Each code is the longest string that the codes so far hold, and adds that string with the next pixel.
    private byte[] Coded(int size)
    {
        var (clear, end) = (1 << size, (1 << size) + 1);
        var codes = new List<int> { clear };
        var strings = new Dictionary<(int Prefix, byte Pixel), int>();
        var (next, current) = (end + 1, -1);
        foreach (var pixel in Ordered())
        {
            if (current < 0)
            {
                current = pixel;
            }
            else if (strings.TryGetValue((current, pixel), out var longer))
            {
                current = longer;
            }
            else
            {
                codes.Add(current);
                if (next <= LargestCode)
                {
                    strings.Add((current, pixel), next++);
                }
                else if (!_keepFullTable)
                {
                    codes.Add(clear);
                    strings.Clear();
                    next = end + 1;
                }

                current = pixel;
            }
        }

        if (current >= 0)
        {
            codes.Add(current);
        }

        return Codes(size, [.. codes, end]);
    }

    // An interlaced frame's rows: every eighth from 0, every eighth from 4, every fourth from 2, and every other from 1.
    private IEnumerable<byte> Ordered()
    {
        if (!_interlaced)
        {
            return _pixels;
        }

        var rows = _pixels.Chunk(_width).ToList();
        int[] order = [.. Every(0, 8), .. Every(4, 8), .. Every(2, 4), .. Every(1, 2)];
        return order.SelectMany(row => rows[row]);

        IEnumerable<int> Every(int first, int step)
        {
            for (var row = first; row < rows.Count; row += step)
            {
                yield return row;
            }
        }
    }
}
