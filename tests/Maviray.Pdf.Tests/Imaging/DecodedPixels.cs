using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>A decoded image's pixels, to compare with another reader's.</summary>
internal static class DecodedPixels
{
    /// <summary>
    /// The image as four bytes a pixel: the colours at 8 bits, a palette's in place of its indices, and the alpha, 255 without
    /// a mask.
    /// </summary>
    public static byte[] Rgba(DecodedImage image)
    {
        var (layout, samples) = (image.Layout, image.Samples());
        var channels = layout.Expanded.Channels;
        var pixels = new byte[4 * layout.Width * layout.Height];
        var colours = new ushort[channels * layout.Width];
        var alphas = new ushort[layout.MaskBits == 0 ? 0 : layout.Width];
        for (var y = 0; y < layout.Height; y++)
        {
            samples.CopyRow(y, colours, alphas);
            for (var x = 0; x < layout.Width; x++)
            {
                var pixel = pixels.AsSpan(4 * ((y * layout.Width) + x), 4);
                for (var channel = 0; channel < 3; channel++)
                {
                    pixel[channel] = (byte)colours[(channels * x) + (channels == 1 ? 0 : channel)];
                }

                pixel[3] = alphas.Length == 0 ? (byte)255 : (byte)alphas[x];
            }
        }

        return pixels;
    }
}
