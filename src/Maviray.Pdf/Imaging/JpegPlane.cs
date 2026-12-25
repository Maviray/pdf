namespace Maviray.Pdf.Imaging;

/// <summary>
/// A JPEG component's decoded samples, at its own resolution.
/// </summary>
/// <param name="Samples">Its rows, <paramref name="Stride"/> apart, padded to whole MCUs.</param>
/// <param name="Stride">The samples from one row to the next.</param>
/// <param name="Width">Its own samples in a row, without the padding.</param>
/// <param name="Height">Its own rows, without the padding.</param>
/// <param name="HorizontalStep">How many of the image's columns one of its samples covers.</param>
/// <param name="VerticalStep">How many of the image's rows one of its samples covers.</param>
internal sealed record JpegPlane(byte[] Samples, int Stride, int Width, int Height, int HorizontalStep, int VerticalStep);
