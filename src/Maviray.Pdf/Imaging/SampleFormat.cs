namespace Maviray.Pdf.Imaging;

/// <summary>How an image's samples are held: each pixel's colours together, and its alpha, if any, in a mask of its own.</summary>
/// <param name="Channels">The samples of a pixel's colour: 1 for grey, 3 for RGB, 4 for CMYK.</param>
/// <param name="ColourBytes">The bytes of a colour sample: 1, or 2 big-endian.</param>
/// <param name="MaskBytes">The bytes of a mask's sample: 1, 2 big-endian, or 0 without a mask.</param>
internal readonly record struct SampleFormat(int Channels, int ColourBytes, int MaskBytes)
{
    /// <summary>The bytes that an image's samples and mask take.</summary>
    public long Size(int width, int height) => (long)width * height * ((Channels * ColourBytes) + MaskBytes);
}
