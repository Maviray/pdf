namespace Maviray.Pdf.Imaging;

/// <summary>
/// Decodes the data of one scan, MCU by MCU, into its components (T.81, F.2). Damage throws
/// <see cref="InvalidDataException"/>, whose message <see cref="JpegDecoder"/> gives as its reason.
/// </summary>
internal ref struct JpegScanDecoder
{
    // The most that 8-bit samples need: T.81, Tables F.1 and F.2. A DC value may be twice what they give.
    private const int LongestDcDifference = 11;
    private const int LongestAcValue = 10;
    private const int LargestDc = 2_047;
    private const int SmallestDc = -2_048;

    private readonly int _scan;
    private readonly JpegComponent[] _components;
    private readonly int _interval;
    private readonly int _mcusWide;
    private readonly int _mcus;
    private JpegBitReader _reader;

    // The MCU being read, from 0.
    private int _mcu;

    /// <summary>
    /// The scan numbered <paramref name="scan"/>, from 1, whose data starts at <paramref name="position"/>, of
    /// <paramref name="components"/> with their tables set, in a frame of <paramref name="mcusWide"/> by
    /// <paramref name="mcusHigh"/> MCUs, with a restart interval of <paramref name="interval"/> MCUs, or none for 0.
    /// </summary>
    public JpegScanDecoder(ReadOnlySpan<byte> data, int position, int scan, JpegComponent[] components, int interval, int mcusWide, int mcusHigh)
    {
        _reader = new JpegBitReader(data, position);
        _scan = scan;
        _components = components;
        _interval = interval;

        // A scan of one component sends its own blocks, one an MCU (T.81, A.2.2).
        _mcusWide = components.Length == 1 ? components[0].OwnBlocksWide : mcusWide;
        _mcus = _mcusWide * (components.Length == 1 ? components[0].OwnBlocksHigh : mcusHigh);
    }

    /// <summary>Decodes every MCU, and returns a place in the data after them, at the next marker or before it.</summary>
    public int Decode()
    {
        Span<short> coefficients = stackalloc short[InverseDct.BlockSize];
        Reset();
        for (_mcu = 0; _mcu < _mcus; _mcu++)
        {
            if (_interval > 0 && _mcu > 0 && _mcu % _interval == 0)
            {
                Restart();
            }

            var (y, x) = Math.DivRem(_mcu, _mcusWide);
            if (_components.Length == 1)
            {
                DecodeBlock(_components[0], (y * _components[0].BlocksWide) + x, coefficients);
                continue;
            }

            foreach (var component in _components)
            {
                for (var down = 0; down < component.Vertical; down++)
                {
                    var first = (((y * component.Vertical) + down) * component.BlocksWide) + (x * component.Horizontal);
                    for (var across = 0; across < component.Horizontal; across++)
                    {
                        DecodeBlock(component, first + across, coefficients);
                    }
                }
            }
        }

        return _reader.Position;
    }

    private void DecodeBlock(JpegComponent component, int block, scoped Span<short> coefficients)
    {
        coefficients.Clear();
        component.Prediction += Difference(component);
        if (component.Prediction is < SmallestDc or > LargestDc)
        {
            throw OutOfRange();
        }

        coefficients[0] = (short)component.Prediction;
        for (var k = 1; k < coefficients.Length; k++)
        {
            var (run, size) = Math.DivRem(Symbol(component.AcTable!), 16);
            if (size == 0)
            {
                if (run == 0)
                {
                    break;
                }

                if (run != 15)
                {
                    throw WrongCode();
                }

                // Sixteen zeros, the last of which the loop counts.
                k += 15;
                if (k >= coefficients.Length)
                {
                    throw OutOfRange();
                }

                continue;
            }

            k += run;
            if (k >= coefficients.Length || size > LongestAcValue)
            {
                throw OutOfRange();
            }

            coefficients[k] = (short)Value(size);
        }

        component.Transform(block, coefficients);
    }

    private int Difference(JpegComponent component)
    {
        var size = Symbol(component.DcTable!);
        return size switch
        {
            0 => 0,
            <= LongestDcDifference => Value(size),
            _ => throw OutOfRange(),
        };
    }

    // A value of so many bits: the lower half of them are the negative ones (T.81, F.2.2.1).
    private int Value(int size)
    {
        var bits = Bits(size);
        return bits < 1 << (size - 1) ? bits - (1 << size) + 1 : bits;
    }

    private int Bits(int count)
    {
        var bits = _reader.Bits(count);
        return bits >= 0 ? bits : throw EndsEarly();
    }

    private int Symbol(JpegHuffmanTable table)
    {
        var symbol = _reader.Symbol(table);
        return symbol >= 0 ? symbol : throw (symbol == JpegBitReader.Ended ? EndsEarly() : WrongCode());
    }

    private void Restart()
    {
        var due = ((_mcu / _interval) - 1) % 8;
        var found = _reader.Restart();
        if (found != due)
        {
            throw found == JpegBitReader.Ended
                ? EndsEarly()
                : new InvalidDataException($"scan {_scan} has restart marker {found} before MCU {_mcu + 1}, where {due} is due");
        }

        Reset();
    }

    private readonly void Reset()
    {
        foreach (var component in _components)
        {
            component.Prediction = 0;
        }
    }

    private readonly InvalidDataException WrongCode() => new($"scan {_scan} has a wrong Huffman code in MCU {_mcu + 1}");

    private readonly InvalidDataException OutOfRange() => new($"scan {_scan} has a coefficient out of range in MCU {_mcu + 1}");

    private readonly InvalidDataException EndsEarly() => new($"the data of scan {_scan} ends in MCU {_mcu + 1} of {_mcus}");
}
