namespace Maviray.Pdf.Imaging;

/// <summary>What a TIFF's image is made of, once its page has been read and checked.</summary>
/// <param name="Page">What the page's directory says.</param>
/// <param name="Segments">The bytes of its strips or tiles, as they are stored, with the first bit of each byte as its
/// highest.</param>
/// <param name="Pixels">What gives their pixels.</param>
/// <param name="Layout">How the page is written: with a mask only where a pixel is transparent.</param>
/// <param name="Digest">What tells it apart from other pages.</param>
/// <param name="PagesLeftOut">The file's pages that aren't drawn, or 0.</param>
/// <param name="FileDigest">What tells its file apart, where pages are left out, or its own digest.</param>
internal sealed record TiffSource(
    TiffPage Page,
    ReadOnlyMemory<byte>[] Segments,
    TiffPixels Pixels,
    SampleLayout Layout,
    string Digest,
    int PagesLeftOut,
    string FileDigest);
