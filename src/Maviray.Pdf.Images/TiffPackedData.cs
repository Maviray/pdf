namespace Maviray.Pdf.Imaging;

/// <summary>
/// A TIFF's data in PackBits (TIFF 6.0, section 9): runs, each a byte that says how long it is and the one that it repeats, and
/// bytes as they are, after one that counts them.
/// </summary>
internal sealed class TiffPackedData(string segmentName) : TiffData(segmentName)
{
    // Between the two kinds, and without a meaning.
    private const byte Nothing = 128;

    private ReadOnlyMemory<byte> _data;

    // What is left of the last run, and of the last bytes that are as they are.
    private int _run;
    private int _literal;
    private byte _value;

    public override void Read(Span<byte> bytes)
    {
        while (!bytes.IsEmpty)
        {
            var count = Math.Min(bytes.Length, _run + _literal);
            if (_run > 0)
            {
                bytes[..count].Fill(_value);
                _run -= count;
            }
            else if (_literal > 0)
            {
                Take(count).CopyTo(bytes);
                _literal -= count;
            }
            else
            {
                Next();
            }

            bytes = bytes[count..];
        }
    }

    protected override void Start(ReadOnlyMemory<byte> data) => (_data, _run, _literal) = (data, 0, 0);

    private void Next()
    {
        var length = Take(1)[0];
        if (length < Nothing)
        {
            _literal = length + 1;
        }
        else if (length > Nothing)
        {
            (_run, _value) = (257 - length, Take(1)[0]);
        }
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        if (_data.Length < count)
        {
            throw EndsEarly();
        }

        var taken = _data.Span[..count];
        _data = _data[count..];
        return taken;
    }
}
