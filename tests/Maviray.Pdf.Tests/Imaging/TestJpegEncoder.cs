using System.Numerics;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Writes JPEGs of chosen quantized coefficients in any sampling factors and any scans, sequential or progressive, which
/// Pillow can't (P4.6 plan, Task 1). <see cref="TestJpegEncoderTests"/> has Pillow read its files, so an outside decoder
/// checks it. Written from ITU-T T.81, Annexes F and G.
/// <para>
/// A component's blocks are numbered row by row in its grid of whole MCUs, and a coefficient by its zigzag position. The
/// Huffman tables are fixed: DC, 12 codes of 4 bits; AC, all 256 symbols, 254 codes of 8 bits and 2 of 9. Table 0 has its
/// symbols in order, and each table after it starts one symbol earlier, from the end, so no two read alike.
/// </para>
/// </summary>
internal sealed class TestJpegEncoder
{
    private const int DcSymbols = 12;
    private const int ShortCodes = 254;

    private readonly int _width;
    private readonly int _height;
    private readonly int _mcusWide;
    private readonly int _mcusHigh;
    private readonly Component[] _components;
    private readonly List<Action<List<byte>>> _script = [];
    private byte _frame = 0xC0;
    private byte[] _prefix = [];
    private int _interval;

    // The interval at the point the script has got to.
    private int _scanInterval;
    private bool _scans;
    private bool _reversed;

    /// <summary>
    /// A frame of <paramref name="width"/> by <paramref name="height"/> pixels, whose coefficients come from a generator
    /// seeded for each component and block, so they never change: a DC from -80 to 80, and up to five AC values from -20
    /// to 20 at any position.
    /// </summary>
    public TestJpegEncoder(int width, int height, params (byte Id, int Horizontal, int Vertical)[] components)
    {
        _width = width;
        _height = height;
        var widest = components.Max(component => component.Horizontal);
        var highest = components.Max(component => component.Vertical);
        _mcusWide = CeilingOf(width, 8 * widest);
        _mcusHigh = CeilingOf(height, 8 * highest);
        _components = new Component[components.Length];
        for (var i = 0; i < components.Length; i++)
        {
            var (id, horizontal, vertical) = components[i];
            var blocks = new short[_mcusWide * horizontal * _mcusHigh * vertical][];
            for (var block = 0; block < blocks.Length; block++)
            {
                blocks[block] = Generated(i, block);
            }

            _components[i] = new Component(
                id, horizontal, vertical, _mcusWide * horizontal, blocks,
                CeilingOf(CeilingOf(width * horizontal, widest), 8), CeilingOf(CeilingOf(height * vertical, highest), 8));
        }
    }

    /// <summary>The marker of the frame header: <c>C0</c> unless set, <c>C1</c> for extended, <c>C2</c> for progressive.</summary>
    public TestJpegEncoder Frame(byte marker)
    {
        _frame = marker;
        return this;
    }

    /// <summary>Whole segments to write right after <c>SOI</c>, such as a JFIF or an Adobe marker.</summary>
    public TestJpegEncoder Prefix(byte[] segments)
    {
        _prefix = segments;
        return this;
    }

    /// <summary>An Adobe marker with <paramref name="transform"/> right after <c>SOI</c>, version 100 and without flags.</summary>
    public TestJpegEncoder Adobe(byte transform) => Prefix([0xFF, 0xEE, 0, 14, .. "Adobe"u8, 0, 100, 0, 0, 0, 0, transform]);

    /// <summary>Every quantizer of a component, 3 unless set, in a table of 8 or 16 bits.</summary>
    public TestJpegEncoder Quantizer(int component, int value, bool sixteenBits = false)
    {
        _components[component].Quantizer = (ushort)value;
        _components[component].SixteenBits = sixteenBits;
        return this;
    }

    /// <summary>The restart interval, in MCUs, of every scan up to a <see cref="NextInterval"/>.</summary>
    public TestJpegEncoder RestartInterval(int mcus)
    {
        _interval = mcus;
        return this;
    }

    /// <summary>Another restart interval, in MCUs, for the scans that follow, or 0 for none.</summary>
    public TestJpegEncoder NextInterval(int mcus)
    {
        _script.Add(output =>
        {
            _scanInterval = mcus;
            AddInterval(output, mcus);
        });
        return this;
    }

    /// <summary>The Huffman tables of a component, 0 unless set: <paramref name="dc"/> and <paramref name="ac"/>, up to 3.</summary>
    public TestJpegEncoder HuffmanTables(int component, int dc, int ac)
    {
        (_components[component].DcTable, _components[component].AcTable) = (dc, ac);
        return this;
    }

    /// <summary>Sets every coefficient to 0.</summary>
    public TestJpegEncoder Empty()
    {
        foreach (var block in _components.SelectMany(component => component.Blocks))
        {
            Array.Clear(block);
        }

        return this;
    }

    /// <summary>Sets one quantized coefficient, <paramref name="k"/> its zigzag position.</summary>
    public TestJpegEncoder Coefficient(int component, int block, int k, int value)
    {
        _components[component].Blocks[block][k] = (short)value;
        return this;
    }

    /// <summary>The 64 quantized coefficients of a block, in zigzag order.</summary>
    public short[] Block(int component, int block) => _components[component].Blocks[block];

    /// <summary>The blocks across a component's grid of whole MCUs.</summary>
    public int BlocksWide(int component) => _components[component].BlocksWide;

    /// <summary>The number of blocks of a component's grid of whole MCUs.</summary>
    public int BlockCount(int component) => _components[component].Blocks.Length;

    /// <summary>The quantizer of a component.</summary>
    public ushort QuantizerOf(int component) => _components[component].Quantizer;

    /// <summary>A segment at this point between the scans: <c>FF</c>, its marker, its length and its payload.</summary>
    public TestJpegEncoder Segment(byte marker, params byte[] payload)
    {
        _script.Add(output => AddSegment(output, marker, payload));
        return this;
    }

    /// <summary>Bytes as they are, at this point between the scans.</summary>
    public TestJpegEncoder Raw(params byte[] bytes)
    {
        _script.Add(output => output.AddRange(bytes));
        return this;
    }

    /// <summary>Defines AC table 0 again, with its symbols in reverse, for the scans that follow.</summary>
    public TestJpegEncoder ReversedAcTable()
    {
        _script.Add(output =>
        {
            _reversed = true;
            AddSegment(output, 0xC4, AcTable(0, reversed: true));
        });
        return this;
    }

    /// <summary>
    /// A scan of <paramref name="components"/>, by their places in the frame, with the zigzag positions
    /// <paramref name="first"/> to <paramref name="last"/>, and the successive approximation's <paramref name="high"/> and
    /// <paramref name="low"/>. Without a call, one scan sends every component whole.
    /// </summary>
    public TestJpegEncoder Scan(int[] components, int first = 0, int last = 63, int high = 0, int low = 0)
    {
        _scans = true;
        _script.Add(output => AddScan(output, components, first, last, high, low));
        return this;
    }

    public byte[] Build()
    {
        if (!_scans)
        {
            Scan([.. Enumerable.Range(0, _components.Length)]);
        }

        (_reversed, _scanInterval) = (false, _interval);
        var output = new List<byte> { 0xFF, 0xD8 };
        output.AddRange(_prefix);
        for (var i = 0; i < _components.Length; i++)
        {
            var (quantizer, sixteen) = (_components[i].Quantizer, _components[i].SixteenBits);
            byte[] entry = sixteen ? [(byte)(quantizer >> 8), (byte)quantizer] : [(byte)quantizer];
            AddSegment(output, 0xDB, [(byte)((sixteen ? 0x10 : 0) | i), .. Enumerable.Repeat(entry, 64).SelectMany(bytes => bytes)]);
        }

        var tables = _components.SelectMany(component => new[] { component.DcTable, component.AcTable }).Append(0).Distinct().Order();
        AddSegment(output, 0xC4, [.. tables.SelectMany(table => (byte[])[.. DcTable(table), .. AcTable(table, reversed: false)])]);
        var frame = new List<byte> { 8, (byte)(_height >> 8), (byte)_height, (byte)(_width >> 8), (byte)_width, (byte)_components.Length };
        for (var i = 0; i < _components.Length; i++)
        {
            frame.AddRange([_components[i].Id, (byte)((_components[i].Horizontal << 4) | _components[i].Vertical), (byte)i]);
        }

        AddSegment(output, _frame, [.. frame]);
        if (_interval > 0)
        {
            AddInterval(output, _interval);
        }

        foreach (var step in _script)
        {
            step(output);
        }

        output.AddRange([0xFF, 0xD9]);
        return [.. output];
    }

    private static int CeilingOf(int value, int divisor) => (value + divisor - 1) / divisor;

    private static short[] Generated(int component, int block)
    {
        var state = (uint)((component * 7919) + block + 1);
        int Next(int range)
        {
            state = (state * 1_664_525) + 1_013_904_223;
            return (int)((state >> 8) % (uint)range);
        }

        var coefficients = new short[64];
        coefficients[0] = (short)(Next(161) - 80);
        for (var count = Next(6); count > 0; count--)
        {
            coefficients[1 + Next(63)] = (short)(Next(41) - 20);
        }

        return coefficients;
    }

    private static byte[] DcTable(int number) =>
        [(byte)number, 0, 0, 0, DcSymbols, .. new byte[12], .. Enumerable.Range(0, DcSymbols).Select(i => (byte)((i + DcSymbols - number) % DcSymbols))];

    private static byte[] AcTable(int number, bool reversed) =>
    [
        (byte)(0x10 | number), .. new byte[7], ShortCodes, 256 - ShortCodes, .. new byte[7],
        .. Enumerable.Range(0, 256).Select(i => (byte)(reversed ? 255 - i : i - number)),
    ];

    private static void AddInterval(List<byte> output, int mcus) => AddSegment(output, 0xDD, [(byte)(mcus >> 8), (byte)mcus]);

    private static void AddSegment(List<byte> output, byte marker, byte[] payload)
    {
        output.AddRange([0xFF, marker, (byte)((payload.Length + 2) >> 8), (byte)(payload.Length + 2)]);
        output.AddRange(payload);
    }

    private void AddScan(List<byte> output, int[] scanned, int first, int last, int high, int low)
    {
        AddSegment(output, 0xDA, [(byte)scanned.Length, .. scanned.SelectMany(i => new[] { _components[i].Id, (byte)((_components[i].DcTable << 4) | _components[i].AcTable) }), (byte)first, (byte)last, (byte)((high << 4) | low)]);
        var alone = scanned.Length == 1;
        var (wide, tall) = alone ? (_components[scanned[0]].OwnBlocksWide, _components[scanned[0]].OwnBlocksHigh) : (_mcusWide, _mcusHigh);
        var bits = new ScanWriter(output, _reversed);
        for (var mcu = 0; mcu < wide * tall; mcu++)
        {
            if (_scanInterval > 0 && mcu > 0 && mcu % _scanInterval == 0)
            {
                bits.Restart(((mcu / _scanInterval) - 1) % 8);
            }

            var (y, x) = Math.DivRem(mcu, wide);
            foreach (var i in scanned)
            {
                var component = _components[i];
                bits.Use(component.DcTable, component.AcTable);
                for (var block = 0; block < (alone ? 1 : component.Horizontal * component.Vertical); block++)
                {
                    var (down, across) = Math.DivRem(block, component.Horizontal);
                    var at = alone
                        ? (y * component.BlocksWide) + x
                        : (((y * component.Vertical) + down) * component.BlocksWide) + (x * component.Horizontal) + across;
                    AddBlock(bits, component.Blocks[at], i, first, last, high, low);
                }
            }
        }

        bits.End();
    }

    private void AddBlock(ScanWriter bits, short[] block, int component, int first, int last, int high, int low)
    {
        if (_frame != 0xC2)
        {
            bits.Dc(component, block[0]);
            bits.AcFirst(block, 1, 63, 0, progressive: false);
        }
        else if (first == 0 && high == 0)
        {
            bits.Dc(component, block[0] >> low);
        }
        else if (first == 0)
        {
            bits.Bits(block[0] >> low, 1);
        }
        else if (high == 0)
        {
            bits.AcFirst(block, first, last, low, progressive: true);
        }
        else
        {
            bits.AcRefinement(block, first, last, low);
        }
    }

    private sealed class Component(byte id, int horizontal, int vertical, int blocksWide, short[][] blocks, int ownBlocksWide, int ownBlocksHigh)
    {
        public byte Id { get; } = id;

        public int Horizontal { get; } = horizontal;

        public int Vertical { get; } = vertical;

        public int BlocksWide { get; } = blocksWide;

        public short[][] Blocks { get; } = blocks;

        // The blocks that hold the component's own samples, which a scan of it alone sends (T.81, A.2.2).
        public int OwnBlocksWide { get; } = ownBlocksWide;

        public int OwnBlocksHigh { get; } = ownBlocksHigh;

        public ushort Quantizer { get; set; } = 3;

        public bool SixteenBits { get; set; }

        public int DcTable { get; set; }

        public int AcTable { get; set; }
    }

    /// <summary>A scan's entropy-coded data, with its DC predictions and its end-of-band run.</summary>
    private sealed class ScanWriter(List<byte> output, bool reversed)
    {
        private readonly Dictionary<int, int> _predictions = [];
        private readonly List<int> _corrections = [];
        private int _dcTable;
        private int _acTable;
        private int _run;
        private int _byte;
        private int _count;

        /// <summary>The numbers of the tables that the blocks to come use.</summary>
        public void Use(int dcTable, int acTable) => (_dcTable, _acTable) = (dcTable, acTable);

        public void Bits(int value, int count)
        {
            for (var bit = count - 1; bit >= 0; bit--)
            {
                _byte = (_byte << 1) | ((value >> bit) & 1);
                if (++_count == 8)
                {
                    output.Add((byte)_byte);
                    if (_byte == 0xFF)
                    {
                        output.Add(0x00);
                    }

                    (_byte, _count) = (0, 0);
                }
            }
        }

        public void Dc(int component, int value)
        {
            var difference = value - _predictions.GetValueOrDefault(component);
            _predictions[component] = value;
            var size = Size(difference);
            Bits((size + _dcTable) % DcSymbols, 4);
            Magnitude(difference, size);
        }

        public void AcFirst(short[] block, int first, int last, int low, bool progressive)
        {
            var zeros = 0;
            for (var k = first; k <= last; k++)
            {
                var value = block[k] < 0 ? -(-block[k] >> low) : block[k] >> low;
                if (value == 0)
                {
                    zeros++;
                    continue;
                }

                EndRun();
                for (; zeros > 15; zeros -= 16)
                {
                    Ac(0xF0);
                }

                var size = Size(value);
                Ac((zeros << 4) | size);
                Magnitude(value, size);
                zeros = 0;
            }

            if (zeros > 0 && !progressive)
            {
                Ac(0x00);
            }
            else if (zeros > 0)
            {
                CountBlock();
            }
        }

        // T.81, G.1.2.3: a correction bit for each coefficient already nonzero that the run passes, after its code.
        public void AcRefinement(short[] block, int first, int last, int low)
        {
            var newest = last;
            while (newest >= first && Math.Abs(block[newest]) >> low != 1)
            {
                newest--;
            }

            var zeros = 0;
            var passed = new List<int>();
            for (var k = first; k <= last; k++)
            {
                var value = Math.Abs(block[k]) >> low;
                if (value == 0)
                {
                    zeros++;
                    continue;
                }

                for (; zeros > 15 && k <= newest; zeros -= 16)
                {
                    EndRun();
                    Ac(0xF0);
                    passed.ForEach(bit => Bits(bit, 1));
                    passed.Clear();
                }

                if (value > 1)
                {
                    passed.Add(value & 1);
                    continue;
                }

                EndRun();
                Ac((zeros << 4) | 1);
                Bits(block[k] > 0 ? 1 : 0, 1);
                passed.ForEach(bit => Bits(bit, 1));
                passed.Clear();
                zeros = 0;
            }

            if (zeros > 0 || passed.Count > 0)
            {
                _corrections.AddRange(passed);
                CountBlock();
            }
        }

        public void Restart(int number)
        {
            End();
            output.AddRange([0xFF, (byte)(0xD0 + number)]);
            _predictions.Clear();
        }

        /// <summary>Ends the run and fills the last byte with ones (T.81, F.1.2.3).</summary>
        public void End()
        {
            EndRun();
            while (_count > 0)
            {
                Bits(1, 1);
            }
        }

        private static int Size(int value) => 32 - BitOperations.LeadingZeroCount((uint)Math.Abs(value));

        private void Magnitude(int value, int size) => Bits(value < 0 ? value + (1 << size) - 1 : value, size);

        private void CountBlock()
        {
            if (++_run == short.MaxValue)
            {
                EndRun();
            }
        }

        private void EndRun()
        {
            if (_run > 0)
            {
                var size = Size(_run) - 1;
                Ac(size << 4);
                Bits(_run - (1 << size), size);
                _run = 0;
            }

            _corrections.ForEach(bit => Bits(bit, 1));
            _corrections.Clear();
        }

        private void Ac(int symbol)
        {
            var place = reversed && _acTable == 0 ? 255 - symbol : (symbol + _acTable) % 256;
            if (place < ShortCodes)
            {
                Bits(place, 8);
            }
            else
            {
                Bits((ShortCodes << 1) + place - ShortCodes, 9);
            }
        }
    }
}
