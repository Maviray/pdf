using System.Globalization;

namespace Maviray.Pdf.Fonts;

/// <summary>
/// Reads parts of a font file from a seekable stream, so a file's header and table directories can be read without
/// the rest of it (spec FC-02; P3.26 plan, ruling 7). Its callers check each range against <see cref="Length"/> first.
/// </summary>
internal sealed class FontFileReader
{
    /// <summary>
    /// What each face of a collection costs the allowance besides its reads, so that a file lists no more faces than
    /// its size allows (the P3.26 review's finding).
    /// </summary>
    public const int FaceCost = 1_024;

    private readonly Stream _stream;
    private readonly long _allowance;
    private long _spent;

    public FontFileReader(Stream stream)
        : this(stream, long.MaxValue)
    {
    }

    /// <summary>
    /// A reader that may read <paramref name="allowance"/> bytes in all, as listing a file's faces may (P3.26 plan,
    /// ruling 7). Each read spends its length first, and each face of a collection <see cref="FaceCost"/>.
    /// </summary>
    public FontFileReader(Stream stream, long allowance)
    {
        _stream = stream;
        _allowance = allowance;
        Length = stream.Length;
    }

    /// <summary>The file's length, in bytes.</summary>
    public long Length { get; }

    /// <summary>Whether a read has run past the allowance, so that its exception is no part's damage.</summary>
    public bool Exhausted { get; private set; }

    /// <summary>The <paramref name="count"/> bytes at <paramref name="offset"/>, which lie in the file.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The range lies outside the file, which its caller should have
    /// checked.</exception>
    /// <exception cref="InvalidDataException">The read runs past the allowance.</exception>
    public byte[] Read(long offset, int count)
    {
        if (offset < 0 || count < 0 || offset > Length - count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offset), offset, $"The {count} bytes at {offset} lie outside the file's {Length} bytes.");
        }

        Spend(count);
        var bytes = new byte[count];
        _stream.Position = offset;
        _stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>Spends <paramref name="count"/> bytes of the allowance.</summary>
    /// <exception cref="InvalidDataException">The allowance runs out.</exception>
    public void Spend(long count)
    {
        _spent += count;
        if (_spent > _allowance)
        {
            Exhausted = true;
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Listing the faces reads more than {_allowance:N0} bytes from a file of {Length:N0}, counting {FaceCost:N0} for each face, so the file lists more faces, or repeats more parts, than its size holds."));
        }
    }
}
