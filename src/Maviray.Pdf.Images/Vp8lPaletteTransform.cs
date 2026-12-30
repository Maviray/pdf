namespace Maviray.Pdf.Imaging;

/// <summary>
/// Puts a palette's colours in place of their indices, which are in green: up to eight in one pixel, where the palette is small
/// (RFC 9649, section 3.5.4). An index past the palette gives transparent black.
/// </summary>
internal sealed class Vp8lPaletteTransform : Vp8lTransform
{
    private readonly uint[] _colours = new uint[256];

    // A pixel holds 2 to this power indices, each of 8 bits divided by their number.
    private readonly int _indexBits;
    private readonly int _shareBits;

    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public Vp8lPaletteTransform(Vp8lBitReader bits, int width)
        : base(width)
    {
        // Each colour is stored as what it adds to the one before.
        var count = bits.Read(8) + 1;
        var stored = Vp8lPixels.ReadAll(bits, count, 1, pixel => pixel);
        var colour = 0u;
        for (var i = 0; i < count; i++)
        {
            colour = Add(colour, stored[i]);
            _colours[i] = colour;
        }

        _shareBits = count switch
        {
            <= 2 => 3,
            <= 4 => 2,
            <= 16 => 1,
            _ => 0,
        };
        _indexBits = 8 >> _shareBits;
    }

    public override int StoredWidth => Blocks(Width, _shareBits);

    public override void Undo(Span<uint> row, int y)
    {
        // From the last to the first, since the row is wider than what it is made from.
        var (share, mask) = ((1 << _shareBits) - 1, (1u << _indexBits) - 1);
        for (var x = row.Length - 1; x >= 0; x--)
        {
            row[x] = _colours[(row[x >> _shareBits] >> (8 + ((x & share) * _indexBits))) & mask];
        }
    }
}
