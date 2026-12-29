using Maviray.Pdf.Imaging;

namespace Maviray.Pdf;

/// <summary>The pages of TIFF files, which often hold several, as scanned documents do.</summary>
public static class TiffFile
{
    /// <summary>
    /// How many pages a TIFF file has. Previews and masks, which some programs add to a picture, aren't counted. No page is
    /// read, so one of a kind that the library doesn't read is counted too.
    /// </summary>
    /// <param name="data">The TIFF file.</param>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file isn't a TIFF, or is a BigTIFF.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static int PageCount(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        CheckSignature(data);
        return TiffPages.Read(data).Count;
    }

    /// <summary>
    /// How many pages a TIFF file has. Previews and masks, which some programs add to a picture, aren't counted. No page is
    /// read, so one of a kind that the library doesn't read is counted too.
    /// </summary>
    /// <param name="path">The TIFF file's path.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file isn't a TIFF, or is a BigTIFF.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    /// <exception cref="IOException">The file can't be read, for example because it doesn't exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be read.</exception>
    public static int PageCount(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return PageCount(File.ReadAllBytes(path));
    }

    private static void CheckSignature(byte[] file)
    {
        if (ImageFormat.Of(file) != ImageFormat.Tiff)
        {
            throw new NotSupportedException("The file isn't a TIFF.");
        }
    }
}
