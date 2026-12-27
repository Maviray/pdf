namespace Maviray.Pdf.Imaging;

/// <summary>
/// A decoded JPEG: each component's samples at its own resolution, given as the image's rows, upsampled and with their
/// colours converted (spec JD-02 and JD-03). The whole image is never held twice.
/// </summary>
internal sealed class JpegSamples
{
    // The conversion's factors, 1.402, 0.344136, 0.714136 and 1.772, with 16 fractional bits (JFIF 1.02).
    private const int RedOfCr = 91_881;
    private const int GreenOfCb = 22_554;
    private const int GreenOfCr = 46_802;
    private const int BlueOfCb = 116_130;

    private readonly IReadOnlyList<JpegPlane> _planes;

    public JpegSamples(int width, int height, JpegColours colours, IReadOnlyList<JpegPlane> planes)
    {
        ArgumentNullException.ThrowIfNull(planes);
        Width = width;
        Height = height;
        Colours = colours;
        _planes = planes;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>What the file's components hold.</summary>
    public JpegColours Colours { get; }

    /// <summary>The samples of a pixel: 1 for grey, 3 for RGB, 4 for CMYK as Adobe stores it, inverted.</summary>
    public int Channels => _planes.Count;

    /// <summary>
    /// The sampling factors for Y, with Cb and Cr at 1 by 1 (spec JE-01): along each axis the larger of the two planes'
    /// steps, and at most 2. That keeps the chroma as fine as the file has it when both planes have the same steps, as in
    /// nearly every file. Otherwise the finer plane becomes as coarse as the other one along that axis. 1 by 1 for samples
    /// that weren't Y, Cb and Cr.
    /// </summary>
    public (int Horizontal, int Vertical) LumaFactors => Colours != JpegColours.YCbCr
        ? (1, 1)
        : (Math.Min(Math.Max(_planes[1].HorizontalStep, _planes[2].HorizontalStep), 2),
            Math.Min(Math.Max(_planes[1].VerticalStep, _planes[2].VerticalStep), 2));

    /// <summary>Writes a row of the image, each pixel's samples together, <see cref="Width"/> pixels.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="row"/> isn't a row of the image.</exception>
    /// <exception cref="ArgumentException"><paramref name="samples"/> doesn't hold exactly a row.</exception>
    public void CopyRow(int row, Span<byte> samples)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Height);
        if (samples.Length != Width * Channels)
        {
            throw new ArgumentException($"A row is {Width * Channels} samples, not {samples.Length}.", nameof(samples));
        }

        for (var channel = 0; channel < Channels; channel++)
        {
            CopyPlane(_planes[channel], row, samples[channel..], Channels);
        }

        if (Colours != JpegColours.AsStored)
        {
            Convert(samples, Channels, inverted: Colours == JpegColours.Ycck);
        }
    }

    private static void CopyPlane(JpegPlane plane, int row, Span<byte> samples, int channels)
    {
        var (near, next) = Nearest(row, plane.VerticalStep, plane.Height);
        var nearRow = plane.Samples.AsSpan(near * plane.Stride, plane.Width);
        if (plane.HorizontalStep == 1 && next == near)
        {
            for (var (x, at) = (0, 0); at < samples.Length; x++, at += channels)
            {
                samples[at] = nearRow[x];
            }

            return;
        }

        // Of sixteen parts, the nearest sample has 9, those beside it along one axis 3 each, and the one along both 1.
        var nextRow = plane.Samples.AsSpan(next * plane.Stride, plane.Width);
        for (var (x, at) = (0, 0); at < samples.Length; x++, at += channels)
        {
            var (own, beside) = Nearest(x, plane.HorizontalStep, plane.Width);
            var sum = (3 * ((3 * nearRow[own]) + nextRow[own])) + (3 * nearRow[beside]) + nextRow[beside];
            samples[at] = (byte)((sum + 8) >> 4);
        }
    }

    // The samples along an axis that a place in the image takes 3 parts and 1 part of. With a step of 2 each covers two
    // places, and the second is the one on the place's own side, or the first itself at the component's edge. With any
    // other step both are the one that covers the place.
    private static (int Near, int Next) Nearest(int place, int step, int size)
    {
        if (step != 2)
        {
            var only = step == 1 ? place : place / step;
            return (only, only);
        }

        var near = place >> 1;
        return (near, Math.Clamp((place & 1) == 0 ? near - 1 : near + 1, 0, size - 1));
    }

    // Y, Cb and Cr to R, G and B, or to what is left of 255, the C, M and Y that Adobe stores (JD-02).
    private static void Convert(Span<byte> samples, int channels, bool inverted)
    {
        var inversion = inverted ? 0xFF : 0;
        for (var at = 0; at < samples.Length; at += channels)
        {
            var pixel = samples.Slice(at, 3);
            var (y, cb, cr) = ((pixel[0] << 16) + (1 << 15), pixel[1] - 128, pixel[2] - 128);
            pixel[0] = (byte)(Sample(y + (RedOfCr * cr)) ^ inversion);
            pixel[1] = (byte)(Sample(y - (GreenOfCb * cb) - (GreenOfCr * cr)) ^ inversion);
            pixel[2] = (byte)(Sample(y + (BlueOfCb * cb)) ^ inversion);
        }
    }

    private static int Sample(int value) => Math.Clamp(value >> 16, 0, 255);
}
