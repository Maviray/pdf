using System.Buffers.Binary;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Builds TIFF files from their pages' samples (P4.13 plan, Task 1), in either byte order: in strips or tiles, with the
/// channels together or in planes, and in each compression, the predictor among them. Any field can be replaced, added or left
/// out, and any strip's bytes changed, so a file can be damaged on purpose. A page's data comes before its directory, as many
/// programs write it, unless <see cref="DirectoriesFirst"/> is called.
/// </summary>
/// <param name="bigEndian">Whether the file starts with <c>MM</c>.</param>
internal sealed class TestTiffBuilder(bool bigEndian = false)
{
    /// <summary>What a tile holds where the page doesn't reach, so that a reader which copies it is found out.</summary>
    private const int Padding = 0x5A5A;

    private readonly List<TiffPageParts> _pages = [];
    private bool _directoriesFirst;
    private int? _next;

    private TiffPageParts Last => _pages[^1];

    /// <summary>Starts a page.</summary>
    /// <param name="width">Its width in pixels.</param>
    /// <param name="height">Its height in pixels.</param>
    /// <param name="bits">The bits of a sample: 1, 2, 4, 8 or 16.</param>
    /// <param name="photometric">Its <c>PhotometricInterpretation</c>.</param>
    /// <param name="samples">Its samples, pixel by pixel from the top, as the file is to hold them once they are decoded. The
    /// number of channels follows from theirs. Without any, the page has one channel, and the data of
    /// <see cref="Segments"/>.</param>
    public TestTiffBuilder Page(int width, int height, int bits, int photometric, params int[] samples)
    {
        _pages.Add(new TiffPageParts(width, height, bits, photometric, samples));
        return this;
    }

    /// <summary>The page's <c>ExtraSamples</c>.</summary>
    public TestTiffBuilder Extra(params int[] kinds)
    {
        Last.Extra = kinds;
        return this;
    }

    /// <summary>How the page's data is compressed: 1, 5, 8, 32773 or 32946, with the horizontal predictor or without.</summary>
    public TestTiffBuilder Compression(int compression, bool predictor = false)
    {
        (Last.Compression, Last.Predictor) = (compression, predictor);
        return this;
    }

    /// <summary>The page's data is fax data, with the fields that go with it.</summary>
    public TestTiffBuilder Fax(TestFax fax)
    {
        (Last.Compression, Last.Fax) = (fax.Compression, fax);
        if (fax.Turned)
        {
            Field(266, 3, 2);
        }

        return fax.Compression == 3 ? Field(292, 4, fax.Options) : this;
    }

    /// <summary>The page is in strips of <paramref name="rows"/> rows, and not in one strip.</summary>
    public TestTiffBuilder Strips(int rows)
    {
        Last.Segment = (Last.Width, rows);
        return this;
    }

    /// <summary>The page is in tiles, and not in strips.</summary>
    public TestTiffBuilder Tiles(int width, int height)
    {
        (Last.Segment, Last.Tiled) = ((width, height), true);
        return this;
    }

    /// <summary>The page's channels are in planes of their own.</summary>
    public TestTiffBuilder Planes()
    {
        Last.Planes = true;
        return this;
    }

    /// <summary>A field in place of the one that the builder writes, or beside them. A RATIONAL (5) takes two values each.</summary>
    public TestTiffBuilder Field(int tag, int type, params long[] values)
    {
        Last.Fields[tag] = (type, values);
        return this;
    }

    /// <summary>A field of bytes, of type 7 unless given.</summary>
    public TestTiffBuilder Bytes(int tag, byte[] bytes, int type = 7) => Field(tag, type, [.. bytes.Select(value => (long)value)]);

    /// <summary>A second field of the same tag, after all others.</summary>
    public TestTiffBuilder Repeat(int tag, int type, params long[] values)
    {
        Last.Repeated.Add((tag, type, values));
        return this;
    }

    /// <summary>The page lacks a field.</summary>
    public TestTiffBuilder Without(int tag)
    {
        Last.Missing.Add(tag);
        return this;
    }

    /// <summary>The bytes of the page's strips or tiles, for a page without samples.</summary>
    public TestTiffBuilder Segments(params byte[][] segments)
    {
        Last.Given = segments;
        return this;
    }

    /// <summary>Changes the bytes of each strip or tile, which is given with its number, from 0.</summary>
    public TestTiffBuilder Data(Func<int, byte[], byte[]> change)
    {
        Last.Change = change;
        return this;
    }

    /// <summary>The page's fields are written from the last to the first.</summary>
    public TestTiffBuilder Unsorted()
    {
        Last.Unsorted = true;
        return this;
    }

    /// <summary>Each page's directory comes before its data.</summary>
    public TestTiffBuilder DirectoriesFirst()
    {
        _directoriesFirst = true;
        return this;
    }

    /// <summary>The last directory gives the one of the page with this number, from 0, as its next.</summary>
    public TestTiffBuilder EndsAt(int page)
    {
        _next = page;
        return this;
    }

    public byte[] Build()
    {
        var file = new List<byte>(bigEndian ? "MM"u8.ToArray() : "II"u8.ToArray());
        file.AddRange(Number(42, 2));
        file.AddRange(new byte[4]);
        var (link, starts) = (4, new List<int>());
        foreach (var page in _pages)
        {
            var segments = page.Segments(this).ToList();
            var fields = page.AllFields(segments);
            var values = fields.Select(field => Values(field.Type, field.Values)).ToList();
            var directoryLength = 2 + (12 * fields.Count) + 4;
            var outside = values.Sum(value => value.Length > 4 ? Even(value.Length) : 0);
            var dataLength = segments.Sum(segment => Even(segment.Length));

            // Where each part is follows from their lengths, whichever comes first.
            var start = file.Count;
            var directory = _directoriesFirst ? start : start + dataLength + outside;
            var valueStart = _directoriesFirst ? directory + directoryLength : start + dataLength;
            var data = _directoriesFirst ? valueStart + outside : start;
            page.SetOffsets(fields, segments, data);
            values = [.. fields.Select(field => Values(field.Type, field.Values))];

            file.AddRange(new byte[directoryLength + outside + dataLength]);
            foreach (var segment in segments)
            {
                Put(data, segment);
                data += Even(segment.Length);
            }

            Put(directory, Number(fields.Count, 2));
            for (var i = 0; i < fields.Count; i++)
            {
                var entry = directory + 2 + (12 * i);
                Put(entry, Number(fields[i].Tag, 2));
                Put(entry + 2, Number(fields[i].Type, 2));
                Put(entry + 4, Number(fields[i].Values.Length / (fields[i].Type == 5 ? 2 : 1), 4));
                if (values[i].Length <= 4)
                {
                    Put(entry + 8, values[i]);
                    continue;
                }

                Put(entry + 8, Number(valueStart, 4));
                Put(valueStart, values[i]);
                valueStart += Even(values[i].Length);
            }

            Put(link, Number(directory, 4));
            starts.Add(directory);
            link = directory + directoryLength - 4;
        }

        if (_next is { } next)
        {
            Put(link, Number(starts[next], 4));
        }

        return [.. file];

        void Put(int at, byte[] bytes)
        {
            for (var i = 0; i < bytes.Length; i++)
            {
                file[at + i] = bytes[i];
            }
        }
    }

    private static int Even(int length) => length + (length % 2);

    private byte[] Number(long value, int length)
    {
        var bytes = new byte[8];
        if (bigEndian)
        {
            BinaryPrimitives.WriteInt64BigEndian(bytes, value);
            return bytes[^length..];
        }

        BinaryPrimitives.WriteInt64LittleEndian(bytes, value);
        return bytes[..length];
    }

    // A field's values, in the bytes of their type. A type that TIFF 6.0 doesn't know is written as bytes.
    private byte[] Values(int type, long[] values)
    {
        var length = type switch { 3 => 2, 4 or 5 or 13 => 4, _ => 1 };
        return [.. values.SelectMany(value => Number(value, length))];
    }

    /// <summary>A page's parts, as they are given.</summary>
    private sealed class TiffPageParts(int width, int height, int bits, int photometric, int[] samples)
    {
        private readonly int _channels = samples.Length == 0 ? 1 : samples.Length / (width * height);

        public int Width => width;

        public int[] Extra { get; set; } = [];

        public int Compression { get; set; } = 1;

        public bool Predictor { get; set; }

        public TestFax? Fax { get; set; }

        public (int Width, int Height) Segment { get; set; } = (width, height);

        public bool Tiled { get; set; }

        public bool Planes { get; set; }

        public bool Unsorted { get; set; }

        public byte[][] Given { get; set; } = [[]];

        public Dictionary<int, (int Type, long[] Values)> Fields { get; } = [];

        public List<(int Tag, int Type, long[] Values)> Repeated { get; } = [];

        public HashSet<int> Missing { get; } = [];

        public Func<int, byte[], byte[]> Change { get; set; } = (_, bytes) => bytes;

        // The fields that a page has, then those that were given. The offsets are 0 until the data has a place.
        public List<(int Tag, int Type, long[] Values)> AllFields(List<byte[]> segments)
        {
            var fields = new Dictionary<int, (int Type, long[] Values)>
            {
                [256] = (4, [width]),
                [257] = (4, [height]),
                [258] = (3, [.. Enumerable.Repeat((long)bits, _channels)]),
                [259] = (3, [Compression]),
                [262] = (3, [photometric]),
                [277] = (3, [_channels]),
                [Tiled ? 324 : 273] = (4, new long[segments.Count]),
                [Tiled ? 325 : 279] = (4, [.. segments.Select(segment => (long)segment.Length)]),
            };
            if (Tiled)
            {
                (fields[322], fields[323]) = ((3, [Segment.Width]), (3, [Segment.Height]));
            }
            else
            {
                fields[278] = (4, [Segment.Height]);
            }

            if (Planes)
            {
                fields[284] = (3, [2]);
            }

            if (Predictor)
            {
                fields[317] = (3, [2]);
            }

            if (Extra.Length > 0)
            {
                fields[338] = (3, [.. Extra.Select(kind => (long)kind)]);
            }

            foreach (var (tag, field) in Fields)
            {
                fields[tag] = field;
            }

            var all = fields.Where(field => !Missing.Contains(field.Key)).OrderBy(field => Unsorted ? -field.Key : field.Key)
                .Select(field => (field.Key, field.Value.Type, field.Value.Values)).ToList();
            all.AddRange(Repeated);
            return all;
        }

        public void SetOffsets(List<(int Tag, int Type, long[] Values)> fields, List<byte[]> segments, int start)
        {
            var tag = Tiled ? 324 : 273;
            if (Fields.ContainsKey(tag) || fields.FindIndex(field => field.Tag == tag) is not (>= 0 and var index))
            {
                return;
            }

            for (var i = 0; i < segments.Count; i++)
            {
                fields[index].Values[i] = start;
                start += Even(segments[i].Length);
            }
        }

        // The page's strips or tiles, plane by plane, compressed.
        public IEnumerable<byte[]> Segments(TestTiffBuilder file)
        {
            var number = 0;
            foreach (var given in samples.Length == 0 ? Given : [])
            {
                yield return Change(number++, given);
            }

            if (samples.Length == 0)
            {
                yield break;
            }

            for (var plane = 0; plane < (Planes ? _channels : 1); plane++)
            {
                for (var y = 0; y < height; y += Segment.Height)
                {
                    for (var x = 0; x < width; x += Segment.Width)
                    {
                        yield return Change(number++, Fax is { } fax
                            ? TestFaxEncoder.Encode([.. Enumerable.Range(y, Rows(y)).Select(row => Row(plane, x, row))], fax)
                            : Compress(Pack(file, plane, x, y), Rows(y)));
                    }
                }
            }
        }

        // A tile has all its rows, and the last strip those of the page.
        private int Rows(int top) => Tiled ? Segment.Height : Math.Min(Segment.Height, height - top);

        // The rows of a strip or tile, each padded to a byte.
        private byte[] Pack(TestTiffBuilder file, int plane, int left, int top)
        {
            var bytes = new List<byte>();
            var channels = Planes ? 1 : _channels;
            for (var y = top; y < top + Rows(top); y++)
            {
                var row = Row(plane, left, y);
                for (var i = Predictor ? row.Length - 1 : 0; i >= channels; i--)
                {
                    row[i] = (row[i] - row[i - channels]) & ((1 << bits) - 1);
                }

                if (bits == 16)
                {
                    bytes.AddRange(row.SelectMany(sample => file.Number(sample, 2)));
                    continue;
                }

                var writer = new TestTiffBitWriter();
                foreach (var sample in row)
                {
                    writer.Put(sample, bits);
                }

                bytes.AddRange(writer.ToArray());
            }

            return [.. bytes];
        }

        // A row's samples in a strip or tile, which may reach past the page.
        private int[] Row(int plane, int left, int y)
        {
            var channels = Planes ? 1 : _channels;
            var row = new int[Segment.Width * channels];
            for (var i = 0; i < row.Length; i++)
            {
                var x = left + (i / channels);
                row[i] = x < width && y < height
                    ? samples[(((y * width) + x) * _channels) + (Planes ? plane : i % channels)]
                    : Padding & ((1 << bits) - 1);
            }

            return row;
        }

        private byte[] Compress(byte[] bytes, int rows)
        {
            switch (Compression)
            {
                case 5:
                    return TestTiffCodes.Lzw(bytes);
                case 8 or 32946:
                    return TestTiffCodes.Deflate(bytes);
                case 32773:
                    return TestTiffCodes.PackBits(bytes, bytes.Length / rows);
                default:
                    return bytes;
            }
        }
    }
}
