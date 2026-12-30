namespace Maviray.Pdf.Imaging;

/// <summary>
/// Fills <paramref name="samples"/> with a row of an image's luma or chroma, as a JPEG holds them: at full range, and the
/// chroma with a sample for each 2 by 2 pixels.
/// </summary>
/// <param name="component">0 for luma, 1 for blue chroma, 2 for red.</param>
/// <param name="row">The component's row, from 0 at the top.</param>
/// <param name="samples">The row: as wide as the image, or for chroma half of that, rounded up.</param>
internal delegate void PlaneRow(int component, int row, Span<byte> samples);
