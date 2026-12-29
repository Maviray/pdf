using Maviray.Pdf.Fluent.Nodes;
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

    /// <summary>
    /// A page of a TIFF file, read now, and otherwise as <c>Image</c> draws one: in its own size, resolution and turn, with
    /// its transparency and its colour profile. Pages with the same content are embedded once. It doesn't need
    /// <see cref="ImageFormats.Register"/>. <see cref="PageCount(byte[])"/> says how many pages there are.
    /// </summary>
    /// <param name="container">The container to fill.</param>
    /// <param name="data">The TIFF file.</param>
    /// <param name="page">The page's number, from 1.</param>
    /// <param name="fit">How it fills its space: <see cref="ImageFit.Width"/> unless set. <see cref="ImageFit.Contain"/>
    /// and <see cref="ImageFit.Stretch"/> take the height they are given, which in a column is what is left of the page,
    /// so give them a height with <c>Height</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fit"/> isn't one of the three, or the file has no page
    /// <paramref name="page"/>.</exception>
    /// <exception cref="NotSupportedException">The file isn't a TIFF, or it or the page is of a kind that
    /// <see cref="ImageFormats.Register"/> lists as refused, or the page takes more than 256 MiB decoded.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static void Tiff(this IContainer container, byte[] data, int page, ImageFit fit = ImageFit.Width)
    {
        var slot = ContainerSlot.Of(container);
        ArgumentNullException.ThrowIfNull(data);
        ContainerExtensions.CheckFit(fit);
        CheckSignature(data);
        slot.Set(new ImageNode(TiffImage.Read(data, page), fit));
    }

    /// <summary>
    /// A page of a TIFF file, read now, and otherwise as <c>Image</c> draws one: in its own size, resolution and turn, with
    /// its transparency and its colour profile. Pages with the same content are embedded once. It doesn't need
    /// <see cref="ImageFormats.Register"/>. <see cref="PageCount(string)"/> says how many pages there are.
    /// </summary>
    /// <remarks>
    /// Each call reads the whole file, and so does <see cref="PageCount(string)"/>. To draw many pages of a large one, read it
    /// once, and give its bytes to <see cref="PageCount(byte[])"/> and <see cref="Tiff(IContainer, byte[], int, ImageFit)"/>.
    /// </remarks>
    /// <param name="container">The container to fill.</param>
    /// <param name="path">The TIFF file's path.</param>
    /// <param name="page">The page's number, from 1.</param>
    /// <param name="fit">How it fills its space: <see cref="ImageFit.Width"/> unless set. <see cref="ImageFit.Contain"/>
    /// and <see cref="ImageFit.Stretch"/> take the height they are given, which in a column is what is left of the page,
    /// so give them a height with <c>Height</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="fit"/> isn't one of the three, or the file has no page
    /// <paramref name="page"/>.</exception>
    /// <exception cref="NotSupportedException">The file isn't a TIFF, or it or the page is of a kind that
    /// <see cref="ImageFormats.Register"/> lists as refused, or the page takes more than 256 MiB decoded.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    /// <exception cref="IOException">The file can't be read, for example because it doesn't exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be read.</exception>
    public static void Tiff(this IContainer container, string path, int page, ImageFit fit = ImageFit.Width)
    {
        var slot = ContainerSlot.Of(container);
        ArgumentNullException.ThrowIfNull(path);
        ContainerExtensions.CheckFit(fit);
        Tiff(slot, File.ReadAllBytes(path), page, fit);
    }

    private static void CheckSignature(byte[] file)
    {
        if (ImageFormat.Of(file) != ImageFormat.Tiff)
        {
            throw new NotSupportedException("The file isn't a TIFF.");
        }
    }
}
