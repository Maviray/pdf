using System.Buffers.Binary;
using System.Numerics;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// The bits of a partition of a WebP's lossy data, each read by its probability (RFC 6386, section 7.3). It is passed by
/// reference, since a copy would read the same bits again.
/// </summary>
internal struct Vp8BoolReader(ReadOnlyMemory<byte> data)
{
    private readonly ReadOnlyMemory<byte> _data = data;

    // The data's bits not yet used, less the bottom of the range. The first eight are what the range is compared with.
    private ulong _held;
    private int _count;
    private int _next;
    private uint _range = 255;

    /// <summary>Whether a bit was read that the data has too few bytes to decide. From there on, the data reads as 0.</summary>
    public bool IsPastEnd { get; private set; }

    /// <summary>Whether a bit was read of data that starts with 0xFF. The range starts at 255 and what the data holds is always
    /// under it, so no encoder writes that, and decoders differ in what they read from it.</summary>
    public readonly bool IsImpossible => _next > 0 && _data.Span[0] == byte.MaxValue;

    /// <summary>Reads a bit that is 0 with a probability of <paramref name="probability"/> in 256.</summary>
    public bool Read(int probability)
    {
        if (_count < 8)
        {
            Fill();
        }

        var split = 1 + (((_range - 1) * (uint)probability) >> 8);
        var bottom = (ulong)split << (_count - 8);
        var bit = _held >= bottom;
        if (bit)
        {
            _held -= bottom;
            _range -= split;
        }
        else
        {
            _range = split;
        }

        // The range goes back to between 128 and 255.
        var shift = BitOperations.LeadingZeroCount(_range) - 24;
        _range <<= shift;
        _count -= shift;
        return bit;
    }

    /// <summary>Reads a bit that is as likely 0 as 1.</summary>
    public bool ReadBit() => Read(128);

    /// <summary>Reads a number of <paramref name="bits"/> bits, the highest first.</summary>
    public int ReadNumber(int bits)
    {
        var value = 0;
        while (bits-- > 0)
        {
            value = (value << 1) | (ReadBit() ? 1 : 0);
        }

        return value;
    }

    /// <summary>Reads a bit that says whether the number isn't 0, and then its size, of <paramref name="bits"/> bits, and its
    /// sign.</summary>
    public int ReadSigned(int bits)
    {
        if (!ReadBit())
        {
            return 0;
        }

        var size = ReadNumber(bits);
        return ReadBit() ? -size : size;
    }

    private void Fill()
    {
        var rest = _data.Span[_next..];
        if (rest.Length >= 8)
        {
            _held = (_held << 48) | (BinaryPrimitives.ReadUInt64BigEndian(rest) >> 16);
            _count += 48;
            _next += 6;
            return;
        }

        IsPastEnd |= rest.IsEmpty;
        _held = (_held << 8) | (rest.IsEmpty ? 0u : rest[0]);
        _count += 8;
        _next += rest.IsEmpty ? 0 : 1;
    }
}
