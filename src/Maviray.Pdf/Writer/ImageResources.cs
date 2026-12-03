using System.Globalization;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Writer;

/// <summary>
/// The images of one document (spec IM-07). An image gets its resource name (<c>/Im1</c>, <c>/Im2</c>, …) and its object
/// the first time a page draws it, and is written then, so the writer keeps only its reference. Images are told apart by
/// their files' digests, so one file is one XObject however many calls, pages and fits draw it.
/// </summary>
internal sealed class ImageResources
{
    private readonly PdfFileWriter _file;
    private readonly Dictionary<string, (PdfName Name, PdfReference Reference)> _images = new(StringComparer.Ordinal);

    public ImageResources(PdfFileWriter file)
    {
        ArgumentNullException.ThrowIfNull(file);
        _file = file;
    }

    /// <summary>The name and object of <paramref name="image"/>'s XObject, which is written on its first use.</summary>
    public (PdfName Name, PdfReference Reference) Use(RasterImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (!_images.TryGetValue(image.Digest, out var entry))
        {
            entry = (new PdfName(string.Create(CultureInfo.InvariantCulture, $"Im{_images.Count + 1}")), _file.Reserve());
            _images.Add(image.Digest, entry);
            image.Write(_file, entry.Reference);
        }

        return entry;
    }
}
