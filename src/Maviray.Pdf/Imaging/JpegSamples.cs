namespace Maviray.Pdf.Imaging;

/// <summary>
/// A decoded JPEG: each component's samples at its own resolution, given as the image's rows. The whole image is never
/// held twice.
/// </summary>
internal sealed class JpegSamples
{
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

    /// <summary>The samples of a pixel: 1 for grey, 3 for RGB, 4 for CMYK.</summary>
    public int Channels => _planes.Count;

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

        for (var channel = 0; channel < _planes.Count; channel++)
        {
            var plane = _planes[channel];
            var stored = plane.Samples.AsSpan(row / plane.VerticalStep * plane.Stride, plane.Width);
            for (var x = 0; x < Width; x++)
            {
                samples[(x * _planes.Count) + channel] = stored[x / plane.HorizontalStep];
            }
        }
    }
}
