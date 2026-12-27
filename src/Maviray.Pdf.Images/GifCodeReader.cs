namespace Maviray.Pdf.Imaging;

/// <summary>
/// Reads the LZW codes of a GIF's image data (GIF89a specification, Appendix F): codes of up to 12 bits, the first in the low
/// bits of a byte, each a string of pixels. The table starts as after a clear code, and one that is full stays as it is until
/// the next clear code.
/// </summary>
/// <param name="data">The image data, its blocks joined.</param>
/// <param name="codeSize">The bits of a pixel, 2 to 8.</param>
internal sealed class GifCodeReader(ReadOnlyMemory<byte> data, int codeSize)
{
    private const int MaxWidth = 12;

    // A string is its last pixel after the string of its prefix; the codes under the clear code are a pixel each. No string is
    // longer than the table.
    private readonly short[] _prefix = new short[1 << MaxWidth];
    private readonly byte[] _last = LastPixels();
    private readonly short[] _length = Lengths();
    private readonly byte[] _string = new byte[1 << MaxWidth];

    // What is left of the last code's string: the pixels from _from to _to.
    private int _from;
    private int _to;

    private int _width = codeSize + 1;
    private int _next = (1 << codeSize) + 2;
    private int _previous = -1;
    private int _position;
    private uint _held;
    private int _bits;
    private long _pixels;

    /// <summary>
    /// Fills <paramref name="pixels"/>, and returns their number, or how many came before an end code or the end of the data.
    /// </summary>
    /// <exception cref="InvalidDataException">A code isn't in the table.</exception>
    public int Read(Span<byte> pixels)
    {
        var count = 0;
        while (true)
        {
            var taken = Math.Min(_to - _from, pixels.Length - count);
            _string.AsSpan(_from, taken).CopyTo(pixels[count..]);
            _from += taken;
            count += taken;
            _pixels += taken;
            if (count == pixels.Length || !ReadString())
            {
                return count;
            }
        }
    }

    private static byte[] LastPixels()
    {
        var pixels = new byte[1 << MaxWidth];
        for (var i = 0; i <= byte.MaxValue; i++)
        {
            pixels[i] = (byte)i;
        }

        return pixels;
    }

    private static short[] Lengths()
    {
        var lengths = new short[1 << MaxWidth];
        lengths.AsSpan(0, 1 << 8).Fill(1);
        return lengths;
    }

    // The next code's string, or false at an end code or the end of the data.
    private bool ReadString()
    {
        var clear = 1 << codeSize;
        while (true)
        {
            var code = ReadCode();
            if (code < 0 || code == clear + 1)
            {
                return false;
            }

            if (code == clear)
            {
                (_width, _next, _previous) = (codeSize + 1, clear + 2, -1);
                continue;
            }

            // A code may be the one that it adds itself: the string before it, and that string's first pixel again.
            if (code > _next || (code == _next && _previous < 0))
            {
                throw GifImage.Damaged($"its image data has a wrong code at pixel {_pixels}");
            }

            var itself = code == _next;
            Unfold(itself ? _previous : code);
            if (itself)
            {
                _string[_to++] = _string[0];
            }

            Add(_string[0]);
            _previous = code;
            return true;
        }
    }

    // Writes a code's string, backwards from its last pixel.
    private void Unfold(int code)
    {
        (_from, _to) = (0, _length[code]);
        for (var i = _to - 1; i >= 0; i--)
        {
            _string[i] = _last[code];
            code = _prefix[code];
        }
    }

    // The string of the code before, and the first pixel of this one's.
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
        if (_next == 1 << _width && _width < MaxWidth)
        {
            _width++;
        }
    }

    // The next code, or -1 when the data doesn't hold it whole.
    private int ReadCode()
    {
        var bytes = data.Span;
        while (_bits < _width)
        {
            if (_position == bytes.Length)
            {
                return -1;
            }

            _held |= (uint)bytes[_position++] << _bits;
            _bits += 8;
        }

        var code = (int)(_held & ((1u << _width) - 1));
        _held >>= _width;
        _bits -= _width;
        return code;
    }
}
