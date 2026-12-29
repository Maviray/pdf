namespace Maviray.Pdf.Imaging;

/// <summary>
/// What a TIFF page's directory says of its picture (specs TF-01 to TF-05): its size, its channels, how its data is compressed
/// and where it is, checked against the file. The data itself isn't looked at.
/// </summary>
internal sealed class TiffPage
{
    /// <summary>The compressions that are read, by the numbers that their field has.</summary>
    public const int Uncompressed = 1;
    public const int Huffman = 2;
    public const int Group3 = 3;
    public const int Group4 = 4;
    public const int Lzw = 5;
    public const int Jpeg = 7;
    public const int Deflate = 8;
    public const int OldDeflate = 32_946;
    public const int PackBits = 32_773;

    private const int OldJpeg = 6;
    private const int Lab = 8;
    private const int HorizontalPredictor = 2;

    // What ExtraSamples says of a channel: an alpha that is multiplied into the colours, and one that isn't.
    private const int Associated = 1;
    private const int Unassociated = 2;

    // What SampleFormat says of samples: that they are unsigned integers, or that the writer doesn't know. TIFF 6.0, section 19,
    // has a reader take the second for the first.
    private const int Unsigned = 1;
    private const int Undefined = 4;

    // The most strips or tiles, whose tables, of 8 bytes each here and 16 in TiffImage, take as much as a decoded image may.
    private const long MostSegments = DecodedImage.DecodedLimit / 24;

    private const int Centimetre = 3;
    private const double DefaultResolution = 96;

    private TiffPage()
    {
    }

    public required int Width { get; init; }

    public required int Height { get; init; }

    /// <summary>The bits of a sample: 1, 2, 4, 8 or 16.</summary>
    public required int Bits { get; init; }

    /// <summary>The samples of a pixel, as they are stored: its colour's, and the others after them.</summary>
    public required int Channels { get; init; }

    public required TiffColours Colours { get; init; }

    /// <summary>The samples of a pixel's colour: 1, 3 or 4.</summary>
    public required int ColourChannels { get; init; }

    /// <summary>The channel that is the page's alpha, or -1.</summary>
    public required int AlphaChannel { get; init; }

    /// <summary>Whether the alpha is multiplied into the colours.</summary>
    public required bool IsAssociated { get; init; }

    public required int Compression { get; init; }

    /// <summary>Whether the data is fax data, of 1 bit a pixel.</summary>
    public bool IsFax => IsFaxData(Compression);

    /// <summary>Whether the first bit of fax data is the lowest of its byte, and not the highest.</summary>
    public required bool HasTurnedBits { get; init; }

    /// <summary>Whether each row of <see cref="Group3"/> data says if it is coded by the one above it.</summary>
    public required bool IsTwoDimensional { get; init; }

    /// <summary>The tables that the strips or tiles of a JPEG page share, as the segments of one, or empty.</summary>
    public required ReadOnlyMemory<byte> JpegTables { get; init; }

    /// <summary>Whether its fields allow that all of its data becomes one JPEG without being decoded (spec TF-05).</summary>
    public required bool MayBeOneJpeg { get; init; }

    /// <summary>The bytes that the page takes decoded: as it is written, or as it is stored where that is more.</summary>
    public required UInt128 DecodedBytes { get; init; }

    /// <summary>Whether each sample is stored as the difference to the one before it in its row.</summary>
    public required bool HasPredictor { get; init; }

    /// <summary>Whether each channel has strips or tiles of its own.</summary>
    public required bool InPlanes { get; init; }

    /// <summary>Whether the data is in tiles, and not in strips.</summary>
    public required bool IsTiled { get; init; }

    /// <summary>The width of a strip, which is the page's, or of a tile, which may reach past it.</summary>
    public required int SegmentWidth { get; init; }

    /// <summary>The rows of a strip or a tile. The last may have fewer that are part of the page.</summary>
    public required int SegmentHeight { get; init; }

    /// <summary>The rows of a strip or a tile as their field gives them, which can be more than the page has.</summary>
    public required long StoredRows { get; init; }

    /// <summary>Where each strip or tile is in the file: row by row, and plane by plane.</summary>
    public required IReadOnlyList<(int Start, int Length)> Segments { get; init; }

    /// <summary>Whether a sample of 16 bits has its high byte first.</summary>
    public required bool BigEndian { get; init; }

    /// <summary>The Exif orientation, from 1 to 8.</summary>
    public required int Orientation { get; init; }

    public required double HorizontalResolution { get; init; }

    public required double VerticalResolution { get; init; }

    public required IccProfile? Profile { get; init; }

    public required string? IgnoredProfileReason { get; init; }

    /// <summary>How the page is written, with a mask wherever it has an alpha.</summary>
    public required SampleLayout Layout { get; init; }

    /// <summary>The bytes of a row of a strip or a tile.</summary>
    public int SegmentRowBytes => (int)RowBytes(SegmentWidth, InPlanes ? 1 : Channels, Bits);

    /// <summary>The number of strips or tiles beside one another.</summary>
    public int SegmentsAcross => (int)Parts(Width, SegmentWidth);

    /// <summary>The number of strips or tiles below one another.</summary>
    public int SegmentsDown => (int)Parts(Height, SegmentHeight);

    /// <summary>The name of a strip or tile in messages.</summary>
    public string SegmentName => NameOf(IsTiled);

    /// <summary>The rows of a strip or tile, by its number from 0, that are part of the page.</summary>
    public int RowsOf(int segment) => (int)RowsIn(segment, SegmentsAcross, SegmentsDown, SegmentHeight, Height);

    /// <summary>Reads what <paramref name="directory"/> says.</summary>
    /// <param name="file">The file.</param>
    /// <param name="directory">The page's directory in it.</param>
    /// <exception cref="NotSupportedException">The page is of a kind the library doesn't read, or takes more than 256 MiB
    /// decoded.</exception>
    /// <exception cref="InvalidDataException">A field is damaged, or the page's data isn't all in the file.</exception>
    public static TiffPage Read(byte[] file, TiffDirectory directory)
    {
        ArgumentNullException.ThrowIfNull(file);
        var (width, height) = ReadSize(directory);
        var compression = ReadCompression(directory);
        var colours = ReadColours(directory, compression);
        var colourChannels = colours switch { TiffColours.Rgb or TiffColours.YCbCr => 3, TiffColours.Cmyk => 4, _ => 1 };
        var channels = directory.Number(TiffTag.SamplesPerPixel, 1);
        if (channels < colourChannels)
        {
            throw TiffPages.Damaged($"it has {Count(channels, "channel")}, and its colours need {colourChannels}");
        }

        if (channels > int.MaxValue)
        {
            throw new NotSupportedException($"The TIFF has {channels} channels, more than the library reads.");
        }

        var bits = ReadBits(directory, colours, channels, compression);
        var predictor = ReadPredictor(directory, compression, bits);
        var (alpha, associated) = ReadAlpha(directory, colours, colourChannels, channels);
        var (tiled, segmentWidth, segmentHeight, storedRows) = ReadSegmentSize(directory, width, height);

        // What is written, and what is stored: a tile's padding and the channels that are dropped are decoded too, so they
        // count (P4.13 plan, ruling 7). Asked before anything is allocated, and of JPEG data that may stay as it is only once it
        // turns out that it can't (P4.14 plan, ruling 11).
        var maskBits = alpha < 0 ? 0 : Math.Max(8, bits);
        var layout = new SampleLayout(width, height, colourChannels, bits, maskBits, default);
        var inPlanes = channels > 1 && directory.Number(TiffTag.PlanarConfiguration, 1) == 2;
        if (colours == TiffColours.YCbCr && (inPlanes || channels != 3))
        {
            throw Refused("YCbCr in planes or with other channels");
        }

        // As many as a JPEG file may have (IM-02). In planes, each channel is a JPEG of its own.
        if (compression == Jpeg && !inPlanes && channels is not (1 or 3 or 4))
        {
            throw Refused($"{channels} channels in one JPEG");
        }

        var across = Parts(width, segmentWidth);
        var rowBytes = RowBytes(segmentWidth, inPlanes ? 1 : channels, bits);
        var stored = (UInt128)rowBytes * (ulong)across * (ulong)(inPlanes ? channels : 1) * (uint)height;
        var decoded = UInt128.Max(layout.Size, stored);
        var isOnePart = segmentWidth == width && segmentHeight == height;
        var mayBeOneJpeg = compression == Jpeg && !inPlanes && channels == colourChannels && LossyStreams.Fits(width, height)
            && (isOnePart || !tiled);
        if (!mayBeOneJpeg)
        {
            DecodedImage.CheckSize("TIFF", decoded);
        }

        // Each takes a byte or more of what is stored, so the number is one that a long holds.
        var down = Parts(height, segmentHeight);
        var count = across * down * (inPlanes ? channels : 1);
        if (count > MostSegments)
        {
            throw new NotSupportedException($"The TIFF has {count} {NameOf(tiled)}s, more than the library reads.");
        }

        if (colours == TiffColours.Palette)
        {
            layout = layout with { Palette = ReadPalette(directory, bits) };
        }

        var segments = ReadSegments(
            directory, tiled, compression, (int)count, file.Length,
            index => rowBytes * RowsIn(index, across, down, segmentHeight, height));

        var (horizontal, vertical) = ReadResolution(directory);
        var (profile, reason) = ReadProfile(file, directory, colours == TiffColours.Palette ? 3 : colourChannels);
        return new TiffPage
        {
            Width = width,
            Height = height,
            Bits = bits,
            Channels = (int)channels,
            Colours = colours,
            ColourChannels = colourChannels,
            AlphaChannel = alpha,
            IsAssociated = associated,
            Compression = compression,
            HasTurnedBits = IsFaxData(compression) && directory.Number(TiffTag.FillOrder, 1) == 2,
            IsTwoDimensional = compression == Group3 && (directory.Number(TiffTag.T4Options, 0) & 1) != 0,
            JpegTables = compression == Jpeg ? TiffJpegTables.Read(file, directory) : default,
            MayBeOneJpeg = mayBeOneJpeg,
            DecodedBytes = decoded,
            HasPredictor = predictor,
            InPlanes = inPlanes,
            IsTiled = tiled,
            SegmentWidth = segmentWidth,
            SegmentHeight = segmentHeight,
            StoredRows = storedRows,
            Segments = segments,
            BigEndian = new TiffBytes(file).BigEndian,
            Orientation = directory.Hint(TiffTag.Orientation, 1) is >= 1 and <= 8 and var orientation ? (int)orientation : 1,
            HorizontalResolution = horizontal,
            VerticalResolution = vertical,
            Profile = profile,
            IgnoredProfileReason = reason,
            Layout = layout,
        };
    }

    // The error for a page of a kind that isn't read, with what it has.
    private static NotSupportedException Refused(string has) => new($"The TIFF has {has}, which the library doesn't read.");

    private static bool IsFaxData(int compression) => compression is Huffman or Group3 or Group4;

    private static string NameOf(bool tiled) => tiled ? "tile" : "strip";

    private static string Count(long number, string of) => number == 1 ? $"1 {of}" : $"{number} {of}s";

    // The parts of a size that it takes to cover a length.
    private static long Parts(long length, long size) => (length + size - 1) / size;

    // The rows of a strip or tile that are part of the page.
    private static long RowsIn(int segment, long across, long down, long segmentHeight, long height) =>
        Math.Min(segmentHeight, height - (segment / across % down * segmentHeight));

    private static long RowBytes(long width, long channels, int bits) => (long)((((UInt128)(ulong)width * (ulong)channels * (uint)bits) + 7) / 8);

    private static (int Width, int Height) ReadSize(TiffDirectory directory)
    {
        var (width, height) = (directory.Required(TiffTag.ImageWidth), directory.Required(TiffTag.ImageLength));
        if (width == 0 || height == 0)
        {
            throw TiffPages.Damaged($"its image is {width} by {height} pixels");
        }

        return width <= int.MaxValue && height <= int.MaxValue
            ? ((int)width, (int)height)
            : throw new NotSupportedException($"The TIFF is {width} by {height} pixels, more than the library reads.");
    }

    private static int ReadCompression(TiffDirectory directory) => directory.Number(TiffTag.Compression, Uncompressed) switch
    {
        Uncompressed => Uncompressed,
        Huffman => Huffman,
        Group3 => Group3,
        Group4 => Group4,
        Lzw => Lzw,
        Jpeg => Jpeg,
        Deflate => Deflate,
        OldDeflate => OldDeflate,
        PackBits => PackBits,
        OldJpeg => throw new NotSupportedException(
            "The TIFF is compressed as an old-style JPEG (compression 6), which the library doesn't read."),
        var other => throw Refused($"compression {other}"),
    };

    private static TiffColours ReadColours(TiffDirectory directory, int compression)
    {
        var photometric = directory.Required(TiffTag.PhotometricInterpretation);
        return photometric switch
        {
            0 or 1 or 2 or 3 => (TiffColours)photometric,
            5 when directory.Number(TiffTag.InkSet, 1) == 1 => TiffColours.Cmyk,
            5 => throw Refused("inks other than CMYK"),
            (int)TiffColours.YCbCr when compression == Jpeg => TiffColours.YCbCr,
            (int)TiffColours.YCbCr => throw new NotSupportedException(
                "The TIFF has photometric interpretation 6 (YCbCr), which the library reads only as a JPEG."),
            Lab => throw Refused("photometric interpretation 8 (Lab)"),
            _ => throw Refused($"photometric interpretation {photometric}"),
        };
    }

    // The bits that every channel has. One value stands for all channels.
    private static int ReadBits(TiffDirectory directory, TiffColours colours, long channels, int compression)
    {
        var bits = directory.Number(TiffTag.BitsPerSample, 1);
        if (directory.Numbers(TiffTag.BitsPerSample) is { Count: > 1 } depths)
        {
            if (depths.Count < channels)
            {
                throw TiffPages.Damaged($"it has {depths.Count} depths for {channels} channels");
            }

            for (var channel = 1; channel < channels; channel++)
            {
                if (depths[channel] != bits)
                {
                    throw Refused("channels of different depths");
                }
            }
        }

        if (directory.Numbers(TiffTag.SampleFormat) is { } formats)
        {
            for (var channel = 0; channel < Math.Min(channels, formats.Count); channel++)
            {
                if (formats[channel] is not (Unsigned or Undefined))
                {
                    throw Refused($"samples of format {formats[channel]}, not unsigned integers");
                }
            }
        }

        if (IsFaxData(compression))
        {
            return channels == 1 && bits == 1
                ? 1
                : throw Refused($"fax data with {Count(channels, "channel")} of {Count(bits, "bit")}");
        }

        if (compression == Jpeg && (colours == TiffColours.Palette || bits != 8))
        {
            throw Refused(colours == TiffColours.Palette ? "a palette in a JPEG" : $"{Count(bits, "bit")} a channel in a JPEG");
        }

        var listed = colours switch
        {
            TiffColours.Rgb or TiffColours.Cmyk or TiffColours.YCbCr => bits is 8 or 16,
            TiffColours.Palette => bits is 1 or 2 or 4 or 8,
            _ => bits is 1 or 2 or 4 or 8 or 16,
        };
        if (!listed)
        {
            throw Refused($"{Count(bits, "bit")} a channel with photometric interpretation {(int)colours}");
        }

        return directory.Number(TiffTag.FillOrder, 1) == 1
            ? (int)bits
            : throw new NotSupportedException("The TIFF has its bits in the order of fax (FillOrder 2), which the library doesn't read here.");
    }

    // A predictor goes with LZW and Deflate alone. Some programs write the field with other compressions, where it means nothing.
    private static bool ReadPredictor(TiffDirectory directory, int compression, int bits)
    {
        if (compression is Uncompressed or PackBits or Jpeg || IsFaxData(compression))
        {
            return false;
        }

        return directory.Number(TiffTag.Predictor, 1) switch
        {
            1 => false,
            HorizontalPredictor when bits >= 8 => true,
            var other => throw Refused($"predictor {other} at {Count(bits, "bit")}"),
        };
    }

    // The first channel after the colours' that is an alpha, and whether it is multiplied into them.
    private static (int Channel, bool IsAssociated) ReadAlpha(TiffDirectory directory, TiffColours colours, int colourChannels, long channels)
    {
        if (channels > colourChannels && directory.Numbers(TiffTag.ExtraSamples) is { } kinds)
        {
            for (var extra = 0; extra < Math.Min(kinds.Count, channels - colourChannels); extra++)
            {
                if (kinds[extra] is (Associated or Unassociated) and var kind)
                {
                    return kind == Associated && colours == TiffColours.Palette
                        ? throw Refused("a palette whose colours are multiplied by an alpha")
                        : (colourChannels + extra, kind == Associated);
                }
            }
        }

        return (-1, false);
    }

    private static (bool IsTiled, int Width, int Height, long StoredRows) ReadSegmentSize(TiffDirectory directory, int width, int height)
    {
        if (directory.Numbers(TiffTag.TileWidth) is { } widths)
        {
            var (tileWidth, tileHeight) = (widths[0], directory.Required(TiffTag.TileLength));
            if (tileWidth == 0 || tileHeight == 0)
            {
                throw TiffPages.Damaged($"its tiles are {tileWidth} by {tileHeight} pixels");
            }

            // A larger one is refused by the limit, or its rows below the page aren't read.
            return (true, (int)Math.Min(tileWidth, int.MaxValue), (int)Math.Min(tileHeight, height), tileHeight);
        }

        var rows = directory.Number(TiffTag.RowsPerStrip, height);
        return rows == 0 ? throw TiffPages.Damaged("its strips have no rows") : (false, width, (int)Math.Min(rows, height), rows);
    }

    // Each index's red, green and blue: from three equal parts of the map, of which a longer one's ends aren't used. A map
    // whose values are all under 256 is of 8-bit ones already.
    private static byte[] ReadPalette(TiffDirectory directory, int bits)
    {
        var map = directory.Numbers(TiffTag.ColorMap) ?? throw TiffPages.Damaged($"it has no {TiffTag.ColorMap}");
        var (colours, part) = (1 << bits, map.Count / 3);
        if (part < colours)
        {
            throw TiffPages.Damaged($"its palette has {Count(map.Count, "value")}, not {3 * colours}");
        }

        var highest = 0L;
        for (var i = 0; i < 3 * colours; i++)
        {
            highest = Math.Max(highest, map[(i / colours * part) + (i % colours)]);
        }

        var palette = new byte[3 * colours];
        for (var i = 0; i < 3 * colours; i++)
        {
            var value = map[(i / colours * part) + (i % colours)];
            palette[(3 * (i % colours)) + (i / colours)] = (byte)(highest > byte.MaxValue ? value >> 8 : value);
        }

        return palette;
    }

    // Where the strips or tiles are. Some programs keep a tiled page's places in the strips' fields.
    private static (int Start, int Length)[] ReadSegments(
        TiffDirectory directory, bool tiled, int compression, int count, int fileLength, Func<int, long> bytes)
    {
        var name = NameOf(tiled);
        var inTiles = tiled && directory.Numbers(TiffTag.TileOffsets) is not null;
        var starts = directory.Numbers(inTiles ? TiffTag.TileOffsets : TiffTag.StripOffsets)
            ?? throw TiffPages.Damaged($"it has no {(tiled ? TiffTag.TileOffsets : TiffTag.StripOffsets)}");
        var lengths = directory.Numbers(inTiles ? TiffTag.TileByteCounts : TiffTag.StripByteCounts);

        // Fax data in one strip says itself where it ends, and one real file doesn't say it elsewhere.
        var isWholeFax = IsFaxData(compression) && count == 1;
        if (lengths is null && compression != Uncompressed && !isWholeFax)
        {
            throw TiffPages.Damaged($"it has no {(tiled ? TiffTag.TileByteCounts : TiffTag.StripByteCounts)}");
        }

        var given = Math.Min(starts.Count, lengths?.Count ?? int.MaxValue);
        if (given < count)
        {
            throw TiffPages.Damaged($"it has {given} of its {Count(count, name)}");
        }

        var segments = new (int, int)[count];
        var total = 0L;
        for (var i = 0; i < count; i++)
        {
            var (start, length) = (starts[i], lengths?[i] ?? 0);
            if (compression == Uncompressed)
            {
                // As long as its rows need: some files don't say, and more doesn't count.
                var needed = bytes(i);
                length = length == 0 || length >= needed ? needed : throw EndsEarly(name, i);
            }

            if (length == 0 && isWholeFax)
            {
                length = Math.Max(fileLength - start, 0);
            }

            if (start + length > fileLength)
            {
                throw TiffPages.Damaged($"its {name} {i + 1} runs past the end of the file");
            }

            // So that a small file can't ask for much work by naming the same bytes many times.
            total += length;
            if (total > fileLength)
            {
                throw TiffPages.Damaged($"its {name}s hold more bytes than the file");
            }

            segments[i] = ((int)start, (int)length);
        }

        return segments;
    }

    /// <summary>The error for a strip or tile whose data ends early.</summary>
    /// <param name="name">Its <see cref="SegmentName"/>.</param>
    /// <param name="index">Its number, from 0.</param>
    internal static InvalidDataException EndsEarly(string name, int index) =>
        TiffPages.Damaged($"its {name} {index + 1} ends before its last pixel");

    // Pixels per inch, or 96 where the page doesn't say. Without a unit, the values are only an aspect ratio.
    private static (double Horizontal, double Vertical) ReadResolution(TiffDirectory directory)
    {
        var unit = directory.Hint(TiffTag.ResolutionUnit, 2);
        return directory.Fraction(TiffTag.XResolution) is > 0 and var horizontal
            && directory.Fraction(TiffTag.YResolution) is > 0 and var vertical
            && unit is 2 or Centimetre
            ? (horizontal * (unit == Centimetre ? 2.54 : 1), vertical * (unit == Centimetre ? 2.54 : 1))
            : (DefaultResolution, DefaultResolution);
    }

    // A profile is never the reason an image is refused (IC-05). One that can't be used gives the reason, and the page is drawn
    // without it.
    private static (IccProfile? Profile, string? Reason) ReadProfile(byte[] file, TiffDirectory directory, int components)
    {
        if (directory.Bytes(TiffTag.IccProfile) is not { } place)
        {
            return (null, null);
        }

        if (place.Start + place.Length > file.Length)
        {
            return (null, "the profile is damaged: it runs past the end of the file");
        }

        var profile = IccProfile.Check(file.AsSpan((int)place.Start, (int)place.Length).ToArray(), components, out var problem);
        return (profile, problem);
    }
}
