using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A PNG file, read at the call (spec IM-02): its chunks are walked and their CRCs checked, and its image data is
/// inflated and checked row by row, without being kept. What the PDF needs is kept: the header, the palette, the
/// transparency and the joined image data. Its colour profile, in the first <c>iCCP</c> chunk, is inflated and checked
/// (IC-01).
/// </summary>
internal sealed class PngImage : RasterImage
{
    /// <summary>The most bytes a PNG's samples and soft mask may take decoded (IM-02).</summary>
    internal const long DecodedLimit = 268_435_456;

    private const string DamagedProfileChunk = "its iCCP chunk is damaged";

    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private PngImage(
        string digest,
        PngHeader header,
        double horizontal,
        double vertical,
        byte[] palette,
        byte[] transparency,
        byte[] imageData,
        (IccProfile? Profile, string? Reason) profile)
        : base(digest, header.Width, header.Height, 1, horizontal, vertical, profile.Profile, profile.Reason)
    {
        Header = header;
        Palette = palette;
        Transparency = transparency;
        ImageData = imageData;
    }

    public PngHeader Header { get; }

    /// <summary><c>PLTE</c>'s bytes for a palette image, or empty.</summary>
    public ReadOnlyMemory<byte> Palette { get; }

    /// <summary><c>tRNS</c>'s bytes when they were read (P2.12 plan, ruling 2), or empty.</summary>
    public ReadOnlyMemory<byte> Transparency { get; }

    /// <summary>The <c>IDAT</c> chunks' data, joined: one zlib stream.</summary>
    public ReadOnlyMemory<byte> ImageData { get; }

    /// <summary>Whether PDF reads the image data as it is: grey, RGB or palette, not interlaced, without <c>tRNS</c> (IM-06).</summary>
    public bool PassesThrough => Header.ColourType is 0 or 2 or 3 && !Header.Interlaced && Transparency.IsEmpty;

    public override string Format => "PNG";

    public override bool HasSoftMask => Header.HasAlpha || !Transparency.IsEmpty;

    /// <summary>Reads <paramref name="file"/>, which must start with PNG's signature.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file isn't a PNG, has a critical chunk the library doesn't know, or
    /// takes more than 256 MiB decoded.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static new PngImage Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (!file.AsSpan().StartsWith(Signature))
        {
            throw new NotSupportedException(NeitherJpegNorPng);
        }

        PngHeader? header = null;
        byte[]? palette = null;
        byte[]? transparency = null;
        (double X, double Y)? resolution = null;
        var physicalRead = false;
        var profileSeen = false;
        (IccProfile? Profile, string? Reason) profile = (null, null);
        using var imageData = new MemoryStream();
        var seenImageData = false;
        var imageDataEnded = false;
        var position = Signature.Length;
        while (true)
        {
            if (position == file.Length)
            {
                throw Damaged("it ends before its IEND");
            }

            if (file.Length - position < 12)
            {
                throw Damaged($"its chunk at byte {position} runs past the end of the file");
            }

            var length = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(position));
            if (length > file.Length - position - 12)
            {
                throw Damaged($"its chunk at byte {position} runs past the end of the file");
            }

            var type = file.AsSpan(position + 4, 4);
            foreach (var letter in type)
            {
                if (letter is not ((>= (byte)'A' and <= (byte)'Z') or (>= (byte)'a' and <= (byte)'z')))
                {
                    throw Damaged($"its chunk at byte {position} has a type that isn't four letters");
                }
            }

            var name = System.Text.Encoding.ASCII.GetString(type);
            var data = file.AsSpan(position + 8, (int)length);
            if (header is null && name != "IHDR")
            {
                throw Damaged("it doesn't start with IHDR");
            }

            var at = position;
            bool CrcIsRight() =>
                Crc32.Compute(file.AsSpan(at + 4, 4 + (int)length)) == BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(at + 8 + (int)length));

            void CheckCrc()
            {
                if (!CrcIsRight())
                {
                    throw Damaged($"its '{name}' chunk at byte {at} has a wrong CRC");
                }
            }

            if (seenImageData && name != "IDAT")
            {
                imageDataEnded = true;
            }

            switch (name)
            {
                case "IHDR":
                    if (header is not null)
                    {
                        throw OutOfPlace(name, position);
                    }

                    CheckCrc();
                    header = ReadHeader(data);
                    break;
                case "PLTE":
                    if (palette is not null || seenImageData)
                    {
                        throw OutOfPlace(name, position);
                    }

                    CheckCrc();
                    palette = data.ToArray();
                    break;
                case "IDAT":
                    if (imageDataEnded)
                    {
                        throw Damaged("its IDAT chunks don't follow one another");
                    }

                    CheckCrc();
                    imageData.Write(data);
                    seenImageData = true;
                    break;
                case "IEND":
                    CheckCrc();
                    return Finish(file, header!.Value, palette, transparency, resolution, imageData.ToArray(), seenImageData, profile);
                case "tRNS":
                    // Read once, before the image data, and after a palette's PLTE; elsewhere skipped (ruling 2).
                    if (transparency is null && !seenImageData && (header!.Value.ColourType != 3 || palette is not null))
                    {
                        CheckCrc();
                        transparency = FitsColourType(header.Value, data, palette) ? data.ToArray() : [];
                    }

                    break;
                case "pHYs":
                    if (!physicalRead && !seenImageData)
                    {
                        CheckCrc();
                        physicalRead = true;
                        resolution = Physical(data);
                    }

                    break;
                case "iCCP":
                    // Only the first can give the profile, before PLTE and the image data, and the first reason found
                    // stays (P4.2 plan, ruling 5). It is checked here, where the header is known.
                    if (profileSeen)
                    {
                        profile.Reason ??= "it has a second iCCP chunk";
                    }
                    else
                    {
                        profileSeen = true;
                        profile = palette is not null || seenImageData ? (null, "its iCCP chunk comes after PLTE or IDAT")
                            : !CrcIsRight() ? (null, "its iCCP chunk has a wrong CRC")
                            : ReadProfile(file, position + 8, (int)length, header!.Value);
                    }

                    break;
                default:
                    if (type[0] is >= (byte)'A' and <= (byte)'Z')
                    {
                        throw new NotSupportedException($"The PNG has a critical chunk '{name}' that the library doesn't know.");
                    }

                    break;
            }

            position += 12 + (int)length;
        }
    }

    /// <summary>
    /// The image as its file gives it (IM-06): the image data as it is, with the PNG predictor, where PDF reads it, and
    /// otherwise the decoded colour samples, with a soft mask when the image has transparency. Its colours are in its
    /// profile's <c>ICCBased</c> space when it has one (IC-03); a soft mask's stay grey.
    /// </summary>
    public override ImageStreams AsItIs(PdfReference? profile)
    {
        var (size, colours) = ((Header.Width, Header.Height), ColourSpace(profile));
        if (!PassesThrough)
        {
            var (colour, mask, maskBits) = PngDecoder.Decode(this);
            return Streams(size, colours, Header.BitDepth, colour, mask, maskBits);
        }

        var dictionary = ImageStreams.Dictionary(Header.Width, Header.Height, colours, Header.BitDepth)
            .Set(new PdfName("DecodeParms"), new PdfDictionary()
                .Set(new PdfName("Predictor"), new PdfInteger(15))
                .Set(new PdfName("Colors"), new PdfInteger(Header.Channels))
                .Set(new PdfName("BitsPerComponent"), new PdfInteger(Header.BitDepth))
                .Set(new PdfName("Columns"), new PdfInteger(Header.Width)));
        return new ImageStreams(new PdfStream(dictionary, ImageData) { EncodedWith = PdfName.FlateDecode }, null);
    }

    /// <summary>
    /// The image scaled down (P4 image downsampling spec, DS-05): grey or RGB, which a palette image becomes, at 8 or 16
    /// bits, with a soft mask when the image has transparency.
    /// </summary>
    public override ImageStreams? Downsampled(int width, int height, int quality, PdfReference? profile, out string? problem)
    {
        // The stored samples as if all were expanded at once, the scaler's rows, and the new image and its compressed copy
        // (DS-06; P4.8 plan, ruling 6).
        var format = PngSamples.FormatOf(this);
        problem = OverTheLimit(format.Size(PixelWidth, PixelHeight) + AreaScaler.RowBytes(PixelWidth, width, format) + (2 * format.Size(width, height)));
        if (problem is not null)
        {
            return null;
        }

        var (colour, mask) = AreaScaler.Scale(PngSamples.Decode(this).CopyRow, (PixelWidth, PixelHeight), (width, height), format);
        return Streams((width, height), Colours(profile), 8 * format.ColourBytes, colour, mask, 8 * format.MaskBytes);
    }

    // The colours' image and, of the same size, its soft mask's.
    private static ImageStreams Streams(
        (int Width, int Height) size, PdfObject colourSpace, int bits, byte[] colour, byte[]? mask, int maskBits)
    {
        PdfStream Image(PdfObject space, int depth, byte[] samples) =>
            new(ImageStreams.Dictionary(size.Width, size.Height, space, depth), samples);

        return new ImageStreams(Image(colourSpace, bits, colour), mask is null ? null : Image(new PdfName("DeviceGray"), maskBits, mask));
    }

    // The colours of a pixel, grey or RGB, or the ICCBased space of a profile, in their place (IC-03).
    private PdfObject Colours(PdfReference? profile) => profile is not null
        ? new PdfArray(new PdfName("ICCBased"), profile)
        : new PdfName(Header.ColourType is 0 or 4 ? "DeviceGray" : "DeviceRGB");

    // Those colours, or for a palette image a palette on them, whose string holds PLTE's bytes (IM-06).
    private PdfObject ColourSpace(PdfReference? profile)
    {
        var colours = Colours(profile);
        return Header.ColourType == 3
            ? new PdfArray(new PdfName("Indexed"), colours, new PdfInteger((Palette.Length / 3) - 1), new PdfString(Palette, PdfStringForm.Hex))
            : colours;
    }

    private static PngImage Finish(
        byte[] file,
        PngHeader header,
        byte[]? palette,
        byte[]? transparency,
        (double X, double Y)? resolution,
        byte[] imageData,
        bool seenImageData,
        (IccProfile? Profile, string? Reason) profile)
    {
        if (header.ColourType == 3)
        {
            if (palette is null)
            {
                throw Damaged("its palette image has no PLTE");
            }

            if (palette.Length is < 3 or > 768 || palette.Length % 3 != 0 || palette.Length / 3 > 1 << header.BitDepth)
            {
                throw Damaged($"its PLTE has {palette.Length} bytes, which isn't 3 to 768 in threes, or more entries than its bit depth indexes");
            }
        }
        else
        {
            // A PLTE is a suggestion for an RGB image, and has no place in a grey one: either way it is ignored.
            palette = null;
        }

        if (!seenImageData)
        {
            throw Damaged("it has no IDAT");
        }

        transparency = header.HasAlpha || transparency is null || transparency.Length == 0 ? [] : transparency;

        // Whole rows, and a tRNS mask of a byte per pixel, before anything is inflated (ruling 3).
        var decoded = ((UInt128)(uint)header.Height * (UInt128)(ulong)header.RowBytes(header.Width))
            + (transparency.Length > 0 ? (UInt128)(uint)header.Width * (uint)header.Height : 0);
        if (decoded > DecodedLimit)
        {
            throw new NotSupportedException(string.Create(
                CultureInfo.InvariantCulture,
                $"The PNG takes {decoded.ToString("N0", CultureInfo.InvariantCulture)} bytes decoded, more than the {DecodedLimit:N0} the library decodes."));
        }

        var entries = palette is null ? 0 : palette.Length / 3;
        // The data is checked as it inflates, and a palette's indices as its rows are unfiltered (ruling 5).
        PngRows.Read(header, imageData, null, entries);

        return new PngImage(
            Convert.ToHexStringLower(SHA256.HashData(file)),
            header,
            resolution?.X ?? 96,
            resolution?.Y ?? 96,
            palette ?? [],
            transparency,
            imageData,
            profile);
    }

    /// <summary>
    /// Reads an <c>iCCP</c> chunk's profile (PNG 11.3.2.4): a name of 1 to 79 bytes and a zero byte, compression method
    /// 0, and zlib data, which is inflated and checked (IC-02) for the image's grey or RGB colours.
    /// </summary>
    private static (IccProfile? Profile, string? Reason) ReadProfile(byte[] file, int start, int length, PngHeader header)
    {
        var data = file.AsSpan(start, length);
        var nameEnd = data.IndexOf((byte)0);
        if (nameEnd is < 1 or > 79 || data.Length < nameEnd + 2 || data[nameEnd + 1] != 0 || !PngRows.HasZlibHeader(data[(nameEnd + 2)..]))
        {
            return (null, DamagedProfileChunk);
        }

        byte[] bytes;
        try
        {
            bytes = InflateProfile(file, start + nameEnd + 2, length - nameEnd - 2);
        }
        catch (InvalidDataException)
        {
            return (null, DamagedProfileChunk);
        }

        var profile = IccProfile.Check(bytes, header.ColourType is 0 or 4 ? 1 : 3, out var problem);
        return (profile, problem);
    }

    // Inflates at most one byte past the profiles' limit, into a buffer that doubles from 64 KiB, so a profile past the
    // limit is found without inflating the rest of it.
    private static byte[] InflateProfile(byte[] file, int start, int length)
    {
        using var compressed = new MemoryStream(file, start, length, writable: false);
        using var inflater = new ZLibStream(compressed, CompressionMode.Decompress);
        var buffer = new byte[65_536];
        var total = 0;
        while (true)
        {
            if (total == buffer.Length)
            {
                if (total > IccProfile.MaxLength)
                {
                    break;
                }

                Array.Resize(ref buffer, (int)Math.Min(2L * buffer.Length, IccProfile.MaxLength + 1L));
            }

            var read = inflater.Read(buffer, total, buffer.Length - total);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total == buffer.Length ? buffer : buffer[..total];
    }

    private static PngHeader ReadHeader(ReadOnlySpan<byte> data)
    {
        if (data.Length != 13)
        {
            throw Damaged($"its IHDR has a length of {data.Length}, not 13");
        }

        var width = BinaryPrimitives.ReadUInt32BigEndian(data);
        var height = BinaryPrimitives.ReadUInt32BigEndian(data[4..]);
        if (width is 0 or > int.MaxValue || height is 0 or > int.MaxValue)
        {
            throw Damaged("its IHDR gives a width or height of 0, or more than 2,147,483,647");
        }

        int depth = data[8];
        int type = data[9];
        var allowed = type switch
        {
            0 => depth is 1 or 2 or 4 or 8 or 16,
            2 or 4 or 6 => depth is 8 or 16,
            3 => depth is 1 or 2 or 4 or 8,
            _ => false,
        };
        if (!allowed)
        {
            throw Damaged($"its IHDR gives colour type {type} at bit depth {depth}, which PNG doesn't allow");
        }

        if (data[10] != 0 || data[11] != 0 || data[12] > 1)
        {
            throw Damaged("its IHDR gives a compression, filter or interlace method PNG doesn't define");
        }

        return new PngHeader((int)width, (int)height, depth, type, data[12] == 1);
    }

    // A tRNS fits: 2 bytes for grey, 6 for RGB, and no more than the palette's entries for a palette.
    private static bool FitsColourType(PngHeader header, ReadOnlySpan<byte> data, byte[]? palette) => header.ColourType switch
    {
        0 => data.Length == 2,
        2 => data.Length == 6,
        3 => data.Length >= 1 && data.Length <= palette!.Length / 3,
        _ => false,
    };

    // pHYs in pixels per metre, as pixels per inch, when its unit is the metre and both axes are positive (IM-03).
    private static (double X, double Y)? Physical(ReadOnlySpan<byte> data)
    {
        if (data.Length != 9 || data[8] != 1)
        {
            return null;
        }

        var x = BinaryPrimitives.ReadUInt32BigEndian(data);
        var y = BinaryPrimitives.ReadUInt32BigEndian(data[4..]);
        return x > 0 && y > 0 ? (x * 0.0254, y * 0.0254) : null;
    }

    private static InvalidDataException OutOfPlace(string name, int position) => Damaged($"its '{name}' chunk at byte {position} is out of place");

    private static InvalidDataException Damaged(string problem) => new($"The PNG is damaged: {problem}.");
}
