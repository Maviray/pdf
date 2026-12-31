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

    /// <summary>
    /// A file's pixels as the library writes them: under an alpha of 0, the colours of the nearest visible pixel (IM-13).
    /// </summary>
    /// <param name="pixels">The pixels, each one's samples together: its colours, and then its alpha if it has one.</param>
    /// <param name="alphas">The alphas.</param>
    /// <param name="width">The image's width in pixels.</param>
    /// <param name="channels">The number of a pixel's colours.</param>
    public static ushort[][] WithHiddenColours(ushort[][] pixels, IEnumerable<ushort> alphas, int width, int channels)
    {
        ushort[][] written = [.. pixels];
        HiddenColours.Spread(
            [.. alphas.Select(alpha => alpha == 0 ? (byte)0 : (byte)1)],
            1,
            width,
            (from, to) => written[to] = [.. written[from][..channels], .. written[to][channels..]]);
        return written;
    }

    /// <summary>
    /// Another reader's pixels as the library writes them: under an alpha of 0, the colour of the nearest visible pixel.
    /// </summary>
    /// <param name="pixels">The pixels, each one's colours and then its alpha, a byte each.</param>
    /// <param name="width">The image's width in pixels.</param>
    /// <param name="channels">The number of a pixel's colours.</param>
    public static byte[] WithHiddenColours(byte[] pixels, int width, int channels)
    {
        var (size, written) = (channels + 1, (byte[])pixels.Clone());
        byte[] alphas = [.. Enumerable.Range(0, pixels.Length / size).Select(i => pixels[(size * i) + channels])];
        HiddenColours.Spread(
            alphas, 1, width, (from, to) => written.AsSpan(size * from, channels).CopyTo(written.AsSpan(size * to)));
        return written;
    }
}
