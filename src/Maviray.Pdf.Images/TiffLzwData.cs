namespace Maviray.Pdf.Imaging;

/// <summary>
/// A TIFF's data in LZW (TIFF 6.0, section 13): codes of 9 to 12 bits, the first in the high bits of a byte, each a string of
/// bytes. Each width is used one code before the table needs it. The table starts as after a clear code, and one that is full
/// stays as it is until the next clear code.
/// </summary>
internal sealed class TiffLzwData(string segmentName) : TiffData(segmentName)
{
    private const int Clear = 256;
    private const int EndOfData = 257;
    private const int MinWidth = 9;
    private const int MaxWidth = 12;

    // A string is its last byte after the string of its prefix; the codes under the clear code are a byte each. No string is
    // longer than the table.
    private readonly short[] _prefix = new short[1 << MaxWidth];
    private readonly byte[] _last = LastBytes();
    private readonly short[] _length = Lengths();
    private readonly byte[] _string = new byte[1 << MaxWidth];

    private ReadOnlyMemory<byte> _data;

    // What is left of the last code's string: the bytes from _from to _to.
    private int _from;
    private int _to;

    private int _width;
    private int _next;
    private int _previous;
    private int _position;
    private uint _held;
    private int _bits;

    public override void Read(Span<byte> bytes)
    {
        var data = _data.Span;
        while (true)
        {
            var taken = Math.Min(_to - _from, bytes.Length);
            _string.AsSpan(_from, taken).CopyTo(bytes);
            _from += taken;
            bytes = bytes[taken..];
            if (bytes.IsEmpty)
            {
                return;
            }

            ReadString(data);
        }
    }

    protected override void Start(ReadOnlyMemory<byte> data)
    {
        // Programs from before TIFF 6.0 put a code's first bit lowest, so their first code, 256, is these nine bits.
        if (data.Span is [0, var second, ..] && (second & 1) == 1)
        {
            throw new NotSupportedException("The TIFF has the LZW compression from before TIFF 6.0, which the library doesn't read.");
        }

        _data = data;
        (_from, _to, _position, _held, _bits) = (0, 0, 0, 0, 0);
        ClearTable();
    }

    private static byte[] LastBytes()
    {
        var bytes = new byte[1 << MaxWidth];
        for (var i = 0; i <= byte.MaxValue; i++)
        {
            bytes[i] = (byte)i;
        }

        return bytes;
    }

    private static short[] Lengths()
    {
        var lengths = new short[1 << MaxWidth];
        lengths.AsSpan(0, Clear).Fill(1);
        return lengths;
    }

    private void ClearTable() => (_width, _next, _previous) = (MinWidth, EndOfData + 1, -1);

    // The next code's string.
    private void ReadString(ReadOnlySpan<byte> data)
    {
        var code = ReadCode(data);
        while (code == Clear)
        {
            ClearTable();
            code = ReadCode(data);
        }

        if (code == EndOfData)
        {
            throw EndsEarly();
        }

        // A code may be the one that it adds itself: the string before it, and that string's first byte again.
        if (code > _next || (code == _next && _previous < 0))
        {
            throw Damaged("has a wrong code");
        }

        var itself = code == _next;
        Unfold(itself ? _previous : code);
        if (itself)
        {
            _string[_to++] = _string[0];
        }

        Add(_string[0]);
        _previous = code;
    }

    // Writes a code's string, backwards from its last byte.
    private void Unfold(int code)
    {
        (_from, _to) = (0, _length[code]);
        for (var i = _to - 1; i >= 0; i--)
        {
            _string[i] = _last[code];
            code = _prefix[code];
        }
    }

    // The string of the code before, and the first byte of this one's.
    private void Add(byte first)
    {
        if (_previous < 0 || _next == 1 << MaxWidth)
        {
            return;
        }

        _prefix[_next] = (short)_previous;
        _last[_next] = first;
        _length[_next] = (short)(_length[_previous] + 1);
        _next++;
        if (_next == (1 << _width) - 1 && _width < MaxWidth)
        {
            _width++;
        }
    }

    private int ReadCode(ReadOnlySpan<byte> data)
    {
        while (_bits < _width)
        {
            if (_position == data.Length)
            {
                throw EndsEarly();
            }

            _held = (_held << 8) | data[_position++];
            _bits += 8;
        }

        _bits -= _width;
        return (int)(_held >> _bits) & ((1 << _width) - 1);
    }
}
