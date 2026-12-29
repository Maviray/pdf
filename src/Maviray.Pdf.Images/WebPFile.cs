using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A WebP file's chunks (spec WP-01; RFC 9649, section 2): the canvas, the image drawn on it, which is the only one or an
/// animation's first frame, and the colour profile and Exif. The chunks that a file has decide, not its flags for them.
/// </summary>
/// <param name="Width">The canvas's width in pixels.</param>
/// <param name="Height">The canvas's height in pixels.</param>
/// <param name="X">The image's place on the canvas, from its left.</param>
/// <param name="Y">The image's place on the canvas, from its top.</param>
/// <param name="Image">The image: its own size, and its data.</param>
/// <param name="Profile">The colour profile, when it can be used.</param>
/// <param name="IgnoredProfileReason">Why a colour profile isn't used, or null.</param>
/// <param name="Exif">The orientation and the resolution.</param>
internal sealed record WebPFile(
    int Width,
    int Height,
    int X,
    int Y,
    WebPFrame Image,
    IccProfile? Profile,
    string? IgnoredProfileReason,
    ExifData Exif)
{
    private const int ChunkHeaderLength = 8;
    private const int CanvasLength = 10;
    private const int FrameHeaderLength = 16;
    private const byte AnimationFlag = 0x02;

    private static readonly uint RiffId = Id("RIFF"u8);
    private static readonly uint CanvasId = Id("VP8X"u8);
    private static readonly uint LossyId = Id("VP8 "u8);
    private static readonly uint LosslessId = Id("VP8L"u8);
    private static readonly uint AlphaId = Id("ALPH"u8);
    private static readonly uint FrameId = Id("ANMF"u8);
    private static readonly uint ProfileId = Id("ICCP"u8);
    private static readonly uint ExifId = Id("EXIF"u8);

    /// <summary>Reads <paramref name="file"/>, which must start with WebP's signature. What it keeps is copied.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The image is of a kind the library doesn't read.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static WebPFile Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);

        // The file is one chunk, RIFF, whose contents start with WEBP. What follows it isn't the file's.
        var riff = ChunkAt(file, 0, int.MaxValue);
        CheckLength("RIFF", riff, 4);

        Canvas? canvas = null;
        Chunk? held = null; // the image, or the first frame
        Chunk? alpha = null; // the first before the image
        Chunk? exif = null;
        (IccProfile? Profile, string? Reason) profile = (null, null);
        var first = true;
        foreach (var chunk in Chunks(file, riff.Start + 4, riff.End))
        {
            if (first)
            {
                canvas = ReadCanvas(file, chunk);
                first = false;
            }

            if (chunk.Id == ProfileId)
            {
                // Only the first can give the profile, and the first reason found stays, as in a PNG.
                if (profile != (null, null))
                {
                    profile.Reason ??= "it has a second ICCP chunk";
                }
                else
                {
                    profile = held is null ? ReadProfile(file, chunk) : (null, "its ICCP chunk comes after its image");
                }
            }
            else if (chunk.Id == ExifId)
            {
                exif ??= chunk;
            }
            else if (chunk.Id == AlphaId && held is null)
            {
                alpha ??= chunk;
            }
            else if (canvas is { IsAnimated: true } ? chunk.Id == FrameId : IsImage(chunk))
            {
                held ??= chunk;
            }
        }

        if (held is not { } place)
        {
            throw Damaged("it has no image");
        }

        var (x, y) = (0, 0);
        if (canvas is { IsAnimated: true })
        {
            (x, y) = ReadFrame(file, place, canvas);
            (place, alpha) = ImageOf(file, place);
        }

        var image = place.Id == LossyId ? ReadLossy(file, place, alpha) : ReadLossless(file, place);
        canvas ??= new Canvas(image.Width, image.Height, false);
        if (canvas.IsAnimated)
        {
            // Its own size counts, where the one stated for the frame differs.
            CheckFrame(canvas, x, y, image.Width, image.Height);
        }
        else if ((canvas.Width, canvas.Height) != (image.Width, image.Height))
        {
            throw Damaged($"its image is {image.Width} by {image.Height} pixels, on a canvas of {canvas.Width} by {canvas.Height}");
        }

        return new WebPFile(
            canvas.Width,
            canvas.Height,
            x,
            y,
            image,
            profile.Profile,
            profile.Reason,
            ReadExif(exif is { } block ? block.Of(file) : []));
    }

    /// <summary>The error for a damaged file, with what is wrong with it.</summary>
    internal static InvalidDataException Damaged(string problem) => new($"The WebP is damaged: {problem}.");

    /// <summary>The error for image data that ends before the image does.</summary>
    internal static InvalidDataException EndsEarly() => Damaged("its image data ends before its last pixel");

    // The chunks from start to end. The last one's byte of padding, after an odd number of them, may be missing, and the end
    // may count it or not.
    private static IEnumerable<Chunk> Chunks(byte[] file, int start, int end)
    {
        while (start < end)
        {
            var chunk = ChunkAt(file, start, end);
            yield return chunk;
            start = chunk.End + (chunk.Length & 1);
        }
    }

    private static Chunk ChunkAt(byte[] file, int at, int end)
    {
        var start = at + ChunkHeaderLength;
        if (start <= Math.Min(end, file.Length))
        {
            var id = Id(file.AsSpan(at));
            var length = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + 4));

            // The two that hold chunks may count a last byte that the file lacks. The walk inside them finds whether it was
            // padding, as any other chunk must be whole.
            var missing = id == RiffId || id == FrameId ? 1 : 0;
            if (length <= Math.Min(end, file.Length + missing) - start)
            {
                return new Chunk(id, start, (int)length);
            }
        }

        throw Damaged($"its chunk at byte {at} is cut short");
    }

    // The canvas, from the file's first chunk, or null where that is the image, whose size it then has.
    private static Canvas? ReadCanvas(byte[] file, Chunk chunk)
    {
        if (chunk.Id != CanvasId)
        {
            return IsImage(chunk) ? null : throw Damaged("its first chunk isn't VP8X, VP8 or VP8L");
        }

        CheckLength("VP8X", chunk, CanvasLength);
        var header = chunk.Of(file);
        return new Canvas(1 + UInt24(header, 4), 1 + UInt24(header, 7), (header[0] & AnimationFlag) != 0);
    }

    // The first frame's place on the canvas.
    private static (int X, int Y) ReadFrame(byte[] file, Chunk frame, Canvas canvas)
    {
        CheckLength("ANMF", frame, FrameHeaderLength);
        var header = file.AsSpan(frame.Start); // not Of, as the file may lack the frame's last byte
        var (x, y) = (2 * UInt24(header, 0), 2 * UInt24(header, 3));
        CheckFrame(canvas, x, y, 1 + UInt24(header, 6), 1 + UInt24(header, 9));
        return (x, y);
    }

    // The first frame's image, and the first alpha before it.
    private static (Chunk Image, Chunk? Alpha) ImageOf(byte[] file, Chunk frame)
    {
        Chunk? image = null;
        Chunk? alpha = null;
        foreach (var chunk in Chunks(file, frame.Start + FrameHeaderLength, frame.End))
        {
            if (IsImage(chunk))
            {
                image ??= chunk;
            }
            else if (chunk.Id == AlphaId && image is null)
            {
                alpha ??= chunk;
            }
        }

        return (image ?? throw Damaged("its first frame has no image"), alpha);
    }

    // It has its alpha in its own pixels, so a chunk of alpha beside it is skipped.
    private static WebPFrame ReadLossless(byte[] file, Chunk chunk)
    {
        var data = chunk.Of(file);
        var header = Vp8lHeader.Read(data);
        return new WebPFrame(header.Width, header.Height, header.HasAlpha, false, data[Vp8lHeader.Length..].ToArray(), default);
    }

    private static WebPFrame ReadLossy(byte[] file, Chunk chunk, Chunk? alpha)
    {
        if (alpha is { Length: 0 })
        {
            throw Damaged("its ALPH chunk is empty");
        }

        var data = chunk.Of(file);
        var header = Vp8Header.Read(data);
        return new WebPFrame(
            header.Width, header.Height, alpha is not null, true, data.ToArray(), alpha is { } held ? held.Of(file).ToArray() : default);
    }

    private static void CheckFrame(Canvas canvas, int x, int y, int width, int height)
    {
        if (x + width > canvas.Width || y + height > canvas.Height)
        {
            throw Damaged(
                $"its first frame, {width} by {height} pixels at ({x}, {y}), leaves its canvas of {canvas.Width} by {canvas.Height}");
        }
    }

    private static (IccProfile? Profile, string? Reason) ReadProfile(byte[] file, Chunk chunk)
    {
        var profile = IccProfile.Check(chunk.Of(file).ToArray(), 3, out var problem);
        return (profile, problem);
    }

    // RFC 9649 has the block without its prefix, and some programs write it with one.
    private static ExifData ReadExif(ReadOnlySpan<byte> block) =>
        block.StartsWith("Exif\0\0"u8) ? ExifReader.Read(block) : ExifReader.ReadTiff(block);

    private static void CheckLength(string name, Chunk chunk, int least)
    {
        if (chunk.Length < least)
        {
            throw Damaged($"its {name} chunk has {chunk.Length} bytes, fewer than {least}");
        }
    }

    private static bool IsImage(Chunk chunk) => chunk.Id == LosslessId || chunk.Id == LossyId;

    private static uint Id(ReadOnlySpan<byte> name) => BinaryPrimitives.ReadUInt32LittleEndian(name);

    private static int UInt24(ReadOnlySpan<byte> bytes, int at) => bytes[at] | (bytes[at + 1] << 8) | (bytes[at + 2] << 16);

    private sealed record Canvas(int Width, int Height, bool IsAnimated);

    // A chunk's name, and where its contents are in the file.
    private readonly record struct Chunk(uint Id, int Start, int Length)
    {
        public int End => Start + Length;

        public ReadOnlySpan<byte> Of(byte[] file) => file.AsSpan(Start, Length);
    }
}
