namespace Maviray.Pdf.Imaging;

/// <summary>
/// Smooths the edges between a WebP's blocks (RFC 6386, section 15), a row of macroblocks at a time. It changes up to three lines
/// of the row above, so that row is finished then.
/// </summary>
internal sealed class Vp8LoopFilter(Vp8FrameHeader header, Vp8Plane luma, Vp8Plane blue, Vp8Plane red, int columns)
{
    private readonly int[] _levels = new int[columns];
    private readonly bool[] _hasInside = new bool[columns];

    /// <summary>Says how a macroblock of the row is filtered: not inside, where it is predicted as a whole and nothing is added
    /// to that.</summary>
    public void Set(int column, Vp8Macroblock macroblock)
    {
        _levels[column] = header.FilterLevel(macroblock.Segment, macroblock.HasSubblocks);
        _hasInside[column] = macroblock.HasSubblocks || macroblock.Coded != 0;
    }

    /// <summary>Filters the planes' last row of macroblocks, each from the left: its left edge, the edges inside it that go down,
    /// its top edge, and those that go across.</summary>
    public void Filter(bool hasAbove)
    {
        for (var column = 0; column < columns; column++)
        {
            if (_levels[column] == 0)
            {
                continue;
            }

            var limits = Limits.Of(_levels[column], header.Sharpness);
            FilterEdges(column > 0, column, limits, false);
            FilterEdges(hasAbove, column, limits, true);
        }
    }

    private void FilterEdges(bool hasOuter, int column, Limits limits, bool across)
    {
        if (header.UsesSimpleFilter)
        {
            var (at, step, along) = Edge(luma, 16, column, across);
            for (var i = hasOuter ? 0 : 4; i < (_hasInside[column] ? 16 : 4); i += 4)
            {
                FilterSimply(luma.Samples, at + (i * step), step, along, i == 0 ? limits.Outer : limits.Inner);
            }

            return;
        }

        FilterPlane(luma, 16, hasOuter, column, limits, across);
        FilterPlane(blue, 8, hasOuter, column, limits, across);
        FilterPlane(red, 8, hasOuter, column, limits, across);
    }

    private void FilterPlane(Vp8Plane plane, int size, bool hasOuter, int column, Limits limits, bool across)
    {
        var (at, step, along) = Edge(plane, size, column, across);
        if (hasOuter)
        {
            FilterOuter(plane.Samples, at, step, along, size, limits);
        }

        for (var i = 4; _hasInside[column] && i < size; i += 4)
        {
            FilterInner(plane.Samples, at + (i * step), step, along, size, limits);
        }
    }

    // Where a macroblock starts, the step from one side of its edges to the other, and the one along them.
    private static (int At, int Step, int Along) Edge(Vp8Plane plane, int size, int column, bool across) =>
        across
            ? (plane.LastRow + (column * size), plane.Stride, 1)
            : (plane.LastRow + (column * size), 1, plane.Stride);

    // Section 15.2.
    private static void FilterSimply(byte[] samples, int at, int step, int along, int limit)
    {
        for (var i = 0; i < 16; i++, at += along)
        {
            if (Difference(samples, at, step) <= limit)
            {
                Adjust(samples, at, step, true);
            }
        }
    }

    // The edge between two macroblocks (section 15.3).
    private static void FilterOuter(byte[] samples, int at, int step, int along, int count, Limits limits)
    {
        for (var i = 0; i < count; i++, at += along)
        {
            if (!IsSmooth(samples, at, step, limits.Outer, limits.Inside))
            {
                continue;
            }

            if (VariesMuch(samples, at, step, limits.Variance))
            {
                Adjust(samples, at, step, true);
                continue;
            }

            var weight = Held(Held(samples[at - (2 * step)] - samples[at + step]) + (3 * (samples[at] - samples[at - step])));
            Move(samples, at - step, at, ((27 * weight) + 63) >> 7);
            Move(samples, at - (2 * step), at + step, ((18 * weight) + 63) >> 7);
            Move(samples, at - (3 * step), at + (2 * step), ((9 * weight) + 63) >> 7);
        }
    }

    // An edge inside a macroblock (section 15.3).
    private static void FilterInner(byte[] samples, int at, int step, int along, int count, Limits limits)
    {
        for (var i = 0; i < count; i++, at += along)
        {
            if (!IsSmooth(samples, at, step, limits.Inner, limits.Inside))
            {
                continue;
            }

            var varies = VariesMuch(samples, at, step, limits.Variance);
            var change = Adjust(samples, at, step, varies);
            if (!varies)
            {
                Move(samples, at - (2 * step), at + step, (change + 1) >> 1);
            }
        }
    }

    // Brings the two samples at the edge closer, and gives by how much the one after it changed.
    private static int Adjust(byte[] samples, int at, int step, bool usesOuter)
    {
        var outer = usesOuter ? Held(samples[at - (2 * step)] - samples[at + step]) : 0;
        var change = Held(outer + (3 * (samples[at] - samples[at - step])));
        var after = Math.Min(change + 4, 127) >> 3;
        samples[at - step] = Vp8Transforms.Clamp(samples[at - step] + (Math.Min(change + 3, 127) >> 3));
        samples[at] = Vp8Transforms.Clamp(samples[at] - after);
        return after;
    }

    private static void Move(byte[] samples, int before, int after, int change)
    {
        samples[before] = Vp8Transforms.Clamp(samples[before] + change);
        samples[after] = Vp8Transforms.Clamp(samples[after] - change);
    }

    // The difference between the two samples at the edge, and that of their neighbours.
    private static int Difference(byte[] samples, int at, int step) =>
        (Apart(samples, at - step, at) * 2) + (Apart(samples, at - (2 * step), at + step) / 2);

    private static bool IsSmooth(byte[] samples, int at, int step, int edge, int inside) =>
        Difference(samples, at, step) <= edge
        && Apart(samples, at - (4 * step), at - (3 * step)) <= inside
        && Apart(samples, at - (3 * step), at - (2 * step)) <= inside
        && Apart(samples, at - (2 * step), at - step) <= inside
        && Apart(samples, at + (3 * step), at + (2 * step)) <= inside
        && Apart(samples, at + (2 * step), at + step) <= inside
        && Apart(samples, at + step, at) <= inside;

    private static bool VariesMuch(byte[] samples, int at, int step, int limit) =>
        Apart(samples, at - (2 * step), at - step) > limit || Apart(samples, at + step, at) > limit;

    private static int Apart(byte[] samples, int one, int other) => Math.Abs(samples[one] - samples[other]);

    // To what fits in a signed byte.
    private static int Held(int value) => Math.Clamp(value, -128, 127);

    // How different the samples may be: across a macroblock's edge and an edge inside it, and beside either; and where they vary
    // too much for more than the nearest two to change (sections 15.2 and 15.3).
    private readonly record struct Limits(int Outer, int Inner, int Inside, int Variance)
    {
        public static Limits Of(int level, int sharpness)
        {
            var inside = level;
            if (sharpness > 0)
            {
                inside = Math.Min(level >> (sharpness > 4 ? 2 : 1), 9 - sharpness);
            }

            inside = Math.Max(inside, 1);
            return new Limits(((level + 2) * 2) + inside, (level * 2) + inside, inside, level >= 40 ? 2 : level >= 15 ? 1 : 0);
        }
    }
}
