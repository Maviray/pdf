namespace Maviray.Pdf.Imaging;

/// <summary>What a WebP's lossy data says of the whole image, at the start of its first partition (RFC 6386, sections 9.2 to
/// 9.11). Where the text is silent or contradicts itself, it is read as libwebp's <c>dwebp</c> does (spec WP-03).</summary>
internal sealed class Vp8FrameHeader
{
    private const int Segments = 4;
    private const int LastIndex = 127;
    private const int LastLevel = 63;

    private readonly int[][] _quantizers = new int[Segments][];
    private readonly int[] _levels = new int[Segments];
    private readonly int _subblocksLevel;
    private readonly bool _isFiltered;

    /// <summary>Reads the header from the start of the first partition.</summary>
    public Vp8FrameHeader(ref Vp8BoolReader bits)
    {
        // The colour space, and whether the samples need holding to 0 to 255, which they always are.
        bits.ReadNumber(2);

        // Segments without values of their own have zeros, not the frame's values.
        int[] indices = [0, 0, 0, 0];
        int[] levels = [0, 0, 0, 0];
        var hasSegments = bits.ReadBit();
        var areAbsolute = hasSegments;
        if (hasSegments)
        {
            HasSegmentMap = bits.ReadBit();
            if (bits.ReadBit())
            {
                areAbsolute = bits.ReadBit();
                ReadEach(ref bits, indices, 7);
                ReadEach(ref bits, levels, 6);
            }

            if (HasSegmentMap)
            {
                foreach (ref var probability in SegmentProbabilities.AsSpan())
                {
                    probability = bits.ReadBit() ? bits.ReadNumber(8) : 255;
                }
            }
        }

        UsesSimpleFilter = bits.ReadBit();
        var level = bits.ReadNumber(6);
        Sharpness = bits.ReadNumber(3);

        // What the level gains by the macroblock's reference frame, of which a key frame's is the first, and by its mode, of
        // which subblocks' is the first.
        int[] byReference = [0, 0, 0, 0];
        int[] byMode = [0, 0, 0, 0];
        if (bits.ReadBit() && bits.ReadBit())
        {
            ReadEach(ref bits, byReference, 6);
            ReadEach(ref bits, byMode, 6);
        }

        PartitionCount = 1 << bits.ReadNumber(2);

        // The index for luma's AC, and what the others add to it: luma's DC, the second-order DC and AC, and chroma's.
        var index = bits.ReadNumber(7);
        int[] deltas = [0, 0, 0, 0, 0];
        ReadEach(ref bits, deltas, 4);

        _isFiltered = level > 0;
        _subblocksLevel = byMode[0];
        for (var i = 0; i < Segments; i++)
        {
            _levels[i] = (areAbsolute ? 0 : level) + levels[i] + byReference[0];
            _quantizers[i] = Quantizers((areAbsolute ? 0 : index) + indices[i], deltas);
        }

        // Whether the probabilities are kept for the next frame, which a WebP doesn't have.
        bits.ReadBit();
        for (var i = 0; i < Tokens.Length; i++)
        {
            if (bits.Read(Vp8Tables.TokenUpdates[i]))
            {
                Tokens[i] = (byte)bits.ReadNumber(8);
            }
        }

        SkipProbability = bits.ReadBit() ? bits.ReadNumber(8) : null;
    }

    /// <summary>Whether each macroblock says its segment. Otherwise all are in the first.</summary>
    public bool HasSegmentMap { get; }

    /// <summary>The probabilities that the segment is one of the first two, that it is the first of those, and that it is the
    /// first of the other two.</summary>
    public int[] SegmentProbabilities { get; } = [255, 255, 255];

    /// <summary>Whether the loop filter is the simple one, which leaves the chroma as it is.</summary>
    public bool UsesSimpleFilter { get; }

    /// <summary>How much less the loop filter changes, from 0 to 7.</summary>
    public int Sharpness { get; }

    /// <summary>The number of partitions that the rows of coefficients are dealt to: 1, 2, 4 or 8.</summary>
    public int PartitionCount { get; }

    /// <summary>The probabilities of the coefficients, in the order of <see cref="Vp8Tables.DefaultTokens"/>.</summary>
    public byte[] Tokens { get; } = Vp8Tables.DefaultTokens.ToArray();

    /// <summary>The probability that a macroblock has coefficients, or null where none says that it doesn't.</summary>
    public int? SkipProbability { get; }

    /// <summary>What the coefficients of a segment's macroblocks are multiplied by, for the DC and for the rest: luma's, then
    /// the second-order ones, then chroma's.</summary>
    public ReadOnlySpan<int> Quantizers(int segment) => _quantizers[segment];

    /// <summary>The loop filter's level for a macroblock, from 0, which filters nothing, to 63.</summary>
    public int FilterLevel(int segment, bool hasSubblocks) =>
        _isFiltered ? Math.Clamp(_levels[segment] + (hasSubblocks ? _subblocksLevel : 0), 0, LastLevel) : 0;

    // Section 14.1. The text gives no scale for the second-order and chroma ones.
    private static int[] Quantizers(int index, int[] deltas)
    {
        return
        [
            Dc(deltas[0]), Ac(0),
            Dc(deltas[1]) * 2, Math.Max(Ac(deltas[2]) * 155 / 100, 8),
            Math.Min(Dc(deltas[3]), 132), Ac(deltas[4]),
        ];

        int Dc(int delta) => Vp8Tables.DcQuantizers[Math.Clamp(index + delta, 0, LastIndex)];
        int Ac(int delta) => Vp8Tables.AcQuantizers[Math.Clamp(index + delta, 0, LastIndex)];
    }

    private static void ReadEach(ref Vp8BoolReader bits, int[] values, int count)
    {
        foreach (ref var value in values.AsSpan())
        {
            value = bits.ReadSigned(count);
        }
    }
}
