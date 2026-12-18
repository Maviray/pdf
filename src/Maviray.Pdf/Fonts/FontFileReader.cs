namespace Maviray.Pdf.Fonts;

/// <summary>
/// Reads parts of a font file from a seekable stream, so a file's header and table directories can be read without
/// the rest of it (spec FC-02; P3.26 plan, ruling 7). Its callers check each range against <see cref="Length"/> first.
/// </summary>
internal sealed class FontFileReader
{
    private readonly Stream _stream;

    public FontFileReader(Stream stream)
    {
        _stream = stream;
        Length = stream.Length;
    }

    /// <summary>The file's length, in bytes.</summary>
    public long Length { get; }

    /// <summary>The <paramref name="count"/> bytes at <paramref name="offset"/>, which lie in the file.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The range lies outside the file, which its caller should have
    /// checked.</exception>
    public byte[] Read(long offset, int count)
    {
        if (offset < 0 || count < 0 || offset > Length - count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offset), offset, $"The {count} bytes at {offset} lie outside the file's {Length} bytes.");
        }

        var bytes = new byte[count];
        _stream.Position = offset;
        _stream.ReadExactly(bytes);
        return bytes;
    }
}
