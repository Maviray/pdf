using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A GIF file's first frame, read at the call (spec GF-01): its blocks are walked and its codes decoded, without its pixels
/// being kept. What the PDF needs is kept: the canvas, the frame's place on it, its colour table and its image data.
/// </summary>
internal sealed class GifImage : DecodedImage
{
    private const int SignatureLength = 6;
    private const int ScreenDescriptorLength = 7;
    private const int ImageDescriptorLength = 9;

    // An interlaced frame's passes: every eighth row from 0, every eighth from 4, every fourth from 2, every other from 1.
    private static readonly (int First, int Step)[] Passes = [(0, 8), (4, 8), (2, 4), (1, 2)];

    private readonly Frame _frame;

    private GifImage(string digest, Frame frame, SampleLayout layout)
        : base(digest, layout.Width, layout.Height, 1, 96, 96, null, null)
    {
        _frame = frame;
        Layout = layout;
    }

    public override string Format => "GIF";

    public override SampleLayout Layout { get; }

    /// <summary>Reads <paramref name="file"/>, which must start with GIF's signature.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file takes more than 256 MiB decoded.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static new GifImage Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var position = SignatureLength;
        var screen = Take(file, ref position, ScreenDescriptorLength, "screen descriptor");
        var canvas = (Width: Word(screen, 0), Height: Word(screen, 2));
        var table = ReadTable(file, ref position, screen[4], "global colour table");
        var transparent = SkipToImage(file, ref position);

        var descriptor = Take(file, ref position, ImageDescriptorLength, "image descriptor");
        var (x, y, width, height) = (Word(descriptor, 0), Word(descriptor, 2), Word(descriptor, 4), Word(descriptor, 6));
        if (width == 0 || height == 0)
        {
            throw Damaged($"its first frame is {width} by {height} pixels");
        }

        var palette = ReadTable(file, ref position, descriptor[8], "local colour table") ?? table
            ?? throw Damaged("its first frame has no colour table");

        // A frame that reaches past the canvas makes it larger.
        var layout = new SampleLayout(Math.Max(canvas.Width, x + width), Math.Max(canvas.Height, y + height), 1, 8, 0, palette);
        var covered = width == layout.Width && height == layout.Height;
        CheckSize("GIF", (layout with { MaskBits = transparent is null && covered ? 0 : 8 }).Size);

        var codeSize = Take(file, ref position, 1, "image data")[0];
        if (codeSize is < 2 or > 8)
        {
            throw Damaged($"its code size is {codeSize}, not 2 to 8");
        }

        var frame = new Frame(x, y, width, height, (descriptor[8] & 0x40) != 0, transparent, codeSize, JoinBlocks(file, position));
        var seen = HasTransparentPixel(frame, palette.Length / 3);
        return new GifImage(
            Convert.ToHexStringLower(SHA256.HashData(file)), frame, layout with { MaskBits = seen || !covered ? 8 : 0 });
    }

    /// <summary>The error for a damaged file, with what is wrong with it.</summary>
    internal static InvalidDataException Damaged(string problem) => new($"The GIF is damaged: {problem}.");

    /// <summary>
    /// The canvas's indices, and alpha 0 where the frame doesn't cover it or has its transparent index. A transparent pixel has
    /// the index of the visible one nearest to it (IF-03). Where none is visible, an index past the colour table becomes 0, since
    /// PDF looks it up.
    /// </summary>
    public override (byte[] Colour, byte[]? Mask) Decode()
    {
        var colour = new byte[PixelWidth * PixelHeight];
        var mask = HasSoftMask ? new byte[colour.Length] : null;
        var entries = Layout.Palette.Length / 3;
        var codes = new GifCodeReader(_frame.Data, _frame.CodeSize);
        foreach (var row in Rows(_frame))
        {
            var start = ((_frame.Y + row) * PixelWidth) + _frame.X;
            var pixels = colour.AsSpan(start, _frame.Width);
            _ = codes.Read(pixels);
            if (mask is null)
            {
                continue;
            }

            var alphas = mask.AsSpan(start, _frame.Width);
            alphas.Fill(255);
            if (_frame.Transparent is { } transparent)
            {
                for (var i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i] == transparent)
                    {
                        alphas[i] = 0;
                    }
                }

                if (transparent >= entries)
                {
                    pixels.Replace(transparent, (byte)0);
                }
            }
        }

        if (mask is not null)
        {
            HiddenColours.Spread(mask, PixelWidth, colour);
        }

        return (colour, mask);
    }

    // Decodes every pixel a row at a time, checks each that is seen against the colour table, and tells whether one isn't.
    private static bool HasTransparentPixel(Frame frame, int entries)
    {
        var codes = new GifCodeReader(frame.Data, frame.CodeSize);
        var row = new byte[frame.Width];
        var transparent = false;
        for (var y = 0; y < frame.Height; y++)
        {
            var count = codes.Read(row);
            if (count < row.Length)
            {
                throw Damaged($"its image data ends at pixel {((long)y * frame.Width) + count} of {(long)frame.Width * frame.Height}");
            }

            transparent |= frame.Transparent is { } index && row.AsSpan().Contains(index);
            if (entries <= byte.MaxValue && row.AsSpan().ContainsAnyInRange((byte)entries, byte.MaxValue))
            {
                foreach (var pixel in row)
                {
                    if (pixel >= entries && pixel != frame.Transparent)
                    {
                        throw Damaged($"its first frame has colour {pixel} of a palette of {entries}");
                    }
                }
            }
        }

        return transparent;
    }

    // The frame's rows, in the order in which its data holds them.
    private static IEnumerable<int> Rows(Frame frame)
    {
        foreach (var (first, step) in frame.Interlaced ? Passes : [(0, 1)])
        {
            for (var row = first; row < frame.Height; row += step)
            {
                yield return row;
            }
        }
    }

    // Walks the extensions before the first image, and gives the last graphic control extension's transparent index, or null.
    private static byte? SkipToImage(byte[] file, ref int position)
    {
        byte? transparent = null;
        while (true)
        {
            var at = position;
            var kind = at < file.Length ? file[position++] : (byte)0x3B;
            switch (kind)
            {
                case 0x2C:
                    return transparent;
                case 0x3B:
                    throw Damaged("it has no image");
                case 0x21:
                    var part = $"extension at byte {at}";
                    if (Take(file, ref position, 1, part)[0] == 0xF9)
                    {
                        transparent = ReadGraphicControl(file, ref position, part);
                    }

                    while (!TakeBlock(file, ref position, part).IsEmpty)
                    {
                    }

                    break;
                default:
                    throw Damaged($"its block at byte {at} is of an unknown kind, 0x{kind:X2}");
            }
        }
    }

    private static byte? ReadGraphicControl(byte[] file, ref int position, string part)
    {
        var control = TakeBlock(file, ref position, part);
        return control.Length != 4 ? throw Damaged($"its graphic control extension has {control.Length} bytes, not 4")
            : (control[0] & 1) != 0 ? control[3]
            : null;
    }

    // The colour table that a descriptor's flags give, or null without one.
    private static byte[]? ReadTable(byte[] file, ref int position, byte flags, string part) =>
        (flags & 0x80) == 0 ? null : Take(file, ref position, 3 << ((flags & 7) + 1), part).ToArray();

    // The image data's blocks, joined. Some files leave out the empty block, the trailer or the end code, so a file that ends
    // inside its data gives what it holds, and only a pixel that it lacks is damage.
    private static byte[] JoinBlocks(byte[] file, int position)
    {
        using var data = new MemoryStream();
        while (position < file.Length && file[position] is var length and not 0)
        {
            position++;
            var held = Math.Min(length, file.Length - position);
            data.Write(file, position, held);
            position += held;
        }

        return data.ToArray();
    }

    // A data block: its length in a byte, and its bytes. An empty one ends them.
    private static ReadOnlySpan<byte> TakeBlock(byte[] file, ref int position, string part) =>
        Take(file, ref position, Take(file, ref position, 1, part)[0], part);

    private static ReadOnlySpan<byte> Take(byte[] file, ref int position, int length, string part)
    {
        if (length > file.Length - position)
        {
            throw Damaged($"its {part} runs past the end of the file");
        }

        position += length;
        return file.AsSpan(position - length, length);
    }

    private static int Word(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadUInt16LittleEndian(bytes[at..]);

    // The first frame: its place on the canvas, its transparent index, and its codes.
    private sealed record Frame(
        int X, int Y, int Width, int Height, bool Interlaced, byte? Transparent, int CodeSize, ReadOnlyMemory<byte> Data);
}
