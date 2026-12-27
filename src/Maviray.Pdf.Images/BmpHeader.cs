using System.Buffers.Binary;
using System.Globalization;
using System.Numerics;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// What a BMP's headers say (spec BP-01), checked as far as the pixels aren't needed: the image's size, how its pixels are
/// stored, the masks that count, and where the file has its palette, its pixels and its colour profile.
/// </summary>
internal sealed class BmpHeader
{
    private const int FileHeaderLength = 14;
    private const int OldHeaderLength = 12;
    private const uint Rle8 = 1;
    private const uint Rle4 = 2;
    private const uint Bitfields = 3;

    // PROFILE_EMBEDDED, the letters MBED.
    private const uint Embedded = 0x4D424544;

    private static readonly string[] MaskNames = ["red", "green", "blue", "alpha"];

    private readonly uint[] _masks = new uint[4];

    private BmpHeader(ReadOnlySpan<byte> file)
    {
        if (file.Length < FileHeaderLength + 4)
        {
            throw CutHeader();
        }

        var length = BinaryPrimitives.ReadUInt32LittleEndian(file[FileHeaderLength..]);
        if (length is not (OldHeaderLength or 40 or 52 or 56 or 108 or 124))
        {
            throw new NotSupportedException($"The BMP has a header of {length} bytes, which the library doesn't read.");
        }

        if (file.Length - FileHeaderLength < length)
        {
            throw CutHeader();
        }

        var header = file.Slice(FileHeaderLength, (int)length);
        var used = 0u;
        var compression = 0u;
        long height;
        if (length == OldHeaderLength)
        {
            Width = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
            height = BinaryPrimitives.ReadUInt16LittleEndian(header[6..]);
            Bits = BinaryPrimitives.ReadUInt16LittleEndian(header[10..]);
        }
        else
        {
            Width = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
            height = BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
            Bits = BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
            compression = Number(header, 16);
            used = Number(header, 32);
            var (across, down) = (BinaryPrimitives.ReadInt32LittleEndian(header[24..]), BinaryPrimitives.ReadInt32LittleEndian(header[28..]));
            if (across > 0 && down > 0)
            {
                // Pixels a metre.
                (HorizontalResolution, VerticalResolution) = (across * 0.0254, down * 0.0254);
            }
        }

        CheckStorage(compression, height < 0);
        if (Width < 1 || height == 0)
        {
            throw BmpImage.Damaged(string.Create(CultureInfo.InvariantCulture, $"it is {Width} by {height} pixels"));
        }

        // A height of -2^31 is over the limit with a row less, too.
        TopDown = height < 0;
        Height = (int)Math.Min(Math.Abs(height), int.MaxValue);
        RunLengths = compression is Rle8 or Rle4;
        PaletteStart = FileHeaderLength + (int)length;
        if (Bits > 8)
        {
            if (compression == Bitfields && length == 40)
            {
                // The masks follow the header.
                PaletteStart += 12;
                if (file.Length < PaletteStart)
                {
                    throw CutHeader();
                }
            }

            ReadMasks(file[FileHeaderLength..], (int)length, compression == Bitfields);
        }

        ColourLength = length == OldHeaderLength ? 3 : 4;
        var offset = Number(file, 10);
        if (Bits <= 8)
        {
            Colours = CountColours(used, offset, length == OldHeaderLength);
        }

        PixelStart = offset == 0 ? PaletteStart + ((long)ColourLength * (used == 0 ? (uint)Colours : used)) : offset;
        if (PixelStart < PaletteStart + (ColourLength * Colours))
        {
            throw BmpImage.Damaged($"its pixels start at byte {PixelStart}, inside its header or palette");
        }

        if (length == 124 && Number(header, 56) == Embedded)
        {
            Profile = (FileHeaderLength + (long)Number(header, 112), Number(header, 116));
        }
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Whether the first row stored is the top one.</summary>
    public bool TopDown { get; }

    /// <summary>The bits of a pixel: 1, 4 or 8, an index into the palette, or 16, 24 or 32, a number the masks take apart.</summary>
    public int Bits { get; }

    /// <summary>Whether the pixels are stored as run lengths: <c>RLE8</c> or <c>RLE4</c>, by <see cref="Bits"/>.</summary>
    public bool RunLengths { get; }

    /// <summary>The bits of a pixel that hold its red, green, blue and alpha. An alpha that doesn't count is 0.</summary>
    public ReadOnlySpan<uint> Masks => _masks;

    /// <summary>Pixels per inch along the width: the file's own, or 96.</summary>
    public double HorizontalResolution { get; } = 96;

    /// <summary>Pixels per inch along the height: the file's own, or 96.</summary>
    public double VerticalResolution { get; } = 96;

    /// <summary>The byte at which the palette starts, or would.</summary>
    public int PaletteStart { get; }

    /// <summary>The bytes of a colour of the palette: 3, or 4 with one that isn't used.</summary>
    public int ColourLength { get; }

    /// <summary>The colours of the palette that the pixels can use, or 0 for pixels that hold their colours.</summary>
    public int Colours { get; }

    /// <summary>The byte at which the pixels start.</summary>
    public long PixelStart { get; }

    /// <summary>Where the file has its colour profile, or null without an embedded one.</summary>
    public (long Start, long Length)? Profile { get; }

    /// <summary>Reads the headers of <paramref name="file"/>, which must start with <c>BM</c>.</summary>
    /// <exception cref="NotSupportedException">The file is of a kind the library doesn't read.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static BmpHeader Read(ReadOnlySpan<byte> file) => new(file);

    // The compression, and whether it goes with the bits and with the order of the rows.
    private void CheckStorage(uint compression, bool topDown)
    {
        switch (compression)
        {
            case 4 or 5:
                throw new NotSupportedException($"The BMP holds {(compression == 4 ? "JPEG" : "PNG")} data, which the library doesn't read.");
            case > 5:
                throw new NotSupportedException($"The BMP has compression {compression}, which the library doesn't read.");
        }

        if (Bits is not (1 or 4 or 8 or 16 or 24 or 32))
        {
            throw new NotSupportedException($"The BMP has {Bits} bits a pixel, which the library doesn't read.");
        }

        var (name, fits) = compression switch
        {
            Rle8 => ("RLE8", Bits == 8),
            Rle4 => ("RLE4", Bits == 4),
            Bitfields => ("BITFIELDS", Bits > 8),
            _ => ("", true),
        };
        if (!fits)
        {
            throw BmpImage.Damaged($"it is compressed as {name}, which doesn't go with {Bits} bits a pixel");
        }

        if (topDown && compression is Rle8 or Rle4)
        {
            throw BmpImage.Damaged($"it is compressed as {name}, which doesn't go with rows stored from the top");
        }
    }

    // The masks that count (P4.10 plan, ruling 7). An alpha mask that the compression doesn't vouch for must be a run of bits
    // that the colours leave free, since writers fill the field in for files without alpha too.
    private void ReadMasks(ReadOnlySpan<byte> header, int length, bool given)
    {
        uint[] plain = Bits == 16 ? [0x7C00, 0x3E0, 0x1F] : [0xFF0000, 0xFF00, 0xFF];
        var taken = 0u;
        for (var i = 0; i < 3; i++)
        {
            _masks[i] = given ? Number(header, 40 + (4 * i)) : plain[i];
            CheckMask(i, ref taken);
        }

        if (length < 56 || Bits == 24)
        {
            return;
        }

        var alpha = Number(header, 52);
        if (given || (IsRun(alpha) && (alpha & taken) == 0))
        {
            _masks[3] = alpha;
            CheckMask(3, ref taken);
        }
    }

    private void CheckMask(int which, ref uint taken)
    {
        var mask = _masks[which];
        if (mask != 0 && !IsRun(mask))
        {
            throw BmpImage.Damaged($"its {MaskNames[which]} mask, 0x{mask:X8}, isn't one run of bits inside a pixel");
        }

        if ((mask & taken) != 0)
        {
            throw BmpImage.Damaged("its masks overlap");
        }

        taken |= mask;
    }

    // One bit, or several side by side, none of them past the pixel's.
    private bool IsRun(uint mask) =>
        mask != 0 && BitOperations.PopCount(mask) + BitOperations.TrailingZeroCount(mask) + BitOperations.LeadingZeroCount(mask) == 32
            && 32 - BitOperations.LeadingZeroCount(mask) <= Bits;

    // As many as the header says, and those that the bits can tell apart if it says 0. Colours past those are skipped. An old
    // header has no number, and old files leave some out, so there it is also what fits before the pixels.
    private int CountColours(uint used, uint offset, bool old)
    {
        var most = 1 << Bits;
        var colours = used == 0 ? most : (int)Math.Min(used, (uint)most);
        return old && offset >= PaletteStart ? (int)Math.Min(colours, (offset - PaletteStart) / ColourLength) : colours;
    }

    private static uint Number(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes[at..]);

    private static InvalidDataException CutHeader() => BmpImage.Damaged("its header runs past the end of the file");
}
