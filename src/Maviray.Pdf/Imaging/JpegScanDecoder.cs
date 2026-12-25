using System.Numerics;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Decodes the data of one scan, MCU by MCU, into its components: a sequential scan's blocks into samples (T.81, F.2), and
/// a progressive scan's into coefficients (G.2). Damage throws <see cref="InvalidDataException"/>, whose message
/// <see cref="JpegDecoder"/> gives as its reason.
/// </summary>
internal ref struct JpegScanDecoder
{
    // The most that 8-bit samples need: T.81, Tables F.1 and F.2. A DC value may be twice what they give.
    private const int LongestDcDifference = 11;
    private const int LongestAcValue = 10;
    private const int LargestAc = 1_023;
    private const int LargestDc = 2_047;
    private const int SmallestDc = -2_048;

    private readonly JpegScan _scan;
    private readonly JpegComponent[] _components;
    private readonly int _mcusWide;
    private readonly int _mcusHigh;

    // The band's coefficients, a bit for each, as in JpegComponent.Nonzero.
    private readonly ulong _band;
    private JpegBitReader _reader;

    // The MCU being read, from 0, and the one before which the next restart marker is due.
    private int _mcu;
    private int _restart;

    // The blocks to come that an end-of-band code has said hold nothing new (T.81, G.1.2.2).
    private int _run;

    /// <summary>
    /// The scan <paramref name="scan"/>, whose data starts at <paramref name="position"/>, in a frame of
    /// <paramref name="mcusWide"/> by <paramref name="mcusHigh"/> MCUs.
    /// </summary>
    public JpegScanDecoder(ReadOnlySpan<byte> data, int position, JpegScan scan, int mcusWide, int mcusHigh)
    {
        _reader = new JpegBitReader(data, position);
        _scan = scan;
        _components = scan.Components;
        _band = (ulong.MaxValue << scan.First) & (ulong.MaxValue >> (63 - scan.Last));

        // A scan of one component sends its own blocks, one an MCU (T.81, A.2.2).
        var alone = _components.Length == 1;
        _mcusWide = alone ? _components[0].OwnBlocksWide : mcusWide;
        _mcusHigh = alone ? _components[0].OwnBlocksHigh : mcusHigh;
        _restart = scan.Interval > 0 ? scan.Interval : -1;
    }

    /// <summary>Decodes every MCU, and returns a place in the data after them, at the next marker or before it.</summary>
    public int Decode()
    {
        Reset();
        if (_scan.First > 0)
        {
            DecodeBands(_components[0]);
            return _reader.Position;
        }

        Span<short> coefficients = stackalloc short[InverseDct.BlockSize];
        for (var y = 0; y < _mcusHigh; y++)
        {
            for (var x = 0; x < _mcusWide; x++, _mcu++)
            {
                if (_mcu == _restart)
                {
                    Restart();
                }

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
        }

        return _reader.Position;
    }

    private void DecodeBlock(JpegComponent component, int block, scoped Span<short> coefficients)
    {
        if (!_scan.Progressive)
        {
            DecodeWhole(component, coefficients);
            component.Transform(block, coefficients);
        }
        else
        {
            ref var dc = ref component.Coefficients[block * InverseDct.BlockSize];
            dc = Dc(_scan.High > 0 ? (dc >> _scan.Low) | Bits(1) : component.Prediction += Difference(component));
        }
    }

    // T.81, F.2.2: a sequential block.
    private void DecodeWhole(JpegComponent component, scoped Span<short> coefficients)
    {
        coefficients.Clear();
        coefficients[0] = Dc(component.Prediction += Difference(component));
        for (var k = 1; k < coefficients.Length; k++)
        {
            var (run, size) = Math.DivRem(Symbol(component.AcTable!), 16);
            if (size == 0 && run == 0)
            {
                break;
            }

            if (size == 0 && run != 15)
            {
                throw WrongCode();
            }

            // With a run of 15 and no value, the sixteenth zero is the coefficient at k.
            k += run;
            if (k >= coefficients.Length)
            {
                throw OutOfRange();
            }

            coefficients[k] = size == 0 ? (short)0 : Ac(size);
        }
    }

    // A progressive scan of AC coefficients, always of one component. An end-of-band run is passed at once, up to the end
    // of a row or of an interval: a small file may have 882 scans that are nothing else, of a million blocks each.
    private void DecodeBands(JpegComponent component)
    {
        for (var y = 0; y < _mcusHigh; y++)
        {
            var row = y * component.BlocksWide;
            for (var x = 0; x < _mcusWide;)
            {
                if (_mcu == _restart)
                {
                    Restart();
                }

                if (_run > 0)
                {
                    var passed = Math.Min(_run, _mcusWide - x);
                    passed = _restart > 0 ? Math.Min(passed, _restart - _mcu) : passed;
                    PassRun(component, row + x, passed);
                    _run -= passed;
                    x += passed;
                    continue;
                }

                if (_scan.High > 0)
                {
                    RefineAc(component, row + x);
                }
                else
                {
                    DecodeAc(component, row + x);
                }

                x++;
                _mcu++;
            }
        }
    }

    // Blocks with nothing new. In a refinement, the coefficients that aren't 0 have their bits all the same.
    private void PassRun(JpegComponent component, int block, int count)
    {
        var end = _mcu + count;
        if (_scan.High > 0)
        {
            var (first, band) = (_mcu, _band);
            var nonzero = component.Nonzero.AsSpan(block, count);
            for (var i = 0; i < nonzero.Length; i++)
            {
                if ((nonzero[i] & band) != 0)
                {
                    _mcu = first + i;
                    CorrectAll(component, block + i, nonzero[i] & band);
                }
            }
        }

        _mcu = end;
    }

    // T.81, G.1.2.2: the first scan of a band.
    private void DecodeAc(JpegComponent component, int block)
    {
        var coefficients = component.Coefficients.AsSpan(block * InverseDct.BlockSize, InverseDct.BlockSize);
        for (var k = _scan.First; k <= _scan.Last; k++)
        {
            var (run, size) = Math.DivRem(Symbol(component.AcTable!), 16);
            if (size == 0 && run != 15)
            {
                _run = EndOfBand(run) - 1;
                return;
            }

            k += run;
            if (k > _scan.Last)
            {
                throw OutOfRange();
            }

            if (size > 0)
            {
                coefficients[k] = Ac(size);
                component.Nonzero[block] |= 1UL << k;
            }
        }
    }

    // T.81, G.1.2.3: one more bit of a band. Each coefficient that isn't 0 yet has a new value or is passed as a zero, and
    // each that already isn't 0 has a bit of its own, sent when a run or the end of the band passes it.
    private void RefineAc(JpegComponent component, int block)
    {
        ref var nonzero = ref component.Nonzero[block];
        var coefficients = component.Coefficients.AsSpan(block * InverseDct.BlockSize, InverseDct.BlockSize);
        for (var k = _scan.First; k <= _scan.Last; k++)
        {
            var (run, size) = Math.DivRem(Symbol(component.AcTable!), 16);
            if (size == 0 && run != 15)
            {
                _run = EndOfBand(run) - 1;
                CorrectAll(component, block, nonzero & _band & (ulong.MaxValue << k));
                return;
            }

            var value = size switch { 0 => 0, 1 => Ac(1), _ => throw WrongCode() };
            for (; k <= _scan.Last; k++)
            {
                if (((nonzero >> k) & 1) != 0)
                {
                    Correct(ref coefficients[k]);
                }
                else if (run-- == 0)
                {
                    break;
                }
            }

            if (k > _scan.Last)
            {
                throw OutOfRange();
            }

            if (value != 0)
            {
                coefficients[k] = (short)value;
                nonzero |= 1UL << k;
            }
        }
    }

    // The next bits of a block's coefficients that aren't 0, given by their places in the mask.
    private void CorrectAll(JpegComponent component, int block, ulong places)
    {
        for (; places != 0; places &= places - 1)
        {
            Correct(ref component.Coefficients[(block * InverseDct.BlockSize) + BitOperations.TrailingZeroCount(places)]);
        }
    }

    private void Correct(ref short coefficient)
    {
        if (Bits(1) == 1)
        {
            coefficient += (short)(coefficient > 0 ? 1 << _scan.Low : -1 << _scan.Low);
        }
    }

    // The blocks of an end-of-band run, this one among them.
    private int EndOfBand(int size) => (1 << size) + Bits(size);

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

    // A DC value without the scan's low bits. A negative one is rounded down, so -1 may be all that is sent of -2,048.
    private readonly short Dc(int value) =>
        value >= SmallestDc >> _scan.Low && value <= LargestDc >> _scan.Low ? (short)(value << _scan.Low) : throw OutOfRange();

    // An AC value of so many bits, without the scan's low bits.
    private short Ac(int size)
    {
        var value = size <= LongestAcValue ? Value(size) << _scan.Low : throw OutOfRange();
        return value is >= -LargestAc and <= LargestAc ? (short)value : throw OutOfRange();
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
        var due = ((_mcu / _scan.Interval) - 1) % 8;
        var found = _reader.Restart();
        if (found != due)
        {
            throw found == JpegBitReader.Ended
                ? EndsEarly()
                : new InvalidDataException($"scan {_scan.Number} has restart marker {found} before MCU {_mcu + 1}, where {due} is due");
        }

        _restart += _scan.Interval;
        Reset();
    }

    private void Reset()
    {
        _run = 0;
        foreach (var component in _components)
        {
            component.Prediction = 0;
        }
    }

    private readonly InvalidDataException WrongCode() => new($"scan {_scan.Number} has a wrong Huffman code in MCU {_mcu + 1}");

    private readonly InvalidDataException OutOfRange() => new($"scan {_scan.Number} has a coefficient out of range in MCU {_mcu + 1}");

    private readonly InvalidDataException EndsEarly() =>
        new($"the data of scan {_scan.Number} ends in MCU {_mcu + 1} of {_mcusWide * _mcusHigh}");
}
