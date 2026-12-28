namespace Maviray.Pdf.Tests.Imaging;

/// <summary>Writes the bits of a partition of VP8 data, each by its probability (RFC 6386, section 7.3).</summary>
internal sealed class TestVp8BoolWriter
{
    private readonly List<byte> _bytes = [];
    private uint _range = 255;
    private uint _bottom;
    private int _untilNext = 24;

    /// <summary>Writes one bit, which is 0 with a probability of <paramref name="probability"/> in 256.</summary>
    public void Put(int probability, bool bit)
    {
        var split = 1 + (((_range - 1) * (uint)probability) >> 8);
        if (bit)
        {
            _bottom += split;
            _range -= split;
        }
        else
        {
            _range = split;
        }

        while (_range < 128)
        {
            _range <<= 1;
            Shift();
        }
    }

    /// <summary>Writes a bit that is as likely 0 as 1.</summary>
    public void Put(bool bit) => Put(128, bit);

    /// <summary>Writes a number, its highest bit first.</summary>
    public void PutNumber(int value, int bits)
    {
        while (bits-- > 0)
        {
            Put(((value >> bits) & 1) != 0);
        }
    }

    /// <summary>Writes a bit that says whether the number isn't 0, and then its size and its sign.</summary>
    public void PutSigned(int value, int bits)
    {
        Put(value != 0);
        if (value != 0)
        {
            PutNumber(Math.Abs(value), bits);
            Put(value < 0);
        }
    }

    /// <summary>The bytes written. Nothing can be written after them.</summary>
    public byte[] ToArray()
    {
        for (var i = 0; i < 32; i++)
        {
            Shift();
        }

        return [.. _bytes];
    }

    // The highest bit of the bottom is a carry into the bytes before.
    private void Shift()
    {
        if ((_bottom & 0x80000000) != 0)
        {
            var at = _bytes.Count - 1;
            while (_bytes[at] == 255)
            {
                _bytes[at--] = 0;
            }

            _bytes[at]++;
        }

        _bottom <<= 1;
        if (--_untilNext == 0)
        {
            _bytes.Add((byte)(_bottom >> 24));
            _bottom &= 0xFFFFFF;
            _untilNext = 8;
        }
    }
}
