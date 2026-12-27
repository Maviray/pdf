namespace Maviray.Pdf.Imaging;

/// <summary>Fills <paramref name="colour"/> and <paramref name="alpha"/> with a row of an image, one sample in each element.</summary>
/// <param name="row">The row, from 0 at the top.</param>
/// <param name="colour">The row's colour samples, each pixel's together.</param>
/// <param name="alpha">The row's alphas, empty for an image without a mask.</param>
internal delegate void SampleRow(int row, Span<ushort> colour, Span<ushort> alpha);
