namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// An image as <see cref="Pillow.ReadRaw"/>, <see cref="Pillow.ReadRgba"/>, <see cref="Pillow.ReadPage"/>,
/// <see cref="Pillow.AreaAverage"/> and <see cref="Pillow.Reduce"/> give it: its mode, its size, and its samples, row by row,
/// each pixel's channels together. The mode is Pillow's, <c>L</c>, <c>LA</c>, <c>RGB</c>, <c>RGBA</c> or <c>CMYK</c>, with
/// samples of 8 bits, or <c>L;16</c>, with samples of 16, high byte first.
/// </summary>
internal sealed record RawImage(string Mode, int Width, int Height, byte[] Samples);
