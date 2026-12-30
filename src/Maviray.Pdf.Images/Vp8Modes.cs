namespace Maviray.Pdf.Imaging;

/// <summary>Reads each macroblock's segment, its mark and its modes from the first partition (RFC 6386, sections 9.3, 9.11 and
/// 11).</summary>
internal sealed class Vp8Modes(Vp8FrameHeader header, int columns)
{
    // The modes of the subblocks above and to the left, which decide how the next is written. Outside the image, they are DC.
    private readonly Vp8Mode[] _above = new Vp8Mode[4 * columns];
    private readonly Vp8Mode[] _left = new Vp8Mode[4];

    /// <summary>Starts a row of macroblocks.</summary>
    public void StartRow() => Array.Clear(_left);

    /// <summary>Reads the next macroblock's.</summary>
    public void Read(ref Vp8BoolReader bits, int column, Vp8Macroblock macroblock)
    {
        if (header.HasSegmentMap)
        {
            var probabilities = header.SegmentProbabilities;
            macroblock.Segment = bits.Read(probabilities[0])
                ? bits.Read(probabilities[2]) ? 3 : 2
                : bits.Read(probabilities[1]) ? 1 : 0;
        }

        macroblock.IsSkipped = header.SkipProbability is { } probability && bits.Read(probability);
        macroblock.Luma = ReadLuma(ref bits);
        var above = _above.AsSpan(4 * column, 4);
        if (macroblock.HasSubblocks)
        {
            for (var i = 0; i < macroblock.Subblocks.Length; i++)
            {
                macroblock.Subblocks[i] = above[i % 4] = _left[i / 4] = ReadSubblock(ref bits, above[i % 4], _left[i / 4]);
            }
        }
        else
        {
            above.Fill(macroblock.Luma);
            _left.AsSpan().Fill(macroblock.Luma);
        }

        macroblock.Chroma = ReadChroma(ref bits);
    }

    private static Vp8Mode ReadLuma(ref Vp8BoolReader bits)
    {
        if (!bits.Read(145))
        {
            return Vp8Mode.Subblocks;
        }

        return bits.Read(156)
            ? bits.Read(128) ? Vp8Mode.TrueMotion : Vp8Mode.Horizontal
            : bits.Read(163) ? Vp8Mode.Vertical : Vp8Mode.Dc;
    }

    private static Vp8Mode ReadChroma(ref Vp8BoolReader bits)
    {
        if (!bits.Read(142))
        {
            return Vp8Mode.Dc;
        }

        return !bits.Read(114) ? Vp8Mode.Vertical : bits.Read(183) ? Vp8Mode.TrueMotion : Vp8Mode.Horizontal;
    }

    private static Vp8Mode ReadSubblock(ref Vp8BoolReader bits, Vp8Mode above, Vp8Mode left)
    {
        var at = ((10 * (int)above) + (int)left) * Vp8Tables.ModeProbabilities;
        var probabilities = Vp8Tables.SubblockModes.Slice(at, Vp8Tables.ModeProbabilities);
        var node = 0;
        do
        {
            node = Vp8Tables.ModeTree[node + (bits.Read(probabilities[node / 2]) ? 1 : 0)];
        }
        while (node > 0);

        return (Vp8Mode)(-node);
    }
}
