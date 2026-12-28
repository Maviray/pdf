namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Writes a WebP's lossless data from its pixels (P4.11 plan, Task 2), by RFC 9649, section 3: the transforms in the order of
/// the calls, then literals, copies and colour cache codes. Its forward transforms and its codes are its own.
/// </summary>
/// <param name="width">The width in pixels.</param>
/// <param name="height">The height in pixels.</param>
/// <param name="argb">The pixels, row by row from the top, with alpha in the highest byte.</param>
internal sealed class TestVp8lWriter(int width, int height, params uint[] argb)
{
    private const uint Opaque = 0xFF000000;
    private const int LengthCodes = 24;
    private const int DistanceCodes = 40;

    // The pixels to the left and above that distance codes 1 to 120 name, the nearest first; of two as near, the one less to
    // the side, and of those the one to the left.
    private static readonly (int Left, int Up)[] Near =
    [
        .. from up in Enumerable.Range(0, 8)
           from left in Enumerable.Range(-7, 16)
           where up > 0 || left > 0
           orderby (left * left) + (up * up), Math.Abs(left), left < 0
           select (left, up),
    ];

    private readonly List<Func<TestBitWriter, Picture, Picture>> _transforms = [];
    private int _cacheBits;
    private int _groupBits;
    private Func<int, int, int>? _group;
    private Func<int, (int Length, int DistanceCode)?>? _copies;
    private bool _skewed;
    private bool _normalOnly;
    private bool? _alphaBit;

    /// <summary>How many pixels back <paramref name="code"/> reaches in a picture <paramref name="width"/> pixels across.</summary>
    public static int Distance(int code, int width) =>
        code > Near.Length ? code - Near.Length : Math.Max(1, Near[code - 1].Left + (Near[code - 1].Up * width));

    /// <summary>
    /// The data of an image whose every pixel is <paramref name="argb"/>: each code has one symbol, so the pixels take no bits,
    /// and an image of any size takes a few bytes. The header says that it has no alpha.
    /// </summary>
    public static byte[] OneColour(int width, int height, uint argb) =>
    [
        .. TestWebP.Header(width, height),
        .. new TestBitWriter().Put(0, 3)
            .PutSimpleCode((byte)(argb >> 8)).PutSimpleCode((byte)(argb >> 16)).PutSimpleCode((byte)argb).PutSimpleCode((byte)(argb >> 24))
            .PutSimpleCode(0).ToArray(),
    ];

    /// <summary>Subtracts what each pixel's neighbours predict, by the mode of its block of 2^<paramref name="bits"/>.</summary>
    public TestVp8lWriter Predict(int bits, Func<int, int, int> mode) => Add((writer, picture) =>
    {
        var modes = Blocks(picture, bits, (x, y) => mode(x, y));
        PutHeader(writer, 0, bits);
        PutImage(writer, modes with { Pixels = [.. modes.Pixels.Select(value => Opaque | (value << 8))] }, false);
        return picture.Map((x, y, pixel) => Each(
            (value, predicted) => value - predicted, pixel, Predicted(picture, x, y, (int)modes[x >> bits, y >> bits])));
    });

    /// <summary>
    /// Subtracts from red a part of green, and from blue a part of green and one of red, by the element of its block of
    /// 2^<paramref name="bits"/>: from the lowest byte the green in red, the green in blue and the red in blue.
    /// </summary>
    public TestVp8lWriter Colour(int bits, Func<int, int, uint> element) => Add((writer, picture) =>
    {
        var elements = Blocks(picture, bits, (x, y) => element(x, y));
        PutHeader(writer, 1, bits);
        PutImage(writer, elements with { Pixels = [.. elements.Pixels.Select(value => Opaque | value)] }, false);
        return picture.Map((x, y, pixel) =>
        {
            var (red, green, blue) = (Channel(pixel, 2), Channel(pixel, 1), Channel(pixel, 0));
            var parts = elements[x >> bits, y >> bits];
            return (pixel & 0xFF00FF00)
                | ((uint)(byte)(red - Part(parts, green)) << 16)
                | (byte)(blue - Part(parts >> 8, green) - Part(parts >> 16, red));
        });

        static int Part(uint part, int colour) => ((sbyte)part * (sbyte)colour) >> 5;
    });

    /// <summary>Subtracts green from red and from blue.</summary>
    public TestVp8lWriter Green() => Add((writer, picture) =>
    {
        writer.Put(1, 1).Put(2, 2);
        return picture.Map((_, _, pixel) => Each((value, green) => value - green, pixel, ((pixel >> 8) & 255) * 0x00010001u));
    });

    /// <summary>
    /// Writes a palette's indices in place of the pixels, 2, 4 or 8 to a pixel where they fit. Without
    /// <paramref name="colours"/> it is of the pixels' own. A pixel of 0 that it lacks gets the last index that fits, which is
    /// past it.
    /// </summary>
    public TestVp8lWriter Palette(params uint[] colours) => Add((writer, picture) =>
    {
        uint[] table = colours.Length > 0 ? colours : [.. picture.Pixels.Distinct().Order()];
        writer.Put(1, 1).Put(3, 2).Put((uint)table.Length - 1, 8);
        PutImage(
            writer,
            new Picture(table.Length, [.. table.Select((colour, i) => Each((value, before) => value - before, colour, i == 0 ? 0 : table[i - 1]))]),
            false);

        var bits = table.Length <= 2 ? 3 : table.Length <= 4 ? 2 : table.Length <= 16 ? 1 : 0;
        var indexBits = 8 >> bits;
        var bundled = new Picture(Up(picture.Width, bits), new uint[Up(picture.Width, bits) * picture.Height]);
        Array.Fill(bundled.Pixels, Opaque);
        for (var i = 0; i < picture.Pixels.Length; i++)
        {
            var (x, y) = (i % picture.Width, i / picture.Width);
            var index = Array.IndexOf(table, picture.Pixels[i]);
            if (index < 0)
            {
                index = picture.Pixels[i] == 0 && table.Length < 1 << indexBits
                    ? (1 << indexBits) - 1
                    : throw new InvalidOperationException($"The palette lacks {picture.Pixels[i]:X8}.");
            }

            bundled.Pixels[(y * bundled.Width) + (x >> bits)] |= (uint)index << (8 + ((x & ((1 << bits) - 1)) * indexBits));
        }

        return bundled;
    });

    /// <summary>A colour cache of 2^<paramref name="bits"/> in each image, used for most of the pixels that it holds.</summary>
    public TestVp8lWriter Cache(int bits)
    {
        _cacheBits = bits;
        return this;
    }

    /// <summary>The group of codes for each block of 2^<paramref name="bits"/>. The numbers may leave gaps.</summary>
    public TestVp8lWriter Groups(int bits, Func<int, int, int> group)
    {
        (_groupBits, _group) = (bits, group);
        return this;
    }

    /// <summary>Copies in place of the pixels from the one at the number given, where <paramref name="at"/> gives one.</summary>
    public TestVp8lWriter Copies(Func<int, (int Length, int DistanceCode)?> at)
    {
        _copies = at;
        return this;
    }

    /// <summary>Codes of up to 15 bits.</summary>
    public TestVp8lWriter SkewedCodes()
    {
        _skewed = true;
        return this;
    }

    /// <summary>No simple codes.</summary>
    public TestVp8lWriter NormalCodes()
    {
        _normalOnly = true;
        return this;
    }

    /// <summary>The alpha bit, in place of the one that goes with the pixels.</summary>
    public TestVp8lWriter AlphaBit(bool alpha)
    {
        _alphaBit = alpha;
        return this;
    }

    /// <summary>A <c>VP8L</c> chunk's data.</summary>
    public byte[] Build()
    {
        var writer = new TestBitWriter();
        var picture = new Picture(width, argb);
        if (argb.Length != width * height)
        {
            throw new InvalidOperationException($"{argb.Length} pixels aren't {width} by {height}.");
        }

        foreach (var transform in _transforms)
        {
            picture = transform(writer, picture);
        }

        writer.Put(0, 1);
        PutImage(writer, picture, true);
        return [.. TestWebP.Header(width, height, _alphaBit ?? argb.Any(pixel => pixel < Opaque)), .. writer.ToArray()];
    }

    /// <summary>The prefix code of a length or a distance code, and its extra bits.</summary>
    public static (int Prefix, uint Extra, int Count) Prefixed(int value)
    {
        if (value <= 4)
        {
            return (value - 1, 0, 0);
        }

        var count = int.Log2(value - 1) - 1;
        return ((2 * count) + ((value - 1) >> count), (uint)((value - 1) & ((1 << count) - 1)), count);
    }

    private static int Up(int size, int bits) => (size + (1 << bits) - 1) >> bits;

    private static int Channel(uint pixel, int channel) => (byte)(pixel >> (8 * channel));

    // Each of the four channels of two pixels, by a function whose result is taken modulo 256.
    private static uint Each(Func<int, int, int> of, uint a, uint b)
    {
        var result = 0u;
        for (var channel = 0; channel < 4; channel++)
        {
            result |= (uint)(byte)of(Channel(a, channel), Channel(b, channel)) << (8 * channel);
        }

        return result;
    }

    private static uint Average(uint a, uint b) => Each((x, y) => (x + y) / 2, a, b);

    private static uint Predicted(Picture picture, int x, int y, int mode)
    {
        if (x == 0 || y == 0)
        {
            return x > 0 ? picture[x - 1, y] : y > 0 ? picture[x, y - 1] : Opaque;
        }

        // The pixel to the upper right of a row's last one is the first of its own row.
        var (left, top, topLeft) = (picture[x - 1, y], picture[x, y - 1], picture[x - 1, y - 1]);
        var topRight = picture.Pixels[((y - 1) * picture.Width) + x + 1];
        switch (mode)
        {
            case 0:
                return Opaque;
            case 1:
                return left;
            case 2:
                return top;
            case 3:
                return topRight;
            case 4:
                return topLeft;
            case 5:
                return Average(Average(left, topRight), top);
            case 6:
                return Average(left, topLeft);
            case 7:
                return Average(left, top);
            case 8:
                return Average(topLeft, top);
            case 9:
                return Average(top, topRight);
            case 10:
                return Average(Average(left, topLeft), Average(top, topRight));
            case 11:
                var (toLeft, toTop) = (0, 0);
                for (var channel = 0; channel < 4; channel++)
                {
                    toLeft += Math.Abs(Channel(top, channel) - Channel(topLeft, channel));
                    toTop += Math.Abs(Channel(left, channel) - Channel(topLeft, channel));
                }

                return toLeft < toTop ? left : top;
            case 12:
                var sums = Enumerable.Range(0, 4).Select(channel => Channel(left, channel) + Channel(top, channel) - Channel(topLeft, channel));
                return sums.Select((sum, channel) => (uint)Math.Clamp(sum, 0, 255) << (8 * channel)).Aggregate((a, b) => a | b);
            default:
                return Each((average, corner) => Math.Clamp(average + ((average - corner) / 2), 0, 255), Average(left, top), topLeft);
        }
    }

    private static Picture Blocks(Picture picture, int bits, Func<int, int, long> value)
    {
        var (across, down) = (Up(picture.Width, bits), Up(picture.Height, bits));
        return new Picture(across, [.. Enumerable.Range(0, across * down).Select(i => (uint)value(i % across, i / across))]);
    }

    private static void PutHeader(TestBitWriter writer, uint kind, int bits) =>
        writer.Put(1, 1).Put(kind, 2).Put((uint)bits - 2, 3);

    private TestVp8lWriter Add(Func<TestBitWriter, Picture, Picture> transform)
    {
        _transforms.Add(transform);
        return this;
    }

    // An entropy-coded image. Only the main one has groups of codes and copies.
    private void PutImage(TestBitWriter writer, Picture picture, bool main)
    {
        _ = _cacheBits > 0 ? writer.Put(1, 1).Put((uint)_cacheBits, 4) : writer.Put(0, 1);
        Picture? groups = null;
        if (main)
        {
            writer.Put(_group is null ? 0u : 1, 1);
            if (_group is not null)
            {
                groups = Blocks(picture, _groupBits, (x, y) => _group(x, y));
                writer.Put((uint)_groupBits - 2, 3);
                PutImage(writer, groups with { Pixels = [.. groups.Pixels.Select(value => Opaque | (value << 8))] }, false);
            }
        }

        // What is written, as symbols of the five codes of its group and extra bits; and which symbols each code needs.
        int[] alphabets = [256 + LengthCodes + (_cacheBits > 0 ? 1 << _cacheBits : 0), 256, 256, 256, DistanceCodes];
        var used = Enumerable.Range(0, 1 + (int)(groups?.Pixels.Max() ?? 0)).Select(_ => alphabets.Select(_ => new SortedSet<int>()).ToArray()).ToArray();
        var items = new List<(int Group, int Code, int Symbol, uint Extra, int Count)>();
        var cache = new uint[1 << _cacheBits];
        for (var i = 0; i < picture.Pixels.Length;)
        {
            var pixel = picture.Pixels[i];
            var group = (int)(groups?[i % picture.Width >> _groupBits, i / picture.Width >> _groupBits] ?? 0);
            void Symbol(int code, int symbol, uint extra = 0, int count = 0)
            {
                used[group][code].Add(symbol);
                items.Add((group, code, symbol, extra, count));
            }

            var taken = 1;
            if (main && _copies?.Invoke(i) is var (length, distanceCode))
            {
                CheckCopy(picture, i, length, Distance(distanceCode, picture.Width));
                var (prefix, extra, count) = Prefixed(length);
                Symbol(0, 256 + prefix, extra, count);
                (prefix, extra, count) = Prefixed(distanceCode);
                Symbol(4, prefix, extra, count);
                taken = length;
            }
            else if (_cacheBits > 0 && i % 3 != 0 && cache[CacheIndex(pixel)] == pixel)
            {
                Symbol(0, 256 + LengthCodes + CacheIndex(pixel));
            }
            else
            {
                Symbol(0, Channel(pixel, 1));
                Symbol(1, Channel(pixel, 2));
                Symbol(2, Channel(pixel, 0));
                Symbol(3, Channel(pixel, 3));
            }

            for (var end = i + taken; i < end; i++)
            {
                if (_cacheBits > 0)
                {
                    cache[CacheIndex(picture.Pixels[i])] = picture.Pixels[i];
                }
            }
        }

        var codes = used.Select(group => group.Select((symbols, code) =>
        {
            int[] list = symbols.Count == 0 ? [0] : [.. symbols];
            var lengths = _skewed ? TestBitWriter.Skewed(list, alphabets[code]) : TestBitWriter.Flat(list, alphabets[code]);
            _ = _normalOnly ? writer.PutNormalCode(lengths) : writer.PutCode(lengths);
            return TestBitWriter.Codes(lengths);
        }).ToArray()).ToArray();
        foreach (var (group, code, symbol, extra, count) in items)
        {
            writer.Put(codes[group][code][symbol]).Put(extra, count);
        }
    }

    private int CacheIndex(uint pixel) => (int)((0x1E35A7BDu * pixel) >> (32 - _cacheBits));

    private static void CheckCopy(Picture picture, int at, int length, int distance)
    {
        for (var i = at; i < at + length; i++)
        {
            if (picture.Pixels[i] != picture.Pixels[i - distance])
            {
                throw new InvalidOperationException($"Pixel {i} isn't the one {distance} before it.");
            }
        }
    }

    private sealed record Picture(int Width, uint[] Pixels)
    {
        public int Height => Pixels.Length / Width;

        public uint this[int x, int y] => Pixels[(y * Width) + x];

        public Picture Map(Func<int, int, uint, uint> of) =>
            this with { Pixels = [.. Pixels.Select((pixel, i) => of(i % Width, i / Width, pixel))] };
    }
}
