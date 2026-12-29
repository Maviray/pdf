namespace Maviray.Pdf.Imaging;

/// <summary>
/// The alphas of a lossy WebP, from its <c>ALPH</c> chunk (spec WP-03; RFC 9649, section 2.7.1.2), a row at a time. The bits
/// for the preprocessing, which only a preview would undo, and those without a use yet are ignored, as the format has it.
/// </summary>
internal sealed class WebPAlpha
{
    private readonly byte[] _above;
    private readonly Filter _filter;

    // One of the two has the values: lossless image data, in its green, or what is left of them stored as they are.
    private readonly Vp8lDecoder? _compressed;
    private readonly uint[] _pixels;
    private ReadOnlyMemory<byte> _stored;
    private bool _isFirstRow = true;

    /// <param name="chunk">The chunk's data, with at least its first byte.</param>
    /// <param name="width">The alphas in a row, as many as the image has pixels.</param>
    /// <param name="height">The rows.</param>
    /// <exception cref="InvalidDataException">The alphas are damaged.</exception>
    public WebPAlpha(ReadOnlyMemory<byte> chunk, int width, int height)
    {
        var header = chunk.Span[0];
        _above = new byte[width];
        _filter = (Filter)((header >> 2) & 3);
        _stored = chunk[1..];
        _pixels = [];
        switch (header & 3)
        {
            case 0:
                break;
            case 1:
                _compressed = new Vp8lDecoder(_stored, width, height);
                _pixels = new uint[width];
                break;
            case var compression:
                throw WebPFile.Damaged($"its alpha has compression {compression}, not 0 or 1");
        }
    }

    // What was subtracted from each alpha: nothing, the one to its left, the one above it, or a gradient of both.
    private enum Filter
    {
        None,
        Horizontal,
        Vertical,
        Gradient,
    }

    /// <summary>Reads the next row, as long as the image is wide.</summary>
    /// <exception cref="InvalidDataException">The alphas are damaged.</exception>
    public void ReadRow(Span<byte> alphas)
    {
        ReadValues(alphas);
        Unfilter(alphas);
        alphas.CopyTo(_above);
        _isFirstRow = false;
    }

    private void ReadValues(Span<byte> values)
    {
        if (_compressed is not null)
        {
            _compressed.ReadRow(_pixels);
            for (var x = 0; x < values.Length; x++)
            {
                values[x] = (byte)(_pixels[x] >> 8);
            }

            return;
        }

        if (_stored.Length < values.Length)
        {
            throw WebPFile.EndsEarly();
        }

        _stored.Span[..values.Length].CopyTo(values);
        _stored = _stored[values.Length..];
    }

    // The first row has none above it, so it goes by its left, and the first column by what is above it. The first of all is
    // as it is.
    private void Unfilter(Span<byte> alphas)
    {
        var above = _above;
        var filter = _isFirstRow && _filter != Filter.None ? Filter.Horizontal : _filter;
        if (filter == Filter.None)
        {
            return;
        }

        if (!_isFirstRow)
        {
            alphas[0] += above[0];
        }

        for (var x = 1; x < alphas.Length; x++)
        {
            alphas[x] += filter switch
            {
                Filter.Horizontal => alphas[x - 1],
                Filter.Vertical => above[x],
                _ => (byte)Math.Clamp(alphas[x - 1] + above[x] - above[x - 1], 0, 255),
            };
        }
    }
}
