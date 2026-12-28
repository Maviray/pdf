namespace Maviray.Pdf.Imaging;

/// <summary>
/// Adds to each pixel what the ones before it predict, by the mode of its block (RFC 9649, section 3.5.1): the pixel to the
/// left, the one above, the ones beside that, or a mean or a choice of them.
/// </summary>
internal sealed class Vp8lPredictorTransform : Vp8lTransform
{
    private const uint OpaqueBlack = 0xFF000000;
    private const int LastMode = 13;

    private readonly byte[] _modes;
    private readonly int _blockBits;

    // The row above, and after it the first pixel of the row itself, which is what the last pixel has to its upper right.
    private readonly uint[] _above;

    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public Vp8lPredictorTransform(Vp8lBitReader bits, int width, int height)
        : base(width)
    {
        _above = new uint[width + 1];
        _blockBits = 2 + bits.Read(3);
        _modes = Vp8lPixels.ReadAll(bits, Blocks(width, _blockBits), Blocks(height, _blockBits), pixel =>
        {
            var mode = (byte)(pixel >> 8);
            return mode <= LastMode ? mode : throw WebPFile.Damaged($"its predictor {mode} isn't one of 0 to {LastMode}");
        });
    }

    public override void Undo(Span<uint> row, int y)
    {
        // The first row has only the pixels to the left, and the first column only those above.
        var left = Add(row[0], y == 0 ? OpaqueBlack : _above[0]);
        row[0] = left;
        if (y == 0)
        {
            for (var x = 1; x < row.Length; x++)
            {
                row[x] = left = Add(row[x], left);
            }
        }
        else
        {
            _above[^1] = left;
            var modes = _modes.AsSpan((y >> _blockBits) * Blocks(Width, _blockBits));
            var (topLeft, top) = (_above[0], _above[1]);
            for (var x = 1; x < row.Length; x++)
            {
                var topRight = _above[x + 1];
                row[x] = left = Add(row[x], Predict(modes[x >> _blockBits], left, top, topRight, topLeft));
                (topLeft, top) = (top, topRight);
            }
        }

        row.CopyTo(_above);
    }

    private static uint Predict(byte mode, uint left, uint top, uint topRight, uint topLeft) => mode switch
    {
        0 => OpaqueBlack,
        1 => left,
        2 => top,
        3 => topRight,
        4 => topLeft,
        5 => Average(Average(left, topRight), top),
        6 => Average(left, topLeft),
        7 => Average(left, top),
        8 => Average(topLeft, top),
        9 => Average(top, topRight),
        10 => Average(Average(left, topLeft), Average(top, topRight)),
        11 => Nearer(left, top, topLeft),
        12 => Sum(left, top, topLeft),
        _ => Beyond(Average(left, top), topLeft),
    };

    // The mean of two pixels' four values, each rounded down.
    private static uint Average(uint a, uint b) => (((a ^ b) & 0xFEFEFEFE) >> 1) + (a & b);

    // The one that is nearer to left + top - topLeft, or the top one.
    private static uint Nearer(uint left, uint top, uint topLeft)
    {
        var (fromLeft, fromTop) = (0, 0);
        for (var shift = 0; shift < 32; shift += 8)
        {
            var corner = Value(topLeft, shift);
            fromLeft += Math.Abs(Value(top, shift) - corner);
            fromTop += Math.Abs(Value(left, shift) - corner);
        }

        return fromLeft < fromTop ? left : top;
    }

    // left + top - topLeft, each value held within 0 to 255.
    private static uint Sum(uint left, uint top, uint topLeft)
    {
        var sum = 0u;
        for (var shift = 0; shift < 32; shift += 8)
        {
            sum |= Held(Value(left, shift) + Value(top, shift) - Value(topLeft, shift)) << shift;
        }

        return sum;
    }

    // The mean, and half as far again from the corner, each value held within 0 to 255.
    private static uint Beyond(uint mean, uint topLeft)
    {
        var beyond = 0u;
        for (var shift = 0; shift < 32; shift += 8)
        {
            var value = Value(mean, shift);
            beyond |= Held(value + ((value - Value(topLeft, shift)) / 2)) << shift;
        }

        return beyond;
    }

    private static int Value(uint pixel, int shift) => (byte)(pixel >> shift);

    private static uint Held(int value) => (uint)Math.Clamp(value, 0, 255);
}
