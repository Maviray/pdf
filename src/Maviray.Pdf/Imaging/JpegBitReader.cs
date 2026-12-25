namespace Maviray.Pdf.Imaging;

/// <summary>
/// Reads a scan's entropy-coded bits up to the next marker (T.81, F.2.2.5), taking the zero byte stuffed after each
/// <c>FF</c> out. The data must end with a marker, as <see cref="JpegImage.Data"/> does with <c>EOI</c>.
/// </summary>
internal ref struct JpegBitReader(ReadOnlySpan<byte> data, int position)
{
    /// <summary>The data ends, at a marker, before the bits asked for.</summary>
    public const int Ended = -1;

    /// <summary>The bits are no code of the table.</summary>
    public const int NoCode = -2;

    private readonly ReadOnlySpan<byte> _data = data;
    private int _position = position;

    // The bits read ahead, the next one highest of the lowest _count.
    private ulong _bits;
    private int _count;

    /// <summary>Where the reader has got to in the data: at the next marker or before it.</summary>
    public readonly int Position => _position;

    /// <summary>The next <paramref name="count"/> bits, at most 16, or <see cref="Ended"/>.</summary>
    public int Bits(int count)
    {
        if (_count < count)
        {
            Fill();
            if (_count < count)
            {
                return Ended;
            }
        }

        _count -= count;
        return (int)(_bits >> _count) & ((1 << count) - 1);
    }

    /// <summary>The symbol of the next code of <paramref name="table"/>, or <see cref="Ended"/> or <see cref="NoCode"/>.</summary>
    public int Symbol(JpegHuffmanTable table)
    {
        if (_count < 16)
        {
            Fill();
        }

        var next = (_count >= 16 ? (int)(_bits >> (_count - 16)) : (int)(_bits << (16 - _count))) & 0xFFFF;
        var symbol = table.Find(next, out var length);
        if (length > _count || (symbol < 0 && _count < 16))
        {
            return Ended;
        }

        _count -= length;
        return symbol < 0 ? NoCode : symbol;
    }

    /// <summary>
    /// Leaves what is left of the interval, and passes the restart marker after it. Returns its number, 0 to 7, or
    /// <see cref="Ended"/> when the next marker isn't one.
    /// </summary>
    public int Restart()
    {
        _count = 0;
        while (true)
        {
            while (_data[_position] != 0xFF)
            {
                _position++;
            }

            var next = AfterFill(_position);
            if (_data[next] is >= 0xD0 and <= 0xD7)
            {
                _position = next + 1;
                return _data[next] - 0xD0;
            }

            if (_data[next] != 0x00)
            {
                return Ended;
            }

            _position = next + 1;
        }
    }

    // Reads ahead as many whole bytes as fit, up to the next marker.
    private void Fill()
    {
        while (_count <= 56)
        {
            var value = _data[_position];
            if (value == 0xFF)
            {
                var next = AfterFill(_position);
                if (_data[next] != 0x00)
                {
                    return;
                }

                _position = next;
            }

            _position++;
            _bits = (_bits << 8) | value;
            _count += 8;
        }
    }

    // The place of the byte after a run of FF.
    private readonly int AfterFill(int position)
    {
        while (_data[position] == 0xFF)
        {
            position++;
        }

        return position;
    }
}
