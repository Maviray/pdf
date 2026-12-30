namespace Maviray.Pdf.Imaging;

/// <summary>
/// Decodes a WebP's lossless data a row at a time (spec WP-02; RFC 9649, section 3), so a picture of any size is read without
/// being held.
/// </summary>
internal sealed class Vp8lDecoder
{
    private static readonly string[] TransformNames = ["predictor", "colour", "green", "palette"];

    // The last that the data names, which is the first to undo, on top.
    private readonly Stack<Vp8lTransform> _transforms = new();
    private readonly Vp8lPixels _pixels;
    private readonly int _storedWidth;
    private int _y;

    /// <summary>Reads the transforms and the prefix codes.</summary>
    /// <param name="data">The data after its header: a lossy WebP's compressed alpha has none.</param>
    /// <param name="width">The picture's width in pixels, up to 16,384.</param>
    /// <param name="height">The picture's height in pixels, up to 16,384.</param>
    /// <exception cref="NotSupportedException">The prefix codes take more than 256 MiB.</exception>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public Vp8lDecoder(ReadOnlyMemory<byte> data, int width, int height)
    {
        var bits = new Vp8lBitReader(data);
        var given = 0;
        _storedWidth = width;
        while (bits.Read(1) != 0)
        {
            var kind = bits.Read(2);
            if ((given & (1 << kind)) != 0)
            {
                throw WebPFile.Damaged($"it has two {TransformNames[kind]} transforms");
            }

            given |= 1 << kind;
            Vp8lTransform transform = kind switch
            {
                0 => new Vp8lPredictorTransform(bits, _storedWidth, height),
                1 => new Vp8lColourTransform(bits, _storedWidth, height),
                2 => new Vp8lGreenTransform(_storedWidth),
                _ => new Vp8lPaletteTransform(bits, _storedWidth),
            };
            _transforms.Push(transform);
            _storedWidth = transform.StoredWidth;
        }

        _pixels = new Vp8lPixels(bits, _storedWidth, height, true);
    }

    /// <summary>
    /// Reads the next row from the top into <paramref name="row"/>, which is as wide as the picture: each pixel's alpha is in
    /// its highest byte, then red, green and blue.
    /// </summary>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public void ReadRow(Span<uint> row)
    {
        _pixels.ReadRow(row[.._storedWidth]);
        foreach (var transform in _transforms)
        {
            transform.Undo(row[..transform.Width], _y);
        }

        _y++;
    }
}
