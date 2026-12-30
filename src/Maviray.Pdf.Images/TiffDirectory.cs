namespace Maviray.Pdf.Imaging;

/// <summary>
/// One of a TIFF's directories: its fields by their tags, of which the first counts where one is repeated (P4.13 plan, ruling
/// 3). A field is looked for in the file when it is asked for, so a directory costs nothing to have, and a wrong field that
/// nobody needs does no harm.
/// </summary>
/// <param name="file">The file, which holds the whole directory.</param>
/// <param name="start">Where the directory is: at the number of its fields.</param>
internal readonly struct TiffDirectory(TiffBytes file, int start)
{
    // The field types of TIFF 6.0 that are read.
    private const int Byte = 1;
    private const int Short = 3;
    private const int Long = 4;
    private const int Rational = 5;
    private const int Undefined = 7;

    private const int EntryLength = 12;

    private readonly int _next = start + LengthOf(file.UInt16(start)) - sizeof(uint);

    /// <summary>The bytes of the directory, with the offset of the next.</summary>
    public int Length => _next + sizeof(uint) - start;

    /// <summary>Where the next directory is, or 0.</summary>
    public uint Next => file.UInt32(_next);

    /// <summary>The bytes that a directory of <paramref name="count"/> fields takes, with the offset of the next.</summary>
    public static int LengthOf(int count) => sizeof(ushort) + (count * EntryLength) + sizeof(uint);

    /// <summary>The numbers of a field, or null when the directory doesn't have it, or it has no values.</summary>
    /// <exception cref="InvalidDataException">The field isn't one of numbers, or runs past the end of the file.</exception>
    public TiffNumbers? Numbers(TiffTag tag)
    {
        var field = Find(tag);
        if (field.Count == 0)
        {
            return null;
        }

        var size = SizeOf(field.Type);
        if (size == 0)
        {
            throw TiffPages.Damaged($"its {tag} has type {field.Type}");
        }

        return NumbersIn(field, size) ?? throw TiffPages.Damaged($"its {tag} runs past the end of the file");
    }

    /// <summary>A field's first number, or <paramref name="missing"/> when the directory doesn't have it.</summary>
    /// <exception cref="InvalidDataException">As for <see cref="Numbers"/>.</exception>
    public long Number(TiffTag tag, long missing) => Numbers(tag) is { } numbers ? numbers[0] : missing;

    /// <summary>A field's first number.</summary>
    /// <exception cref="InvalidDataException">The directory doesn't have it, or as for <see cref="Numbers"/>.</exception>
    public long Required(TiffTag tag) => Numbers(tag) is { } numbers ? numbers[0] : throw TiffPages.Damaged($"it has no {tag}");

    /// <summary>
    /// A field's first number where nothing of the picture depends on it: one that can't be read counts as missing.
    /// </summary>
    public long Hint(TiffTag tag, long missing)
    {
        var field = Find(tag);
        return field.Count > 0 && SizeOf(field.Type) is > 0 and var size && NumbersIn(field, size) is { } numbers ? numbers[0] : missing;
    }

    /// <summary>A field's first fraction, or null when the directory doesn't have one that means something.</summary>
    public double? Fraction(TiffTag tag)
    {
        var field = Find(tag);
        if (field is not { Type: Rational, Count: > 0 })
        {
            return null;
        }

        var (at, _) = Place(field, 8);
        return at + 8 <= file.Length && file.UInt32((int)at + 4) is > 0 and var denominator
            ? (double)file.UInt32((int)at) / denominator
            : null;
    }

    /// <summary>Where a field of bytes is, which may be past the end of the file, or null when the directory has none.</summary>
    public (long Start, long Length)? Bytes(TiffTag tag) =>
        Find(tag) is { Type: Byte or Undefined, Count: > 0 } field ? Place(field, 1) : null;

    // The bytes of a number of a type, or 0 for a type that isn't one of numbers.
    private static int SizeOf(int type) => type switch { Byte => 1, Short => 2, Long => 4, _ => 0 };

    // The first field of a tag. One that is missing has no values.
    private (int Type, uint Count, int Entry) Find(TiffTag tag)
    {
        for (var entry = start + sizeof(ushort); entry < _next; entry += EntryLength)
        {
            if (file.UInt16(entry) == (int)tag)
            {
                return (file.UInt16(entry + 2), file.UInt32(entry + 4), entry);
            }
        }

        return default;
    }

    // A field's numbers, or null when they run past the end of the file.
    private TiffNumbers? NumbersIn((int Type, uint Count, int Entry) field, int size)
    {
        var (at, length) = Place(field, size);
        return at + length <= file.Length ? new TiffNumbers(file, (int)at, size, (int)field.Count) : null;
    }

    // Values of up to four bytes are in the entry itself, and longer ones where it says.
    private (long Start, long Length) Place((int Type, uint Count, int Entry) field, int size)
    {
        var length = (long)size * field.Count;
        return (length <= 4 ? field.Entry + 8 : file.UInt32(field.Entry + 8), length);
    }
}
