using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A decoded PNG's samples, given as the rows that are scaled (spec DS-05): 16-bit samples as they are, and all others at 8
/// bits, with the colours of a palette in place of its indices. The image is held as <see cref="PngDecoder"/> gives it, and
/// expanded a row at a time.
/// </summary>
internal sealed class PngSamples
{
    private readonly PngHeader _header;
    private readonly ReadOnlyMemory<byte> _palette;
    private readonly byte[] _colour;
    private readonly byte[]? _mask;
    private readonly int _maskBytes;

    private PngSamples(PngImage image)
    {
        _header = image.Header;
        _palette = image.Palette;
        (_colour, _mask, var maskBits) = PngDecoder.Decode(image);
        _maskBytes = maskBits / 8;
    }

    /// <summary>How the samples are held once expanded, which the header and the transparency say.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="image"/> is null.</exception>
    public static SampleFormat FormatOf(PngImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var header = image.Header;
        var bytes = header.BitDepth == 16 ? 2 : 1;
        return new SampleFormat(header.ColourType is 0 or 4 ? 1 : 3, bytes, header.HasAlpha ? bytes : image.HasSoftMask ? 1 : 0);
    }

    /// <summary>Decodes <paramref name="image"/>, whole.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="image"/> is null.</exception>
    public static PngSamples Decode(PngImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        return new PngSamples(image);
    }

    /// <summary>A <see cref="SampleRow"/>: a row's samples, and its alphas where the image has transparency.</summary>
    public void CopyRow(int row, Span<ushort> colour, Span<ushort> alpha)
    {
        var length = _colour.Length / _header.Height;
        var stored = _colour.AsSpan(row * length, length);
        if (_header.ColourType == 3)
        {
            CopyPalette(stored, colour);
        }
        else if (_header.BitDepth < 8)
        {
            // From 0 to the depth's largest, to 0 to 255: times 255, 85 or 17.
            var scale = 255 / ((1 << _header.BitDepth) - 1);
            for (var x = 0; x < colour.Length; x++)
            {
                colour[x] = (ushort)(scale * Packed(stored, x));
            }
        }
        else
        {
            Widen(stored, _header.BitDepth / 8, colour);
        }

        if (_mask is not null)
        {
            length = _header.Width * _maskBytes;
            Widen(_mask.AsSpan(row * length, length), _maskBytes, alpha);
        }
    }

    // Each index was checked against the palette when the image was read.
    private void CopyPalette(ReadOnlySpan<byte> stored, Span<ushort> colour)
    {
        var palette = _palette.Span;
        for (var x = 0; x < _header.Width; x++)
        {
            var entry = palette.Slice(3 * Packed(stored, x), 3);
            (colour[3 * x], colour[(3 * x) + 1], colour[(3 * x) + 2]) = (entry[0], entry[1], entry[2]);
        }
    }

    // A sample of 1, 2, 4 or 8 bits, the first in a byte's high bits.
    private int Packed(ReadOnlySpan<byte> stored, int sample)
    {
        var depth = _header.BitDepth;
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
