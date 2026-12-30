namespace Maviray.Pdf.Imaging;

/// <summary>The numbers of a TIFF's field, read from the file as they are asked for.</summary>
/// <param name="file">The file.</param>
/// <param name="start">Where the first is. All of them lie inside the file.</param>
/// <param name="size">The bytes of each: 1, 2 or 4.</param>
/// <param name="count">How many there are, at least one.</param>
internal readonly struct TiffNumbers(TiffBytes file, int start, int size, int count)
{
    public int Count => count;

    public long this[int index] => file.Number(start + (index * size), size);
}
