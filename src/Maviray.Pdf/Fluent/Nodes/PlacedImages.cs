using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// The images a document places, for the PDF/A check (spec IM-08): one per distinct file, by its digest, the first one
/// placed. A page component that places an image on every page composes it again in every pass, and the document holds it
/// once (NFR-05; P2.15 review).
/// </summary>
internal sealed class PlacedImages
{
    private readonly HashSet<string> _digests = new(StringComparer.Ordinal);
    private readonly List<RasterImage> _images = [];

    /// <summary>The distinct images, in the order they were first placed.</summary>
    public IReadOnlyList<RasterImage> Images => _images;

    /// <summary>Adds <paramref name="image"/>, unless an image of the same file is already here.</summary>
    public void Add(RasterImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (_digests.Add(image.Digest))
        {
            _images.Add(image);
        }
    }
}
