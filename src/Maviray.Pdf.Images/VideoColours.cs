namespace Maviray.Pdf.Imaging;

/// <summary>
/// Rec. 601's luma and chroma as video has them, and a lossy WebP with it (spec WP-03): black is 16 and white 235, and chroma
/// goes from 16 to 240. A JPEG's go from 0 to 255. All in whole numbers, so that every platform gives the same.
/// </summary>
internal static class VideoColours
{
    private const int LumaRange = 219;
    private const int ChromaRange = 224;

    // The equations' factors, times 2 to the 20th. Those of chroma, which comes in sixteenths, times 2 to the 16th.
    private const int Shift = 20;
    private const int LumaFactor = 1_220_945; // 255 / 219
    private const int RedFromRed = 104_597; // 1.402 * 255 / 224
    private const int GreenFromBlue = 25_675; // 0.344136 * 255 / 224
    private const int GreenFromRed = 53_279; // 0.714136 * 255 / 224
    private const int BlueFromBlue = 132_201; // 1.772 * 255 / 224

    /// <summary>The luma from 0 to 255, to the nearest, a half up.</summary>
    public static byte Luma(byte sample) => (byte)Math.Clamp(((2 * 255 * (sample - 16)) + LumaRange) / (2 * LumaRange), 0, 255);

    /// <summary>The chroma from 0 to 255, around 128, to the nearest, a half up.</summary>
    public static byte Chroma(byte sample) =>
        (byte)Math.Clamp(((2 * 255 * (sample - 128)) + ((2 * 128 * ChromaRange) + ChromaRange)) / (2 * ChromaRange), 0, 255);

    /// <summary>The colour of a pixel.</summary>
    /// <param name="luma">Its luma.</param>
    /// <param name="blue">Its blue chroma, in sixteenths.</param>
    /// <param name="red">Its red chroma, in sixteenths.</param>
    public static (byte Red, byte Green, byte Blue) Rgb(int luma, int blue, int red)
    {
        var (y, u, v) = (LumaFactor * (luma - 16), blue - (16 * 128), red - (16 * 128));
        return (Sample(y + (RedFromRed * v)), Sample(y - (GreenFromBlue * u) - (GreenFromRed * v)), Sample(y + (BlueFromBlue * u)));
    }

    private static byte Sample(int value) => (byte)Math.Clamp((value + (1 << (Shift - 1))) >> Shift, 0, 255);
}
