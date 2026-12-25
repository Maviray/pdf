namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// An image as <see cref="Pillow.ReadRaw"/> gives it: Pillow's mode, <c>L</c>, <c>RGB</c> or <c>CMYK</c>, its size, and its
/// samples of 8 bits, row by row, each pixel's channels together.
/// </summary>
internal sealed record RawImage(string Mode, int Width, int Height, byte[] Samples);
