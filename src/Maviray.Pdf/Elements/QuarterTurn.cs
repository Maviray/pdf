using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Content turned a quarter and laid out turned (spec TR-03; P3.18 plan, ruling 7): left, counter-clockwise, so its text
/// reads upward, or right, clockwise, so it reads downward. The child is measured and drawn in the space with its sides
/// swapped, and the size is the child's, turned. It doesn't split: a child that doesn't fit in full doesn't fit, so the
/// element moves to the next page. So does one whose child throws because it needs more width, which is the height left on
/// the page (#288). In an item that a column would move on whole, it throws, so that the column does.
/// </summary>
internal sealed class QuarterTurn : Element
{
    /// <summary>Why a turned element doesn't fit when its content would split (P3.18 plan, ruling 10).</summary>
    internal const string KeptOnOnePage = "a turned element is kept on one page, and its content doesn't fit in the space.";

    private readonly bool _left;
    private readonly Element _child;

    /// <param name="left">Whether it turns counter-clockwise, or else clockwise.</param>
    /// <param name="child">The turned element.</param>
    public QuarterTurn(bool left, Element child)
        : base(left ? "TurnLeft" : "TurnRight")
    {
        _left = left;
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override Measurement Measure(Size available, PageContext page)
    {
        available = Space(available, page);
        Measurement measurement;
        try
        {
            measurement = _child.Measure(Turned(available), page);
        }
        catch (LayoutException error) when (error.TooNarrow is not null)
        {
            if (IsMovedOnWhole())
            {
                throw;
            }

            var (source, reason) = error.TooNarrow.Value;
            return Measurement.TooNarrow(source, new Size(error.AvailableWidth, error.AvailableHeight), reason);
        }

        if (measurement.Fit == Fit.Full && available.Height <= LayoutTolerance.Points)
        {
            // With no height to take, a picture and a box of a ratio move on rather than vanish, as one that isn't turned does
            // (P2.11 plan, ruling 9; #285). A child that takes none at its own width fits.
            var own = OwnHeights.InFull(_child, new Size(double.PositiveInfinity, available.Width), page);
            if (own is not { Width: <= LayoutTolerance.Points })
            {
                return Measurement.None(this, available, own is { } needed ? Turned(needed) : null);
            }
        }

        return measurement.Fit switch
        {
            Fit.Full => Measurement.Full(Turned(measurement.Size), this),
            Fit.Partial => Measurement.None(this, available, reason: KeptOnOnePage),

            // Content that knows why it can't fit says so, from where it is (P3.18 review, minor 1).
            _ when measurement.Reason is not null => measurement,
            _ => Measurement.None(this, available, measurement.Needed is { } needs ? Turned(needs) : null),
        };
    }

    /// <remarks>Turned left, the child's (x, y) lands at (y, H − x) in the W × H box; turned right, at (W − y, x).</remarks>
    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        available = Space(available, page);
        canvas.PushTransform(_left
            ? new Transform(0, -1, 1, 0, 0, available.Height)
            : new Transform(0, 1, -1, 0, available.Width, 0));
        var advanced = _child.Draw(Turned(available), canvas, page);
        canvas.PopTransform();
        return advanced;
    }

    public override void Reset() => _child.Reset();

    /// <summary>Tells every column above that the child is too narrow, and returns whether one moves its item on whole for it.</summary>
    private bool IsMovedOnWhole()
    {
        var movesOn = false;
        for (var above = Parent; above is not null; above = above.Parent)
        {
            movesOn |= above is Column column && column.MovesOnFor();
        }

        return movesOn;
    }

    /// <summary>
    /// The space for the child, before it is turned. On a page whose content keeps its own heights, that is the child's own
    /// height in an unbounded one, because it is drawn in that, and where the child doesn't fit in a greater one: a row draws
    /// its items at the tallest one's height, and a box of a ratio as wide as that is higher than the width (#285).
    /// </summary>
    private Size Space(Size available, PageContext page)
    {
        if (!page.KeepsOwnHeights || (double.IsFinite(available.Height) && OwnHeights.InFull(_child, Turned(available), page) is not null))
        {
            return available;
        }

        return OwnHeights.InFull(_child, new Size(double.PositiveInfinity, available.Width), page) is { } own && LayoutTolerance.Fits(own.Width, available.Height)
            ? new Size(available.Width, own.Width)
            : available;
    }

    private static Size Turned(Size size) => new(size.Height, size.Width);
}
