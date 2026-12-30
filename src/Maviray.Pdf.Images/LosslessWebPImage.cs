namespace Maviray.Pdf.Imaging;

/// <summary>A lossless WebP, or an animation whose first frame is lossless (spec WP-02), written without loss.</summary>
internal sealed class LosslessWebPImage(string digest, WebPFile file, SampleLayout layout) : WebPImage(digest, file, layout)
{
    /// <summary>
    /// The canvas's colours and alphas, which are 0 where the frame doesn't cover it. A transparent pixel has the colour of the
    /// visible one nearest to it (IF-03).
    /// </summary>
    public override (byte[] Colour, byte[]? Mask) Decode()
    {
        var colour = new byte[3 * PixelWidth * PixelHeight];
        var mask = HasSoftMask ? new byte[PixelWidth * PixelHeight] : null;
        var decoder = DecoderOf(File);
        var row = new uint[File.Image.Width];
        for (var y = 0; y < File.Image.Height; y++)
        {
            decoder.ReadRow(row);
            var start = ((File.Y + y) * PixelWidth) + File.X;
            var colours = colour.AsSpan(3 * start, 3 * row.Length);
            for (var x = 0; x < row.Length; x++)
            {
                var pixel = row[x];
                colours[3 * x] = (byte)(pixel >> 16);
                colours[(3 * x) + 1] = (byte)(pixel >> 8);
                colours[(3 * x) + 2] = (byte)pixel;
            }

            if (mask is not null)
            {
                var alphas = mask.AsSpan(start, row.Length);
                for (var x = 0; x < row.Length; x++)
                {
                    alphas[x] = (byte)(row[x] >> 24);
                }
            }
        }

        if (mask is not null)
        {
            HiddenColours.Spread(mask, PixelWidth, colour);
        }

        return (colour, mask);
    }

    /// <summary>Decodes every pixel of <paramref name="file"/>, a row at a time, and tells whether all are opaque.</summary>
    /// <exception cref="InvalidDataException">The image is damaged.</exception>
    public static bool IsOpaque(WebPFile file)
    {
        var decoder = DecoderOf(file);
        var row = new uint[file.Image.Width];
        var all = uint.MaxValue;
        for (var y = 0; y < file.Image.Height; y++)
        {
            decoder.ReadRow(row);
            foreach (var pixel in row)
            {
                all &= pixel;
            }
        }

        return all >> 24 == byte.MaxValue;
    }

    private static Vp8lDecoder DecoderOf(WebPFile file) => new(file.Image.Data, file.Image.Width, file.Image.Height);
}
