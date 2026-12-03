namespace Maviray.Pdf.Imaging;

/// <summary>A PNG's <c>IHDR</c>: its size, bit depth, colour type (0, 2, 3, 4 or 6) and whether it is interlaced.</summary>
internal readonly record struct PngHeader(int Width, int Height, int BitDepth, int ColourType, bool Interlaced)
{
    /// <summary>Samples per pixel: 1, 3, 1, 2 and 4 for colour types 0, 2, 3, 4 and 6.</summary>
    public int Channels => ColourType switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 };

    /// <summary>Whether a channel is alpha: grey with alpha (4) and RGB with alpha (6).</summary>
    public bool HasAlpha => ColourType is 4 or 6;

    /// <summary>Bits per pixel, all its channels together.</summary>
    public int BitsPerPixel => Channels * BitDepth;

    /// <summary>Bytes per pixel, at least 1, as the filters count them.</summary>
    public int BytesPerPixel => Math.Max(1, BitsPerPixel / 8);

    /// <summary>The bytes of a row of <paramref name="width"/> pixels, without its filter byte, padded to the byte.</summary>
    public long RowBytes(int width) => (((long)width * BitsPerPixel) + 7) / 8;
}
