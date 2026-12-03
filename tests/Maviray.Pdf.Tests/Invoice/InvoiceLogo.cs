using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Invoice;

/// <summary>
/// The driving invoice's logo (spec IM-11), made for the tests and no one's mark: 192 × 64 pixels, RGBA at 8 bits. An
/// opaque teal disc, then three dark grey bars at alpha 255, 170 and 85. Every other pixel is transparent over magenta,
/// so a lost soft mask shows (P2.14 plan, ruling 2).
/// </summary>
internal static class InvoiceLogo
{
    public const int Width = 192;

    public const int Height = 64;

    private static readonly Lazy<byte[]> Built = new(Build);

    /// <summary>The logo as a PNG, built once; each call returns a copy.</summary>
    public static byte[] Png() => [.. Built.Value];

    /// <summary>The logo's pixel at (<paramref name="x"/>, <paramref name="y"/>), from its top left.</summary>
    public static (byte R, byte G, byte B, byte A) Pixel(int x, int y)
    {
        var (dx, dy) = (x - 31.5, y - 31.5);
        if ((dx * dx) + (dy * dy) <= 30 * 30)
        {
            return (0, 128, 128, 255);
        }

        var alpha = x is >= 72 and < 188 ? y switch
        {
            >= 8 and < 20 => 255,
            >= 26 and < 38 => 170,
            >= 44 and < 56 => 85,
            _ => 0,
        } : 0;
        return alpha > 0 ? ((byte)64, (byte)64, (byte)64, (byte)alpha) : ((byte)255, (byte)0, (byte)255, (byte)0);
    }

    private static byte[] Build()
    {
        var samples = new ushort[Width * Height * 4];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var (r, g, b, a) = Pixel(x, y);
                var at = ((y * Width) + x) * 4;
                (samples[at], samples[at + 1], samples[at + 2], samples[at + 3]) = (r, g, b, a);
            }
        }

        return new TestPngBuilder(Width, Height, 6, 8).Pixels(samples).Build();
    }
}
