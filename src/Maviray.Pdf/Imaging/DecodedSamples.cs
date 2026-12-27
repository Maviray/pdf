using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A decoded image's samples, given as the rows that are scaled (spec DS-05): 16-bit samples as they are, and all others at 8
/// bits, with the colours of a palette in place of its indices. The image is held as <see cref="DecodedImage.Decode"/> gives
/// it, and expanded a row at a time.
/// </summary>
internal sealed class DecodedSamples(SampleLayout layout, byte[] colour, byte[]? mask)
{
    /// <summary>A <see cref="SampleRow"/>: a row's samples, and its alphas where the image has transparency.</summary>
    public void CopyRow(int row, Span<ushort> colours, Span<ushort> alphas)
    {
        var length = (int)layout.RowBytes;
        var stored = colour.AsSpan(row * length, length);
        if (!layout.Palette.IsEmpty)
        {
            CopyPalette(stored, colours);
        }
        else if (layout.BitDepth < 8)
        {
            // From 0 to the depth's largest, to 0 to 255: times 255, 85 or 17.
            var scale = 255 / ((1 << layout.BitDepth) - 1);
            for (var x = 0; x < colours.Length; x++)
            {
                colours[x] = (ushort)(scale * Packed(stored, x));
            }
        }
        else
        {
            Widen(stored, layout.BitDepth / 8, colours);
        }

        if (mask is not null)
        {
            var bytes = layout.MaskBits / 8;
            length = layout.Width * bytes;
            Widen(mask.AsSpan(row * length, length), bytes, alphas);
        }
    }

    // Each index was checked against the palette when the image was read.
    private void CopyPalette(ReadOnlySpan<byte> stored, Span<ushort> colours)
    {
        var palette = layout.Palette.Span;
        for (var x = 0; x < layout.Width; x++)
        {
            var entry = palette.Slice(3 * Packed(stored, x), 3);
            (colours[3 * x], colours[(3 * x) + 1], colours[(3 * x) + 2]) = (entry[0], entry[1], entry[2]);
        }
    }

    // A sample of 1, 2, 4 or 8 bits, the first in a byte's high bits.
    private int Packed(ReadOnlySpan<byte> stored, int sample)
    {
        var depth = layout.BitDepth;
        var bit = (long)sample * depth;
        return (stored[(int)(bit / 8)] >> (8 - depth - (int)(bit % 8))) & ((1 << depth) - 1);
    }

    private static void Widen(ReadOnlySpan<byte> stored, int bytes, Span<ushort> samples)
    {
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = bytes == 1 ? stored[i] : BinaryPrimitives.ReadUInt16BigEndian(stored[(2 * i)..]);
        }
    }
}
