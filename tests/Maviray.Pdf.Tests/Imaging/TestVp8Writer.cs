using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Writes a key frame of VP8 from its header's values and its macroblocks' modes and coefficients (P4.12 plan, Task 2), by
/// RFC 6386, sections 7 to 14 and 19. It takes the modes and coefficients as they are, and has no picture to compress.
/// </summary>
internal sealed record TestVp8Writer(int Width, int Height)
{
    // Its size has 19 bits.
    private const int LongestFirstPartition = (1 << 19) - 1;

    private static readonly int[] NoDeltas = new int[5];

    /// <summary>The version, 0 to 3, which says what the reconstruction could leave out.</summary>
    public int Version { get; init; }

    /// <summary>Whether the bits that a WebP's reader ignores are set: the scaling, the colour space and the clamping.</summary>
    public bool SetsIgnoredBits { get; init; }

    public TestVp8Segments? Segments { get; init; }

    public bool UsesSimpleFilter { get; init; }

    public int FilterLevel { get; init; } = 20;

    public int Sharpness { get; init; }

    /// <summary>What the filter's level gains by the macroblock's reference frame, of which a key frame's is the first.</summary>
    public int[]? ReferenceDeltas { get; init; }

    /// <summary>What the filter's level gains by the macroblock's mode: the first is for subblocks.</summary>
    public int[]? ModeDeltas { get; init; }

    /// <summary>The number of partitions after the first: 1, 2, 4 or 8.</summary>
    public int PartitionCount { get; init; } = 1;

    public int Quantizer { get; init; } = 40;

    /// <summary>What the index gains for luma's DC, the second-order DC and AC, and chroma's DC and AC.</summary>
    public int[] QuantizerDeltas { get; init; } = NoDeltas;

    /// <summary>The new value of each probability of a coefficient, by its index, or null.</summary>
    public Func<int, byte?> TokenUpdates { get; init; } = _ => null;

    /// <summary>The probability that a macroblock isn't marked as without coefficients, or null for no such marks.</summary>
    public int? SkipProbability { get; init; } = 200;

    /// <summary>Each macroblock's segment. The macroblocks count from the top left, in rows.</summary>
    public Func<int, int> Segment { get; init; } = _ => 0;

    /// <summary>Whether a macroblock is marked as without coefficients.</summary>
    public Func<int, bool> IsSkipped { get; init; } = _ => false;

    public Func<int, Vp8Mode> Luma { get; init; } = _ => Vp8Mode.Dc;

    public Func<int, Vp8Mode> Chroma { get; init; } = _ => Vp8Mode.Dc;

    /// <summary>The mode of each subblock of a macroblock whose luma has <see cref="Vp8Mode.Subblocks"/>.</summary>
    public Func<int, int, Vp8Mode> Subblock { get; init; } = (_, _) => Vp8Mode.Dc;

    /// <summary>
    /// The quantized coefficients of a macroblock's block, in the order they are stored: 16 blocks of luma, 4 of blue
    /// chroma, 4 of red, and the second-order one. An array's length says where the block ends, so one shorter than 16 can't
    /// end in 0. The first of a luma block counts only in a macroblock of subblocks.
    /// </summary>
    public Func<int, int, int[]> Coefficients { get; init; } = (_, _) => [];

    private int Columns => (Width + 15) / 16;

    private int Rows => (Height + 15) / 16;

    /// <summary>The data of a <c>VP8 </c> chunk.</summary>
    public byte[] Build()
    {
        var (first, others) = Partitions();
        return Join(first, others);
    }

    /// <summary>The data of a <c>VP8 </c> chunk of these partitions.</summary>
    public byte[] Join(byte[] first, params byte[][] others)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(first.Length, LongestFirstPartition);
        var data = TestWebP.LossyHeader(Width, Height, Version, first.Length);
        if (SetsIgnoredBits)
        {
            data[7] |= 0x40;
            data[9] |= 0xC0;
        }

        var sizes = others[..^1].SelectMany(other => new[] { (byte)other.Length, (byte)(other.Length >> 8), (byte)(other.Length >> 16) });
        return [.. data, .. first, .. sizes, .. others.SelectMany(other => other)];
    }

    /// <summary>The partition of the header and the modes, and those of the coefficients.</summary>
    public (byte[] First, byte[][] Others) Partitions()
    {
        var first = new TestVp8BoolWriter();
        var tokens = PutHeader(first);
        TestVp8BoolWriter[] others = [.. Enumerable.Range(0, PartitionCount).Select(_ => new TestVp8BoolWriter())];
        var modesAbove = new Vp8Mode[4 * Columns];
        var codedAbove = new bool[9 * Columns];
        for (var row = 0; row < Rows; row++)
        {
            var (modesLeft, codedLeft) = (new Vp8Mode[4], new bool[9]);
            for (var column = 0; column < Columns; column++)
            {
                var index = (row * Columns) + column;
                PutModes(first, index, modesAbove.AsSpan(4 * column, 4), modesLeft);
                PutCoefficients(others[row % PartitionCount], tokens, index, codedAbove.AsSpan(9 * column, 9), codedLeft);
            }
        }

        return (first.ToArray(), [.. others.Select(other => other.ToArray())]);
    }

    // The frame's header (sections 9.2 to 9.11, in 19.2's order). It gives the probabilities of the coefficients.
    private byte[] PutHeader(TestVp8BoolWriter writer)
    {
        writer.Put(SetsIgnoredBits);
        writer.Put(SetsIgnoredBits);
        writer.Put(Segments is not null);
        if (Segments is { } segments)
        {
            writer.Put(segments.Probabilities is not null);
            writer.Put(segments.Quantizers is not null);
            if (segments is { Quantizers: { } quantizers, FilterLevels: { } levels })
            {
                writer.Put(segments.Absolute);
                PutEach(writer, quantizers, 7);
                PutEach(writer, levels, 6);
            }

            foreach (var probability in segments.Probabilities ?? [])
            {
                writer.Put(probability is not null);
                writer.PutNumber(probability ?? 0, probability is null ? 0 : 8);
            }
        }

        writer.Put(UsesSimpleFilter);
        writer.PutNumber(FilterLevel, 6);
        writer.PutNumber(Sharpness, 3);
        writer.Put(ReferenceDeltas is not null);
        if (ReferenceDeltas is not null)
        {
            writer.Put(ModeDeltas is not null);
            if (ModeDeltas is not null)
            {
                PutEach(writer, ReferenceDeltas, 6);
                PutEach(writer, ModeDeltas, 6);
            }
        }

        writer.PutNumber(int.Log2(PartitionCount), 2);
        writer.PutNumber(Quantizer, 7);
        PutEach(writer, QuantizerDeltas, 4);
        writer.Put(!SetsIgnoredBits);

        var tokens = Vp8Tables.DefaultTokens.ToArray();
        for (var i = 0; i < tokens.Length; i++)
        {
            var update = TokenUpdates(i);
            writer.Put(Vp8Tables.TokenUpdates[i], update is not null);
            if (update is { } probability)
            {
                writer.PutNumber(probability, 8);
                tokens[i] = probability;
            }
        }

        writer.Put(SkipProbability is not null);
        writer.PutNumber(SkipProbability ?? 0, SkipProbability is null ? 0 : 8);
        return tokens;
    }

    private static void PutEach(TestVp8BoolWriter writer, int[] values, int bits)
    {
        foreach (var value in values)
        {
            writer.PutSigned(value, bits);
        }
    }

    // A macroblock's segment, its mark, and its modes (sections 10 and 11, in 19.3's order).
    private void PutModes(TestVp8BoolWriter writer, int index, Span<Vp8Mode> above, Vp8Mode[] left)
    {
        if (Segments?.Probabilities is { } probabilities)
        {
            var segment = Segment(index);
            writer.Put(probabilities[0] ?? 255, segment > 1);
            writer.Put(probabilities[segment > 1 ? 2 : 1] ?? 255, (segment & 1) != 0);
        }

        if (SkipProbability is { } probability)
        {
            writer.Put(probability, IsSkipped(index));
        }

        var luma = Luma(index);
        writer.Put(145, luma != Vp8Mode.Subblocks);
        if (luma == Vp8Mode.Subblocks)
        {
            for (var i = 0; i < 16; i++)
            {
                var mode = Subblock(index, i);
                var at = ((10 * (int)above[i % 4]) + (int)left[i / 4]) * Vp8Tables.ModeProbabilities;
                PutMode(writer, Vp8Tables.SubblockModes.Slice(at, Vp8Tables.ModeProbabilities), 0, mode);
                above[i % 4] = left[i / 4] = mode;
            }
        }
        else
        {
            var across = luma is Vp8Mode.Horizontal or Vp8Mode.TrueMotion;
            writer.Put(156, across);
            writer.Put(across ? 128 : 163, luma is Vp8Mode.TrueMotion or Vp8Mode.Vertical);
            above.Fill(luma);
            left.AsSpan().Fill(luma);
        }

        var chroma = Chroma(index);
        writer.Put(142, chroma != Vp8Mode.Dc);
        if (chroma != Vp8Mode.Dc)
        {
            writer.Put(114, chroma != Vp8Mode.Vertical);
            if (chroma != Vp8Mode.Vertical)
            {
                writer.Put(183, chroma == Vp8Mode.TrueMotion);
            }
        }
    }

    // Goes down the tree from a node to a mode's leaf, and writes the way there.
    private static bool PutMode(TestVp8BoolWriter writer, ReadOnlySpan<byte> probabilities, int node, Vp8Mode mode)
    {
        for (var bit = 0; bit < 2; bit++)
        {
            if (Leads(Vp8Tables.ModeTree[node + bit], mode))
            {
                writer.Put(probabilities[node / 2], bit == 1);
                var next = Vp8Tables.ModeTree[node + bit];
                return next <= 0 || PutMode(writer, probabilities, next, mode);
            }
        }

        throw new ArgumentOutOfRangeException(nameof(mode));
    }

    private static bool Leads(int node, Vp8Mode mode) =>
        node <= 0 ? -node == (int)mode : Leads(Vp8Tables.ModeTree[node], mode) || Leads(Vp8Tables.ModeTree[node + 1], mode);

    // A macroblock's blocks (section 13). Which blocks above and to the left have coefficients decides how each is written.
    private void PutCoefficients(TestVp8BoolWriter writer, byte[] tokens, int index, Span<bool> above, bool[] left)
    {
        var hasSubblocks = Luma(index) == Vp8Mode.Subblocks;
        if (SkipProbability is not null && IsSkipped(index))
        {
            var count = hasSubblocks ? 8 : 9;
            above[..count].Clear();
            left.AsSpan(0, count).Clear();
            return;
        }

        if (!hasSubblocks)
        {
            above[8] = left[8] = PutBlock(writer, tokens, 1, Context(above[8], left[8]), 0, Coefficients(index, 24));
        }

        for (var i = 0; i < 16; i++)
        {
            ref var up = ref above[i % 4];
            ref var back = ref left[i / 4];
            up = back = PutBlock(writer, tokens, hasSubblocks ? 3 : 0, Context(up, back), hasSubblocks ? 0 : 1, Coefficients(index, i));
        }

        for (var i = 0; i < 8; i++)
        {
            var plane = 4 + (2 * (i / 4));
            ref var up = ref above[plane + (i % 2)];
            ref var back = ref left[plane + (i / 2 % 2)];
            up = back = PutBlock(writer, tokens, 2, Context(up, back), 0, Coefficients(index, 16 + i));
        }
    }

    private static int Context(bool above, bool left) => (above ? 1 : 0) + (left ? 1 : 0);

    // Whether the block has coefficients: zeros that are written out count.
    private static bool PutBlock(TestVp8BoolWriter writer, byte[] tokens, int type, int context, int first, int[] values)
    {
        var afterZero = false;
        for (var i = first; i < 16; i++)
        {
            var at = ((((type * Vp8Tables.Bands) + Vp8Tables.BandOf[i]) * Vp8Tables.Contexts) + context) * Vp8Tables.TokenProbabilities;
            if (!afterZero)
            {
                writer.Put(tokens[at], i < values.Length);
                if (i >= values.Length)
                {
                    return i > first;
                }
            }

            var value = values[i];
            var size = Math.Abs(value);
            writer.Put(tokens[at + 1], size > 0);
            afterZero = size == 0;
            context = Math.Min(size, 2);
            if (size > 0)
            {
                PutSize(writer, tokens.AsSpan(at, Vp8Tables.TokenProbabilities), size);
                writer.Put(value < 0);
            }
        }

        return true;
    }

    private static void PutSize(TestVp8BoolWriter writer, ReadOnlySpan<byte> tokens, int size)
    {
        writer.Put(tokens[2], size > 1);
        if (size == 1)
        {
            return;
        }

        writer.Put(tokens[3], size > 4);
        if (size <= 4)
        {
            writer.Put(tokens[4], size > 2);
            if (size > 2)
            {
                writer.Put(tokens[5], size == 4);
            }

            return;
        }

        var category = 5;
        while (size < Vp8Tables.CategoryBase[category])
        {
            category--;
        }

        writer.Put(tokens[6], category > 1);
        if (category > 1)
        {
            writer.Put(tokens[8], category > 3);
        }

        writer.Put(tokens[category < 2 ? 7 : category < 4 ? 9 : 10], (category & 1) != 0);
        var bits = Vp8Tables.CategoryBits(category);
        for (var i = 0; i < bits.Length; i++)
        {
            writer.Put(bits[i], (((size - Vp8Tables.CategoryBase[category]) >> (bits.Length - 1 - i)) & 1) != 0);
        }
    }
}
