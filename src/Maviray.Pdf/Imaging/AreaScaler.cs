using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Scales an image down by area (spec DS-03): each new pixel is the average of the stored ones it covers, a covered part
/// counting by its size. Where an image is scaled from W pixels to w along an axis, a stored pixel is w units long there and
/// a new one W, so every part is a whole number, and those of a new pixel add up to the W times H of the stored image. The
/// sums are kept whole in 64 bits, and rounded once at the end, so the same samples come out on every platform.
/// </summary>
internal sealed class AreaScaler
{
    private readonly (int Width, int Height) _from;
    private readonly (int Width, int Height) _to;
    private readonly SampleFormat _format;
    private readonly byte[] _colour;
    private readonly byte[]? _mask;

    // A new pixel's sums: its colours', and with a mask also those of its colours times their alphas, and its alphas'.
    private readonly int _sums;

    // The sums of a stored row's pixels under each new pixel, and those of the rows so far, times their parts of it.
    private readonly ulong[] _across;
    private readonly ulong[] _down;

    // Under DS-06's limit no sum overflows: 2^28 bytes are at most 2^26 pixels of grey with alpha at 16 bits, whose largest
    // sum is under 2^58.
    private AreaScaler((int Width, int Height) from, (int Width, int Height) to, SampleFormat format)
    {
        (_from, _to, _format) = (from, to, format);
        _sums = SumsOf(format);
        _across = new ulong[to.Width * _sums];
        _down = new ulong[to.Width * _sums];
        _colour = new byte[checked(to.Width * to.Height * format.Channels * format.ColourBytes)];
        _mask = format.MaskBytes == 0 ? null : new byte[checked(to.Width * to.Height * format.MaskBytes)];
    }

    /// <summary>The bytes that scaling holds beside the new image: a row of the stored one, and two rows of sums.</summary>
    public static long RowBytes(int width, int newWidth, SampleFormat format) =>
        ((long)width * sizeof(ushort) * (format.Channels + (format.MaskBytes == 0 ? 0 : 1))) + (2L * newWidth * sizeof(ulong) * SumsOf(format));

    /// <summary>
    /// The image that <paramref name="read"/> gives, scaled down, and its mask when <paramref name="format"/> has one. A
    /// colour is weighted by alpha, so that the hidden colour of transparent pixels doesn't reach the visible ones. Only where
    /// a new pixel's alpha comes to 0 is it the plain average.
    /// </summary>
    /// <param name="read">Gives the stored rows: each one once, from the top.</param>
    /// <param name="from">The image's size in pixels.</param>
    /// <param name="to">The size to scale it to: along each axis at least 1, and at most what the image has.</param>
    /// <param name="format">How the image's samples are held, and the new one's.</param>
    /// <exception cref="ArgumentNullException"><paramref name="read"/> is null.</exception>
    public static (byte[] Colour, byte[]? Mask) Scale(SampleRow read, (int Width, int Height) from, (int Width, int Height) to, SampleFormat format)
    {
        ArgumentNullException.ThrowIfNull(read);
        var scaler = new AreaScaler(from, to, format);
        scaler.Run(read);
        return (scaler._colour, scaler._mask);
    }

    private static int SumsOf(SampleFormat format) => format.MaskBytes == 0 ? format.Channels : (2 * format.Channels) + 1;

    private void Run(SampleRow read)
    {
        var colour = new ushort[_from.Width * _format.Channels];
        var alpha = new ushort[_format.MaskBytes == 0 ? 0 : _from.Width];
        var newRow = 0;
        var room = _from.Height;
        for (var row = 0; row < _from.Height; row++)
        {
            read(row, colour, alpha);
            Array.Clear(_across);
            if (alpha.Length == 0)
            {
                AddAcross(colour);
            }
            else
            {
                AddAcross(colour, alpha);
            }

            // The row reaches one new row, or two.
            for (var rest = _to.Height; rest > 0;)
            {
                var part = Math.Min(rest, room);
                for (var i = 0; i < _down.Length; i++)
                {
                    _down[i] += (ulong)part * _across[i];
                }

                rest -= part;
                room -= part;
                if (room == 0)
                {
                    WriteRow(newRow++);
                    Array.Clear(_down);
                    room = _from.Height;
                }
            }
        }
    }

    private void AddAcross(ReadOnlySpan<ushort> colour)
    {
        var sums = _across;
        var (at, room) = (0, _from.Width);
        for (var pixel = 0; pixel < colour.Length; pixel += _sums)
        {
            for (var rest = _to.Width; rest > 0;)
            {
                var part = Math.Min(rest, room);
                for (var channel = 0; channel < _sums; channel++)
                {
                    sums[at + channel] += (ulong)part * colour[pixel + channel];
                }

                rest -= part;
                room -= part;
                if (room == 0)
                {
                    at += _sums;
                    room = _from.Width;
                }
            }
        }
    }

    private void AddAcross(ReadOnlySpan<ushort> colour, ReadOnlySpan<ushort> alpha)
    {
        var (sums, channels) = (_across, _format.Channels);
        var (at, room) = (0, _from.Width);
        for (var x = 0; x < alpha.Length; x++)
        {
            for (var rest = _to.Width; rest > 0;)
            {
                var part = Math.Min(rest, room);
                var weight = (ulong)part * alpha[x];
                for (var channel = 0; channel < channels; channel++)
                {
                    var sample = colour[(x * channels) + channel];
                    sums[at + channel] += (ulong)part * sample;
                    sums[at + channels + channel] += weight * sample;
                }

                sums[at + (2 * channels)] += weight;
                rest -= part;
                room -= part;
                if (room == 0)
                {
                    at += _sums;
                    room = _from.Width;
                }
            }
        }
    }

    private void WriteRow(int row)
    {
        var area = (ulong)_from.Width * (ulong)_from.Height;
        for (var x = 0; x < _to.Width; x++)
        {
            var sums = _down.AsSpan(x * _sums, _sums);
            var pixel = (row * _to.Width) + x;
            var (from, weight) = (0, area);
            if (_mask is not null)
            {
                var alphas = sums[^1];
                var alpha = Rounded(alphas, area);
                WriteSample(_mask, pixel, _format.MaskBytes, alpha);
                (from, weight) = alpha == 0 ? (0, area) : (_format.Channels, alphas);
            }

            for (var channel = 0; channel < _format.Channels; channel++)
            {
                WriteSample(_colour, (pixel * _format.Channels) + channel, _format.ColourBytes, Rounded(sums[from + channel], weight));
            }
        }
    }

    // To the nearest, a half up.
    private static ushort Rounded(ulong sum, ulong weight) => (ushort)((sum + (weight / 2)) / weight);

    private static void WriteSample(byte[] data, int sample, int bytes, ushort value)
    {
        if (bytes == 1)
        {
            data[sample] = (byte)value;
        }
        else
        {
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(2 * sample), value);
        }
    }
}
