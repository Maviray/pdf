using System.Buffers.Binary;
using System.Security.Cryptography;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A JPEG file, read at the call by walking its markers, without decoding its compressed data (spec IM-02).
/// <see cref="Data"/> is what the PDF holds (IM-05): the file from <c>SOI</c> to <c>EOI</c> without the segments that
/// carry only metadata, and with JFIF's thumbnail gone. Its colour profile, in <c>ICC_PROFILE</c> segments, is read
/// apart from it (IC-01).
/// </summary>
internal sealed class JpegImage : RasterImage
{
    private const string ProfileNotWhole = "its ICC_PROFILE segments don't make one whole profile";

    private JpegImage(
        string digest,
        Frame frame,
        int orientation,
        double horizontalResolution,
        double verticalResolution,
        bool holdsRgb,
        JpegColours colours,
        byte[] data,
        (IccProfile? Profile, string? Reason) profile)
        : base(digest, frame.Width, frame.Height, orientation, horizontalResolution, verticalResolution, profile.Profile, profile.Reason)
    {
        Components = frame.Ids.Length;
        HoldsRgb = holdsRgb;
        Colours = colours;
        Data = data;
    }

    /// <summary>The number of components: 1 (grey), 3 (RGB) or 4 (CMYK).</summary>
    public int Components { get; }

    /// <summary>
    /// Whether its three components hold RGB rather than YCbCr: their ids are <c>R</c>, <c>G</c> and <c>B</c>, and it has
    /// neither a JFIF nor an Adobe marker, which would say otherwise (IM-05).
    /// </summary>
    public bool HoldsRgb { get; }

    /// <summary>
    /// What its components hold, for the decoder (P4 image downsampling spec, JD-02): the colours a viewer draws from the
    /// file. An Adobe marker's transform says so, as it does in a PDF, and without one <see cref="HoldsRgb"/> does. Four
    /// components with a transform other than 0 are YCCK.
    /// </summary>
    public JpegColours Colours { get; }

    /// <summary>The image's data as the PDF holds it (IM-05).</summary>
    public ReadOnlyMemory<byte> Data { get; }

    public override string Format => "JPEG";

    public override bool IsCmyk => Components == 4;

    /// <summary>Reads <paramref name="file"/>, which must start with a JPEG's signature.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file isn't a JPEG, or is a kind that PDF can't hold.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static new JpegImage Read(byte[] file) => Read(file, isBare: false);

    /// <summary>
    /// Reads <paramref name="file"/> as a part of another file, which says itself what the picture is (P4 image formats spec,
    /// TF-05): no marker that is only metadata is read or kept, so neither JFIF's nor Adobe's says what the components hold.
    /// </summary>
    /// <inheritdoc cref="Read(byte[])"/>
    public static JpegImage WithoutMetadata(byte[] file) => Read(file, isBare: true);

    private static JpegImage Read(byte[] file, bool isBare)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (file.Length < 3 || file[0] != 0xFF || file[1] != 0xD8 || file[2] != 0xFF)
        {
            throw new NotSupportedException(NeitherJpegNorPng);
        }

        using var output = new MemoryStream(file.Length);
        output.Write([0xFF, 0xD8]);
        Frame? frame = null;
        var scanned = false;
        Jfif? jfif = null;
        byte? adobeTransform = null;
        ExifData? exif = null;
        List<Range>? profileChunks = null;
        var position = 2;
        while (true)
        {
            // Stray bytes before a marker are skipped and left out, as libjpeg and browsers skip them (P2.11 review), and
            // so are fill bytes (P2.11 plan, ruling 6).
            while (position < file.Length && file[position] != 0xFF)
            {
                position++;
            }

            while (position < file.Length && file[position] == 0xFF)
            {
                position++;
            }

            if (position >= file.Length)
            {
                throw Damaged("it ends before its end marker");
            }

            var at = position - 1;
            var marker = file[position++];
            switch (marker)
            {
                case 0xD9:
                    if (!scanned)
                    {
                        throw Damaged("it has no scan");
                    }

                    // Anything after EOI, such as a motion photo's video, is dropped.
                    output.Write([0xFF, 0xD9]);
                    var holdsRgb = frame!.HoldsRgbIds && jfif is null && adobeTransform is null;
                    return new JpegImage(
                        Convert.ToHexStringLower(SHA256.HashData(file)),
                        frame,
                        exif?.Orientation ?? 1,
                        Resolution(jfif, exif).Horizontal,
                        Resolution(jfif, exif).Vertical,
                        holdsRgb,
                        ColoursOf(frame.Ids.Length, holdsRgb, adobeTransform),
                        output.ToArray(),
                        ReadProfile(file, profileChunks, frame.Ids.Length));
                case 0xD8:
                    throw Damaged($"it has a second start marker, at byte {at}");
                case >= 0xD0 and <= 0xD7:
                    throw Damaged($"it has a restart marker outside a scan, at byte {at}");
                case 0x00:
                    // A stuffed FF 00 is scan data, and outside a scan it is stray.
                    continue;
                case 0x01:
                    output.Write([0xFF, 0x01]);
                    continue;
            }

            if (position + 2 > file.Length)
            {
                throw Damaged($"its segment at byte {at} runs past the end of the file");
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(position));
            if (length < 2)
            {
                throw Damaged($"its segment at byte {at} has a length of {length}, less than 2");
            }

            if (position + length > file.Length)
            {
                throw Damaged($"its segment at byte {at} runs past the end of the file");
            }

            var segment = file.AsSpan(at, length + 2);
            var payload = file.AsSpan(position + 2, length - 2);
            position += length;
            switch (marker)
            {
                case >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC:
                    frame = frame is null ? Frame.Read(marker, payload, at) : throw Damaged($"it has a second frame header, at byte {at}");
                    output.Write(segment);
                    break;
                case 0xDA:
                    if (frame is null)
                    {
                        throw Damaged($"its scan at byte {at} comes before a frame header");
                    }

                    scanned = true;
                    output.Write(segment);
                    position = CopyScan(file, position, output);
                    break;
                case >= 0xE0 and <= 0xEF when isBare:
                    break;
                case 0xE0:
                    // JFIF's own, at least 14 bytes, is kept without its thumbnail; JFXX's thumbnails go (ruling 7).
                    if (jfif is null && payload.Length >= 14 && payload.StartsWith("JFIF\0"u8))
                    {
                        jfif = new Jfif(payload[7], BinaryPrimitives.ReadUInt16BigEndian(payload[8..]), BinaryPrimitives.ReadUInt16BigEndian(payload[10..]));
                        output.Write([0xFF, 0xE0, 0x00, 0x10]);
                        output.Write(payload[..12]);
                        output.Write([0x00, 0x00]);
                    }

                    break;
                case 0xEE:
                    if (adobeTransform is null && payload.Length >= 12 && payload.StartsWith("Adobe"u8))
                    {
                        adobeTransform = payload[11];
                        output.Write(segment);
                    }

                    break;
                case 0xE1:
                    if (exif is null && payload.StartsWith("Exif\0\0"u8))
                    {
                        exif = ExifReader.Read(payload);
                    }

                    break;
                case 0xE2 when payload.StartsWith("ICC_PROFILE\0"u8):
                    // A chunk of the colour profile (ICC.1:2004-10, Annex B.4), joined at EOI; it isn't kept in Data.
                    (profileChunks ??= []).Add(new Range(at + 4, at + 2 + length));
                    break;
                case >= 0xE0 and <= 0xEF or 0xFE:
                    break;
                default:
                    output.Write(segment);
                    break;
            }
        }
    }

    /// <summary>
    /// The image as its file gives it (IM-05): the frame's size and colour space at 8 bits, or its profile's (IC-03), CMYK
    /// inverted by its <c>/Decode</c>, RGB held as such with <c>/ColorTransform 0</c>, and <see cref="Data"/> with
    /// <c>/DCTDecode</c>.
    /// </summary>
    public override ImageStreams AsItIs(PdfReference? profile)
    {
        var dictionary = Dictionary(PixelWidth, PixelHeight, profile);
        if (HoldsRgb)
        {
            dictionary.Set(new PdfName("DecodeParms"), new PdfDictionary().Set(new PdfName("ColorTransform"), new PdfInteger(0)));
        }

        return Streams(dictionary, Data);
    }

    /// <summary>
    /// The image scaled down (P4 image downsampling spec, DS-04): decoded, averaged and encoded again, with as many
    /// components, and its chroma as fine as the file has it. A file that holds RGB becomes YCbCr, as the encoder writes,
    /// which PDF reads without <c>/ColorTransform</c>.
    /// </summary>
    public override ImageStreams? Downsampled(int width, int height, int quality, PdfReference? profile, out string? problem) =>
        Scaled(width, height, quality, Colours, out problem) is { } data ? Streams(Dictionary(width, height, profile), data) : null;

    /// <summary>
    /// A JPEG file of the image scaled down, as <see cref="Downsampled"/> has it, or null and the <paramref name="problem"/> that
    /// keeps it from being scaled.
    /// </summary>
    /// <param name="width">The new width in pixels.</param>
    /// <param name="height">The new height in pixels.</param>
    /// <param name="quality">The new JPEG's quality, 1 to 100.</param>
    /// <param name="colours">What the components hold, whatever the file says.</param>
    /// <param name="problem">A phrase about the JPEG, or null.</param>
    public byte[]? Scaled(int width, int height, int quality, JpegColours colours, out string? problem)
    {
        if (JpegDecoder.Decode(this, out problem, BytesBeside(width, height), colours) is not { } samples)
        {
            return null;
        }

        var stored = new byte[PixelWidth * Components];
        var (colour, _) = AreaScaler.Scale(
            (row, colours, _) =>
            {
                samples.CopyRow(row, stored);
                for (var i = 0; i < stored.Length; i++)
                {
                    colours[i] = stored[i];
                }
            },
            (PixelWidth, PixelHeight),
            (width, height),
            new SampleFormat(Components, ColourBytes: 1, MaskBytes: 0));
        return JpegEncoder.Encode(colour, width, height, Components, samples.LumaFactors, quality);
    }

    // What scaling holds beside the decoder's blocks (DS-06; P4.8 plan, ruling 6): the scaler's rows and the row it reads;
    // the new image; and the encoder's file twice, at a byte a sample, and its coefficients, 2 bytes each, for whole blocks
    // at most 16 pixels a side.
    private long BytesBeside(int width, int height)
    {
        var format = new SampleFormat(Components, ColourBytes: 1, MaskBytes: 0);
        return ((long)PixelWidth * Components) + AreaScaler.RowBytes(PixelWidth, width, format)
            + (3 * format.Size(width, height)) + (sizeof(short) * format.Size((width + 15) & ~15, (height + 15) & ~15));
    }

    private static ImageStreams Streams(PdfDictionary dictionary, ReadOnlyMemory<byte> data) =>
        new(new PdfStream(dictionary, data) { EncodedWith = new PdfName("DCTDecode") }, null);

    private PdfDictionary Dictionary(int width, int height, PdfReference? profile)
    {
        PdfObject colourSpace = profile is null
            ? new PdfName(Components switch { 1 => "DeviceGray", 3 => "DeviceRGB", _ => "DeviceCMYK" })
            : new PdfArray(new PdfName("ICCBased"), profile);
        var dictionary = ImageStreams.Dictionary(width, height, colourSpace, bits: 8);
        if (IsCmyk)
        {
            // CMYK JPEGs store their values inverted, as Adobe's do, and browsers and Pillow read every one so.
            var one = new PdfInteger(1);
            var zero = new PdfInteger(0);
            dictionary.Set(new PdfName("Decode"), new PdfArray(one, zero, one, zero, one, zero, one, zero));
        }

        return dictionary;
    }

    /// <summary>
    /// Joins the <c>ICC_PROFILE</c> chunks in sequence order, and checks the profile (IC-01, IC-02). They make one
    /// profile when each has its identifier, sequence number and count, every count is the same, and the sequence numbers
    /// are 1 to the count, each once.
    /// </summary>
    private static (IccProfile? Profile, string? Reason) ReadProfile(byte[] file, List<Range>? chunks, int components)
    {
        if (chunks is null)
        {
            return (null, null);
        }

        var first = file.AsSpan(chunks[0]);
        var count = first.Length >= 14 ? first[13] : 0;
        if (count == 0 || chunks.Count != count)
        {
            return (null, ProfileNotWhole);
        }

        var parts = new Range?[count];
        var length = 0;
        foreach (var chunk in chunks)
        {
            var payload = file.AsSpan(chunk);
            if (payload.Length < 14 || payload[13] != count || payload[12] == 0 || payload[12] > count || parts[payload[12] - 1] is not null)
            {
                return (null, ProfileNotWhole);
            }

            parts[payload[12] - 1] = new Range(chunk.Start.Value + 14, chunk.End);
            length += payload.Length - 14;
        }

        var bytes = new byte[length];
        var written = 0;
        foreach (var part in parts)
        {
            var span = file.AsSpan(part!.Value);
            span.CopyTo(bytes.AsSpan(written));
            written += span.Length;
        }

        var profile = IccProfile.Check(bytes, components, out var problem);
        return (profile, problem);
    }

    /// <summary>
    /// Copies a scan's entropy-coded data, from <paramref name="position"/> to the marker after it, and returns where that
    /// marker's fill bytes start. A stuffed <c>FF 00</c> and a restart marker are data; fill bytes are dropped.
    /// </summary>
    private static int CopyScan(byte[] file, int position, MemoryStream output)
    {
        var start = position;
        while (position < file.Length)
        {
            if (file[position] != 0xFF)
            {
                position++;
                continue;
            }

            var next = position + 1;
            while (next < file.Length && file[next] == 0xFF)
            {
                next++;
            }

            if (next >= file.Length)
            {
                break;
            }

            var code = file[next];
            if (code == 0x00)
            {
                position = next + 1;
            }
            else if (code is >= 0xD0 and <= 0xD7)
            {
                output.Write(file.AsSpan(start, position - start));
                output.Write([0xFF, code]);
                position = next + 1;
                start = position;
            }
            else
            {
                break;
            }
        }

        output.Write(file.AsSpan(start, position - start));
        return position;
    }

    private static JpegColours ColoursOf(int components, bool holdsRgb, byte? adobeTransform) => components switch
    {
        3 when !holdsRgb && adobeTransform != 0 => JpegColours.YCbCr,
        4 when adobeTransform is not (null or 0) => JpegColours.Ycck,
        _ => JpegColours.AsStored,
    };

    /// <summary>JFIF's density when its unit is the inch or the centimetre, otherwise Exif's, otherwise 96 (IM-03).</summary>
    private static (double Horizontal, double Vertical) Resolution(Jfif? jfif, ExifData? exif)
    {
        if (jfif is { Units: 1 or 2, X: > 0, Y: > 0 } density)
        {
            var scale = density.Units == 2 ? 2.54 : 1;
            return (density.X * scale, density.Y * scale);
        }

        return exif is { HorizontalResolution: { } x, VerticalResolution: { } y } ? (x, y) : (96, 96);
    }

    private static InvalidDataException Damaged(string problem) => new($"The JPEG is damaged: {problem}.");

    /// <summary>What a JFIF <c>APP0</c> says about the resolution.</summary>
    private sealed record Jfif(byte Units, ushort X, ushort Y);

    /// <summary>A frame header that PDF can hold (IM-02).</summary>
    private sealed record Frame(int Width, int Height, byte[] Ids)
    {
        public bool HoldsRgbIds => Ids is [(byte)'R', (byte)'G', (byte)'B'];

        public static Frame Read(byte marker, ReadOnlySpan<byte> payload, int at)
        {
            var n = marker - 0xC0;
            if (n == 3)
            {
                throw new NotSupportedException("The JPEG is lossless (SOF3), which PDF can't hold.");
            }

            if (n is 5 or 6 or 7)
            {
                throw new NotSupportedException($"The JPEG is hierarchical (SOF{n}), which PDF can't hold.");
            }

            if (n >= 9)
            {
                throw new NotSupportedException($"The JPEG is arithmetic-coded (SOF{n}), which PDF can't hold.");
            }

            if (payload.Length < 6 || payload.Length != 6 + (3 * payload[5]))
            {
                throw Damaged($"its frame header at byte {at} doesn't match its length");
            }

            if (payload[0] != 8)
            {
                throw new NotSupportedException($"The JPEG has {payload[0]} bits per sample, and PDF holds 8.");
            }

            var components = payload[5];
            if (components is not (1 or 3 or 4))
            {
                throw new NotSupportedException($"The JPEG has {components} components, and PDF holds 1, 3 or 4.");
            }

            var height = BinaryPrimitives.ReadUInt16BigEndian(payload[1..]);
            var width = BinaryPrimitives.ReadUInt16BigEndian(payload[3..]);
            if (height == 0)
            {
                throw new NotSupportedException("The JPEG gives its height in a DNL marker, which the library doesn't read.");
            }

            if (width == 0)
            {
                throw Damaged("its frame has a width of 0");
            }

            var ids = new byte[components];
            for (var i = 0; i < components; i++)
            {
                ids[i] = payload[6 + (3 * i)];
            }

            return new Frame(width, height, ids);
        }
    }
}
