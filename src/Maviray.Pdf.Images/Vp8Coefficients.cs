namespace Maviray.Pdf.Imaging;

/// <summary>Reads each macroblock's coefficients, and multiplies them by their quantizers (RFC 6386, sections 13 and
/// 14.1).</summary>
internal sealed class Vp8Coefficients(Vp8FrameHeader header, int columns)
{
    // The types of block, whose probabilities differ. The first is luma's after a second-order block, which has its DCs.
    private const int LumaWithoutDc = 0;
    private const int SecondOrder = 1;
    private const int Chroma = 2;
    private const int Luma = 3;

    // Beside a macroblock are 4 blocks of luma, 2 of each chroma, and the last second-order one.
    private const int Beside = 9;
    private const int BesideSecondOrder = 8;

    private const int BandLength = Vp8Tables.Contexts * Vp8Tables.TokenProbabilities;

    // Whether the blocks above and to the left have coefficients, which decides how the next is written.
    private readonly bool[] _above = new bool[Beside * columns];
    private readonly bool[] _left = new bool[Beside];
    private readonly short[] _secondOrder = new short[Vp8Macroblock.BlockLength];

    /// <summary>Starts a row of macroblocks.</summary>
    public void StartRow() => Array.Clear(_left);

    /// <summary>Reads the next macroblock's coefficients, for the segment and the luma mode that it has.</summary>
    public void Read(ref Vp8BoolReader bits, int column, Vp8Macroblock macroblock)
    {
        var above = _above.AsSpan(Beside * column, Beside);
        var hasSubblocks = macroblock.HasSubblocks;
        macroblock.Coded = 0;
        if (macroblock.IsSkipped)
        {
            // A macroblock of subblocks has no second-order block, so the last one's counts on.
            var count = hasSubblocks ? BesideSecondOrder : Beside;
            above[..count].Clear();
            _left.AsSpan(0, count).Clear();
            return;
        }

        var coefficients = macroblock.Coefficients;
        Array.Clear(coefficients);
        var quantizers = header.Quantizers(macroblock.Segment);
        if (!hasSubblocks)
        {
            Array.Clear(_secondOrder);
            ref var up = ref above[BesideSecondOrder];
            ref var back = ref _left[BesideSecondOrder];
            up = back = ReadBlock(ref bits, SecondOrder, up, back, _secondOrder, quantizers[2], quantizers[3]);
            if (up)
            {
                macroblock.Coded = Vp8Transforms.SpreadDc(_secondOrder, coefficients);
            }
        }

        for (var i = 0; i < Vp8Macroblock.Blocks; i++)
        {
            var isLuma = i < 16;
            var type = !isLuma ? Chroma : hasSubblocks ? Luma : LumaWithoutDc;
            ref var up = ref above[isLuma ? i % 4 : 4 + (((i - 16) / 4) * 2) + (i % 2)];
            ref var back = ref _left[isLuma ? i / 4 : 4 + (((i - 16) / 4) * 2) + (i / 2 % 2)];
            var block = coefficients.AsSpan(i * Vp8Macroblock.BlockLength, Vp8Macroblock.BlockLength);
            up = back = ReadBlock(ref bits, type, up, back, block, quantizers[isLuma ? 0 : 4], quantizers[isLuma ? 1 : 5]);
            macroblock.Coded |= up ? 1 << i : 0;
        }
    }

    // Reads a block, and gives whether it has coefficients. Sixteen zeros that are written out count, unlike none.
    private bool ReadBlock(ref Vp8BoolReader bits, int type, bool above, bool left, Span<short> block, int dc, int ac)
    {
        ReadOnlySpan<byte> tokens = header.Tokens.AsSpan(type * Vp8Tables.Bands * BandLength, Vp8Tables.Bands * BandLength);
        var position = type == LumaWithoutDc ? 1 : 0;
        var context = (above ? 1 : 0) + (left ? 1 : 0);
        var probabilities = At(tokens, position, context);
        if (!bits.Read(probabilities[0]))
        {
            return false;
        }

        while (true)
        {
            // No end can follow a zero, so it isn't asked for.
            while (!bits.Read(probabilities[1]))
            {
                if (++position == Vp8Macroblock.BlockLength)
                {
                    return true;
                }

                probabilities = At(tokens, position, 0);
            }

            var size = ReadSize(ref bits, probabilities);
            var value = bits.ReadBit() ? -size : size;
            block[Vp8Tables.ZigZag[position]] = (short)(value * (position == 0 ? dc : ac));
            if (++position == Vp8Macroblock.BlockLength)
            {
                return true;
            }

            probabilities = At(tokens, position, Math.Min(size, 2));
            if (!bits.Read(probabilities[0]))
            {
                return true;
            }
        }
    }

    private static ReadOnlySpan<byte> At(ReadOnlySpan<byte> tokens, int position, int context) =>
        tokens.Slice((Vp8Tables.BandOf[position] * BandLength) + (context * Vp8Tables.TokenProbabilities), Vp8Tables.TokenProbabilities);

    // The size of a coefficient that isn't 0 (section 13.2).
    private static int ReadSize(ref Vp8BoolReader bits, ReadOnlySpan<byte> probabilities)
    {
        if (!bits.Read(probabilities[2]))
        {
            return 1;
        }

        if (!bits.Read(probabilities[3]))
        {
            return !bits.Read(probabilities[4]) ? 2 : bits.Read(probabilities[5]) ? 4 : 3;
        }

        int category;
        if (!bits.Read(probabilities[6]))
        {
            category = bits.Read(probabilities[7]) ? 1 : 0;
        }
        else if (!bits.Read(probabilities[8]))
        {
            category = bits.Read(probabilities[9]) ? 3 : 2;
        }
        else
        {
            category = bits.Read(probabilities[10]) ? 5 : 4;
        }

        var more = 0;
        foreach (var probability in Vp8Tables.CategoryBits(category))
        {
            more = (more << 1) | (bits.Read(probability) ? 1 : 0);
        }

        return Vp8Tables.CategoryBase[category] + more;
    }
}
