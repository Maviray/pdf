namespace Maviray.Pdf.Imaging;

/// <summary>
/// Adds to red a part of green, and to blue a part of green and one of red, by the settings of each block (RFC 9649, section
/// 3.5.2).
/// </summary>
internal sealed class Vp8lColourTransform : Vp8lTransform
{
    // For each block, from the lowest byte, how much of green is in red, of green in blue and of red in blue.
    private readonly uint[] _parts;
    private readonly int _blockBits;

    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public Vp8lColourTransform(Vp8lBitReader bits, int width, int height)
        : base(width)
    {
        _blockBits = 2 + bits.Read(3);
        _parts = Vp8lPixels.ReadAll(bits, Blocks(width, _blockBits), Blocks(height, _blockBits), pixel => pixel);
    }

    public override void Undo(Span<uint> row, int y)
    {
        var block = (y >> _blockBits) * Blocks(Width, _blockBits);
        for (var start = 0; start < row.Length; start += 1 << _blockBits)
        {
            var parts = _parts[block++];
            var (greenInRed, greenInBlue, redInBlue) = ((sbyte)parts, (sbyte)(parts >> 8), (sbyte)(parts >> 16));
            foreach (ref var pixel in row[start..Math.Min(row.Length, start + (1 << _blockBits))])
            {
                var green = (sbyte)(pixel >> 8);
                var red = (byte)((int)(pixel >> 16) + ((greenInRed * green) >> 5));
                var blue = (byte)((int)pixel + ((greenInBlue * green) >> 5) + ((redInBlue * (sbyte)red) >> 5));
                pixel = (pixel & 0xFF00FF00) | ((uint)red << 16) | blue;
            }
        }
    }
}
