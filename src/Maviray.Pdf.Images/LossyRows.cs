namespace Maviray.Pdf.Imaging;

/// <summary>
/// The rows of a lossy WebP's canvas, from the top (spec WP-03), as luma and chroma, as RGB, or as alphas. The frame's edge
/// pixels are repeated around it at alpha 0, so that a JPEG and a scaled picture keep its edge as it is.
/// </summary>
/// <param name="file">The file, whose image is lossy.</param>
internal sealed class LossyRows(WebPFile file)
{
    private readonly Vp8Decoder _picture = new(file.Image.Data);
    private readonly WebPAlpha? _alpha = file.Image.HasAlpha ? new(file.Image.Alpha, file.Image.Width, file.Image.Height) : null;

    /// <summary>
    /// A row of a JPEG's luma or chroma, from 0 to 255, whose chroma is half the canvas's size, rounded up. The rows are asked
    /// for as <see cref="JpegEncoder"/> does it.
    /// </summary>
    /// <param name="component">0 for luma, 1 for blue chroma and 2 for red.</param>
    /// <param name="row">The row, from 0 at the top.</param>
    /// <param name="samples">Takes the row.</param>
    public void CopyPlane(int component, int row, Span<byte> samples)
    {
        // A frame's place is even, so its chroma's place is half of it.
        if (component == 0)
        {
            var luma = _picture.Luma(Held(row - file.Y, _picture.Height));
            for (var x = 0; x < samples.Length; x++)
            {
                samples[x] = VideoColours.Luma(luma[Held(x - file.X, luma.Length)]);
            }

            return;
        }

        var chroma = _picture.Chroma(component - 1, Held(row - (file.Y / 2), Half(_picture.Height)));
        for (var x = 0; x < samples.Length; x++)
        {
            samples[x] = VideoColours.Chroma(chroma[Held(x - (file.X / 2), chroma.Length)]);
        }
    }

    /// <summary>
    /// A row of RGB. Each pixel takes its chroma from the four nearest, by 9, 3, 3 and 1 sixteenths, as a JPEG's readers
    /// commonly do.
    /// </summary>
    /// <param name="row">The row, from 0 at the top.</param>
    /// <param name="samples">Takes the row.</param>
    public void CopyRgb(int row, Span<byte> samples)
    {
        var y = Held(row - file.Y, _picture.Height);
        var (near, far) = Nearest(y, Half(_picture.Height));

        // The lower one first, as reading on moves the rows already given.
        _picture.Chroma(0, Math.Max(near, far));
        var nearBlue = _picture.Chroma(0, near);
        var nearRed = _picture.Chroma(1, near);
        var farBlue = _picture.Chroma(0, far);
        var farRed = _picture.Chroma(1, far);
        var luma = _picture.Luma(y);
        for (var x = 0; x < _picture.Width; x++)
        {
            var (at, beside) = Nearest(x, nearBlue.Length);
            var (red, green, blue) = VideoColours.Rgb(
                luma[x],
                (9 * nearBlue[at]) + (3 * nearBlue[beside]) + (3 * farBlue[at]) + farBlue[beside],
                (9 * nearRed[at]) + (3 * nearRed[beside]) + (3 * farRed[at]) + farRed[beside]);
            var pixel = samples.Slice(3 * (file.X + x), 3);
            (pixel[0], pixel[1], pixel[2]) = (red, green, blue);
        }

        // The pixels before the frame and after it, as its first and its last.
        var (start, end) = (3 * file.X, 3 * (file.X + _picture.Width));
        for (var at = 0; at < start; at += 3)
        {
            samples.Slice(start, 3).CopyTo(samples[at..]);
        }

        for (var at = end; at < samples.Length; at += 3)
        {
            samples.Slice(end - 3, 3).CopyTo(samples[at..]);
        }
    }

    /// <summary>A row of alphas. Each is asked for once, from the top.</summary>
    /// <param name="row">The row, from 0 at the top.</param>
    /// <param name="alphas">Takes the row.</param>
    /// <exception cref="InvalidDataException">The alphas are damaged.</exception>
    public void CopyAlphas(int row, Span<byte> alphas)
    {
        alphas.Clear();
        if (row < file.Y || row >= file.Y + _picture.Height)
        {
            return;
        }

        var frame = alphas.Slice(file.X, _picture.Width);
        if (_alpha is null)
        {
            frame.Fill(byte.MaxValue);
        }
        else
        {
            _alpha.ReadRow(frame);
        }
    }

    // The chroma that a pixel lies on, along one axis, and the one that it lies next to, or the same at an edge.
    private static (int Near, int Far) Nearest(int pixel, int count)
    {
        var near = pixel / 2;
        return (near, Held((pixel & 1) == 0 ? near - 1 : near + 1, count));
    }

    private static int Held(int place, int count) => Math.Clamp(place, 0, count - 1);

    private static int Half(int size) => (size + 1) / 2;
}
