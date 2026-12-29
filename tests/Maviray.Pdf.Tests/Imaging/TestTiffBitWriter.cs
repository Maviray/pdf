namespace Maviray.Pdf.Tests.Imaging;

/// <summary>Writes the bits of a TIFF (P4.13 plan, Task 1), the first in the high bits of a byte.</summary>
internal sealed class TestTiffBitWriter
{
    private readonly List<byte> _bytes = [];
    private int _held;
    private int _count;

    public void Put(int value, int count)
    {
        for (var bit = count - 1; bit >= 0; bit--)
        {
            _held = (_held << 1) | ((value >> bit) & 1);
            if (++_count == 8)
            {
                _bytes.Add((byte)_held);
                (_held, _count) = (0, 0);
            }
        }
    }

    /// <summary>The bits written so far, with zeros up to a whole byte.</summary>
    public byte[] ToArray() => _count == 0 ? [.. _bytes] : [.. _bytes, (byte)(_held << (8 - _count))];
}
