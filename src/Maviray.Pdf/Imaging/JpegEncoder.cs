using System.Numerics;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Writes an image's samples as a baseline JPEG (spec JE-01 and JE-02), from ITU-T T.81: one scan, without restart
/// intervals, with Huffman tables made for the image. The same samples give the same bytes on every platform, since all of it
/// is done in integers.
/// </summary>
internal sealed class JpegEncoder
{
    private const int LargestSide = 65_535;

    // More than everything in the file but the scan's data: four components, two quantization and four Huffman tables.
    private const int SegmentBytes = 1_024;

    // AC symbols of their own (T.81, F.1.2.2.1): a run of over 15 zeros starts with one or more of 16, and the zeros at a
    // block's end are one symbol.
    private const int SixteenZeros = 0xF0;
    private const int EndOfBlock = 0x00;

    // The factors of the colour conversion have 16 fractional bits.
    private const int ColourBits = 16;

    private readonly int _width;
    private readonly int _height;
    private readonly int _channels;
    private readonly Component[] _components;

    // By the number that a component's Table gives: 0 for grey, Y and CMYK, and 1 for Cb and Cr.
    private readonly ushort[][] _quantizers;

    // Quantized, 64 a block in zigzag order, and the blocks in the order that the scan sends them. The only buffer of the
    // image's size beside the file itself, which is held twice at the end: as it was written, and as it is returned.
    private readonly short[] _coefficients;

    private readonly (HuffmanTable Dc, HuffmanTable Ac)[] _tables;
    private readonly int _mcusWide;
    private readonly int _mcusHigh;

    private JpegEncoder(int width, int height, int channels, (int Horizontal, int Vertical) lumaFactors, int quality)
    {
        (_width, _height, _channels) = (width, height, channels);
        _components = channels == 3
            ? [new(lumaFactors.Horizontal, lumaFactors.Vertical, 0), new(1, 1, 1), new(1, 1, 1)]
            : [.. Enumerable.Repeat(new Component(1, 1, 0), channels)];
        _quantizers = channels == 3
            ? [JpegQuantizers.Luminance(quality), JpegQuantizers.Chrominance(quality)]
            : [JpegQuantizers.Luminance(quality)];
        _tables = [.. _quantizers.Select(_ => (new HuffmanTable(), new HuffmanTable()))];
        _mcusWide = CeilingOf(width, 8 * lumaFactors.Horizontal);
        _mcusHigh = CeilingOf(height, 8 * lumaFactors.Vertical);
        var blocks = (long)_mcusWide * _mcusHigh * _components.Sum(component => component.Blocks);
        _coefficients = new short[blocks * InverseDct.BlockSize];
    }

    /// <summary>
    /// The JPEG of an image's <paramref name="samples"/>, its rows from the top, each pixel's together: grey, RGB, or CMYK as
    /// Adobe stores it, inverted. This is what <see cref="JpegSamples.CopyRow"/> gives.
    /// </summary>
    /// <param name="samples">The samples, <paramref name="width"/> by <paramref name="height"/> by <paramref name="channels"/>.</param>
    /// <param name="width">The pixels across, 1 to 65,535.</param>
    /// <param name="height">The pixels down, 1 to 65,535.</param>
    /// <param name="channels">1 for grey, 3 for RGB, 4 for CMYK.</param>
    /// <param name="lumaFactors">
    /// Y's sampling factors, 1 or 2 each, where Cb and Cr have 1 by 1: 2 by 2 is 4:2:0. 1 by 1 for grey and CMYK. See
    /// <see cref="JpegSamples.LumaFactors"/>.
    /// </param>
    /// <param name="quality">1 to 100. Unlike in RFC 2435, 100 isn't 99: it divides by 1 throughout.</param>
    /// <exception cref="ArgumentOutOfRangeException">An argument isn't one of those values.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="samples"/> isn't as long as the image, or <paramref name="lumaFactors"/> aren't 1 by 1 without three
    /// channels.
    /// </exception>
    public static byte[] Encode(
        ReadOnlySpan<byte> samples,
        int width,
        int height,
        int channels,
        (int Horizontal, int Vertical) lumaFactors,
        int quality)
    {
        CheckSizeAndQuality(width, height, quality);
        if (channels is not (1 or 3 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(channels), channels, "An image has 1, 3 or 4 channels.");
        }

        if (lumaFactors is not (1 or 2, 1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(lumaFactors), lumaFactors, "Y's sampling factors are 1 or 2.");
        }

        if (channels != 3 && lumaFactors != (1, 1))
        {
            throw new ArgumentException("Only RGB has chroma to subsample.", nameof(lumaFactors));
        }

        if (samples.Length != (long)width * height * channels)
        {
            throw new ArgumentException($"The image is {(long)width * height * channels} samples, not {samples.Length}.", nameof(samples));
        }

        var encoder = new JpegEncoder(width, height, channels, lumaFactors, quality);
        encoder.Transform(samples, null);
        return encoder.Write();
    }

    /// <summary>
    /// The JPEG of an image's luma and chroma as they are, at 4:2:0. <paramref name="read"/> is asked for each row once: 16 of
    /// luma, then the 8 of blue chroma that go with them, then those of red, and so on from the top.
    /// </summary>
    /// <param name="read">Gives the rows.</param>
    /// <param name="width">The pixels across, 1 to 65,535.</param>
    /// <param name="height">The pixels down, 1 to 65,535.</param>
    /// <param name="quality">1 to 100, as for the samples of an image.</param>
    /// <exception cref="ArgumentNullException"><paramref name="read"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An argument isn't one of those values.</exception>
    public static byte[] Encode(PlaneRow read, int width, int height, int quality)
    {
        ArgumentNullException.ThrowIfNull(read);
        CheckSizeAndQuality(width, height, quality);
        var encoder = new JpegEncoder(width, height, 3, (2, 2), quality);
        encoder.Transform([], read);
        return encoder.Write();
    }

    private static void CheckSizeAndQuality(int width, int height, int quality)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, LargestSide);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, LargestSide);
        ArgumentOutOfRangeException.ThrowIfLessThan(quality, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(quality, 100);
    }

    // From the image's samples, or, with a way to read them, from its luma and chroma.
    private void Transform(ReadOnlySpan<byte> samples, PlaneRow? read)
    {
        // What a row of MCUs takes of each component.
        byte[][] strips = read is null
            ? []
            : [.. _components.Select(component => new byte[_mcusWide * component.Blocks * InverseDct.BlockSize])];
        Span<short> block = stackalloc short[InverseDct.BlockSize];
        var next = _coefficients.AsSpan();
        for (var mcu = 0; mcu < _mcusWide * _mcusHigh; mcu++)
        {
            var (down, across) = Math.DivRem(mcu, _mcusWide);
            for (var c = 0; read is not null && across == 0 && c < _components.Length; c++)
            {
                ReadStrip(read, c, down, strips[c]);
            }

            for (var c = 0; c < _components.Length; c++)
            {
                var component = _components[c];
                for (var i = 0; i < component.Blocks; i++)
                {
                    var (row, column) = Math.DivRem(i, component.Horizontal);
                    var (left, top) = ((across * component.Horizontal) + column, (down * component.Vertical) + row);
                    if (read is null)
                    {
                        ReadBlock(samples, c, 8 * left, 8 * top, block);
                    }
                    else
                    {
                        CopyBlock(strips[c], 8 * component.Horizontal * _mcusWide, 8 * left, 8 * row, block);
                    }

                    ForwardDct.Transform(block, _quantizers[component.Table], next);
                    next = next[InverseDct.BlockSize..];
                }
            }
        }
    }

    // The rows of a component that a row of MCUs takes. Its last column and row are repeated to whole MCUs (spec JE-01).
    private void ReadStrip(PlaneRow read, int component, int mcuRow, byte[] strip)
    {
        var (luma, own) = (_components[0], _components[component]);
        var width = CeilingOf(_width * own.Horizontal, luma.Horizontal);
        var height = CeilingOf(_height * own.Vertical, luma.Vertical);
        var (stride, rows) = (8 * own.Horizontal * _mcusWide, 8 * own.Vertical);
        for (var i = 0; i < rows; i++)
        {
            var row = strip.AsSpan(i * stride, stride);
            var y = (mcuRow * rows) + i;
            if (y < height)
            {
                read(component, y, row[..width]);
                row[width..].Fill(row[width - 1]);
            }
            else
            {
                strip.AsSpan((i - 1) * stride, stride).CopyTo(row);
            }
        }
    }

    // The block whose first sample is at (left, top) of the strip, less 128 each (T.81, A.3.1).
    private static void CopyBlock(ReadOnlySpan<byte> strip, int stride, int left, int top, Span<short> block)
    {
        for (var i = 0; i < block.Length; i++)
        {
            block[i] = (short)(strip[((top + (i >> 3)) * stride) + left + (i & 7)] - 128);
        }
    }

    // The block whose first sample is at (left, top) of the component's own samples, less 128 each (T.81, A.3.1).
    private void ReadBlock(ReadOnlySpan<byte> samples, int component, int left, int top, Span<short> block)
    {
        for (var i = 0; i < block.Length; i++)
        {
            var (x, y) = (left + (i & 7), top + (i >> 3));
            block[i] = (_channels, component) switch
            {
                (3, 0) => Luma(samples, x, y),
                (3, _) => Chroma(samples, component, x, y),
                _ => (short)(samples[At(x, y) + component] - 128),
            };
        }
    }

    // JFIF 1.02: 0.299, 0.587 and 0.114.
    private short Luma(ReadOnlySpan<byte> samples, int x, int y)
    {
        var pixel = samples.Slice(At(x, y), 3);
        var sum = (19_595 * pixel[0]) + (38_470 * pixel[1]) + (7_471 * pixel[2]);
        return (short)(((sum + (1 << (ColourBits - 1))) >> ColourBits) - 128);
    }

    // JFIF 1.02: -0.168736, -0.331264 and 0.5 for Cb, and 0.5, -0.418688 and -0.081312 for Cr. The 128 it adds is what a
    // block's samples are less. The pixels that a sample covers are added up first, so their average is rounded once, a half
    // up. Pure blue's Cb and pure red's Cr come to 128, one more than a sample holds.
    private short Chroma(ReadOnlySpan<byte> samples, int component, int x, int y)
    {
        var (across, down) = (_components[0].Horizontal, _components[0].Vertical);
        var (red, green, blue) = (0, 0, 0);
        for (var row = y * down; row < (y + 1) * down; row++)
        {
            for (var column = x * across; column < (x + 1) * across; column++)
            {
                var pixel = samples.Slice(At(column, row), 3);
                (red, green, blue) = (red + pixel[0], green + pixel[1], blue + pixel[2]);
            }
        }

        var sum = component == 1
            ? (-11_058 * red) - (21_710 * green) + (32_768 * blue)
            : (32_768 * red) - (27_439 * green) - (5_329 * blue);
        var bits = ColourBits + BitOperations.Log2((uint)(across * down));
        return (short)Math.Min((sum + (1 << (bits - 1))) >> bits, 127);
    }

    // Where a pixel's samples start. Past the image's last column or row it is the last one's (spec JE-01).
    private int At(int x, int y) => ((Math.Min(y, _height - 1) * _width) + Math.Min(x, _width - 1)) * _channels;

    private byte[] Write()
    {
        CodeBlocks(data: null);
        foreach (var (dc, ac) in _tables)
        {
            dc.MakeCodes();
            ac.MakeCodes();
        }

        using var file = new MemoryStream(Capacity());
        file.Write([0xFF, 0xD8]);
        if (_channels == 4)
        {
            WriteSegment(file, 0xEE, [.. "Adobe"u8, 0, 100, 0, 0, 0, 0, 0]);
        }

        WriteSegment(file, 0xDB, [
            .. _quantizers.SelectMany((table, number) => table.Select(entry => (byte)entry).Prepend((byte)number)),
        ]);
        WriteSegment(file, 0xC0, [
            8, (byte)(_height >> 8), (byte)_height, (byte)(_width >> 8), (byte)_width,
            (byte)_channels, .. _components.SelectMany((component, i) => new[] { (byte)(i + 1), component.Factors, (byte)component.Table }),
        ]);
        WriteSegment(file, 0xC4, [
            .. _tables.SelectMany((table, number) => table.Dc.Stored((byte)number).Concat(table.Ac.Stored((byte)(0x10 | number)))),
        ]);
        WriteSegment(file, 0xDA, [
            (byte)_channels, .. _components.SelectMany((component, i) => new[] { (byte)(i + 1), (byte)(component.Table * 0x11) }),
            0, 63, 0,
        ]);
        var data = new JpegBitWriter(file);
        CodeBlocks(data);
        data.Fill();
        file.Write([0xFF, 0xD9]);
        return file.ToArray();
    }

    // Enough for the stream not to grow, which would copy the file each time. The codes give the scan's length but for the
    // zeros stuffed after bytes of FF: 0.4 % more for noise, and 3.5 % for the worst stripes tried, so a 16th is added.
    private int Capacity()
    {
        var scan = _tables.Sum(table => table.Dc.Bits + table.Ac.Bits) / 8;
        return (int)Math.Min(SegmentBytes + scan + (scan / 16), Array.MaxLength);
    }

    private static void WriteSegment(MemoryStream file, byte marker, ReadOnlySpan<byte> payload)
    {
        var length = payload.Length + 2;
        file.Write([0xFF, marker, (byte)(length >> 8), (byte)length]);
        file.Write(payload);
    }

    // T.81, F.1.2. Without data, only the symbols are counted.
    private void CodeBlocks(JpegBitWriter? data)
    {
        Span<short> predictions = stackalloc short[_components.Length];
        var next = 0;
        while (next < _coefficients.Length)
        {
            for (var c = 0; c < _components.Length; c++)
            {
                for (var i = 0; i < _components[c].Blocks; i++)
                {
                    var block = _coefficients.AsSpan(next, InverseDct.BlockSize);
                    var (dc, ac) = _tables[_components[c].Table];
                    dc.Code(0, block[0] - predictions[c], data);
                    CodeRuns(block, ac, data);
                    predictions[c] = block[0];
                    next += InverseDct.BlockSize;
                }
            }
        }
    }

    // The AC coefficients: each that isn't 0, with the zeros before it, and then the end of the block unless 63 is one.
    private static void CodeRuns(ReadOnlySpan<short> block, HuffmanTable table, JpegBitWriter? data)
    {
        var zeros = 0;
        foreach (var coefficient in block[1..])
        {
            if (coefficient == 0)
            {
                zeros++;
                continue;
            }

            for (; zeros > 15; zeros -= 16)
            {
                table.Code(SixteenZeros, 0, data);
            }

            table.Code(zeros << 4, coefficient, data);
            zeros = 0;
        }

        if (zeros > 0)
        {
            table.Code(EndOfBlock, 0, data);
        }
    }

    private static int CeilingOf(int value, int divisor) => (value + divisor - 1) / divisor;

    /// <summary>A component's sampling factors, and the number of its quantization and Huffman tables.</summary>
    private sealed record Component(int Horizontal, int Vertical, int Table)
    {
        /// <summary>Its blocks in an MCU.</summary>
        public int Blocks => Horizontal * Vertical;

        /// <summary>As the frame header holds them.</summary>
        public byte Factors => (byte)((Horizontal << 4) | Vertical);
    }

    /// <summary>A table that first counts its symbols, and then has codes for them.</summary>
    private sealed class HuffmanTable
    {
        private readonly int[] _counts = new int[256];
        private JpegHuffmanCodes? _codes;

        /// <summary>The bits that the symbols counted take in the scan: each one's code, and its value's own bits.</summary>
        public long Bits => _counts.Select((count, symbol) => (long)count * (Codes[symbol].Length + (symbol & 0x0F))).Sum();

        private JpegHuffmanCodes Codes => _codes ?? throw new InvalidOperationException("The symbols have no codes yet.");

        /// <summary>Makes the codes, once every symbol is counted.</summary>
        public void MakeCodes() => _codes = JpegHuffmanCodes.Create(_counts);

        /// <summary>The table as <c>DHT</c> holds it, its class and number first.</summary>
        public byte[] Stored(byte classAndNumber) => [classAndNumber, .. Codes.Counts, .. Codes.Symbols];

        /// <summary>
        /// Writes <paramref name="value"/> to <paramref name="data"/>: the code of the symbol made of <paramref name="run"/>
        /// and the value's length in bits, and those bits, one less for a negative one (T.81, F.1.2.1). Without data, the
        /// symbol is counted.
        /// </summary>
        public void Code(int run, int value, JpegBitWriter? data)
        {
            var length = 32 - BitOperations.LeadingZeroCount((uint)Math.Abs(value));
            var symbol = run | length;
            if (data is null)
            {
                _counts[symbol]++;
                return;
            }

            var (code, codeLength) = Codes[symbol];
            var bits = (uint)(value < 0 ? value - 1 : value) & ((1u << length) - 1);
            data.Write(((uint)code << length) | bits, codeLength + length);
        }
    }
}
