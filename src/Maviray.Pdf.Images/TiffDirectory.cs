namespace Maviray.Pdf.Imaging;

/// <summary>
/// One of a TIFF's directories: its fields by their tags, of which the first counts where one is repeated (P4.13 plan, ruling
/// 3). A field's values are looked at only when they are asked for, so a wrong one that nobody needs does no harm.
/// </summary>
internal sealed class TiffDirectory
{
    // The field types of TIFF 6.0 that are read.
    private const int Byte = 1;
    private const int Short = 3;
    private const int Long = 4;
    private const int Rational = 5;
    private const int Undefined = 7;

    private const int EntryLength = 12;

    private readonly TiffBytes _file;
    private readonly Dictionary<int, (int Type, uint Count, int Entry)> _fields;

    /// <summary>Reads the directory of <paramref name="count"/> fields whose first entry is at <paramref name="start"/>.</summary>
    /// <param name="file">The file, which holds every entry.</param>
    /// <param name="start">Where the first entry is.</param>
    /// <param name="count">The number of entries.</param>
    public TiffDirectory(TiffBytes file, int start, int count)
    {
        _file = file;
        _fields = new Dictionary<int, (int, uint, int)>(count);
        for (var entry = start; entry < start + (count * EntryLength); entry += EntryLength)
        {
            _fields.TryAdd(file.UInt16(entry), (file.UInt16(entry + 2), file.UInt32(entry + 4), entry));
        }
    }

    /// <summary>The bytes that a directory of <paramref name="count"/> fields takes, with the offset of the next.</summary>
    public static int Length(int count) => 2 + (count * EntryLength) + 4;

    /// <summary>The numbers of a field, or null when the directory doesn't have it, or it has no values.</summary>
    /// <exception cref="InvalidDataException">The field isn't one of numbers, or runs past the end of the file.</exception>
    public TiffNumbers? Numbers(TiffTag tag)
    {
        if (!_fields.TryGetValue((int)tag, out var field) || field.Count == 0)
        {
            return null;
        }

        var size = field.Type switch { Byte => 1, Short => 2, Long => 4, _ => throw TiffPages.Damaged($"its {tag} has type {field.Type}") };
        var (start, length) = Place(field, size);
        return start + length <= _file.Length
            ? new TiffNumbers(_file, (int)start, size, (int)field.Count)
            : throw TiffPages.Damaged($"its {tag} runs past the end of the file");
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
        try
        {
            return Number(tag, missing);
        }
        catch (InvalidDataException)
        {
            return missing;
        }
    }

    /// <summary>A field's first fraction, or null when the directory doesn't have one that means something.</summary>
    public double? Fraction(TiffTag tag)
    {
        if (!_fields.TryGetValue((int)tag, out var field) || field is not { Type: Rational, Count: > 0 })
        {
            return null;
        }

        var (start, _) = Place(field, 8);
        return start + 8 <= _file.Length && _file.UInt32((int)start + 4) is > 0 and var denominator
            ? (double)_file.UInt32((int)start) / denominator
            : null;
    }

    /// <summary>Where a field of bytes is, which may be past the end of the file, or null when the directory has none.</summary>
    public (long Start, long Length)? Bytes(TiffTag tag) =>
        _fields.TryGetValue((int)tag, out var field) && field is { Type: Byte or Undefined, Count: > 0 } ? Place(field, 1) : null;

    // Values of up to four bytes are in the entry itself, and longer ones where it says.
    private (long Start, long Length) Place((int Type, uint Count, int Entry) field, int size)
    {
        var length = (long)size * field.Count;
        return (length <= 4 ? field.Entry + 8 : _file.UInt32(field.Entry + 8), length);
    }
}
