using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Bands of colour around a child, which take space as in CSS (spec L-06). The child gets the space minus the border
/// widths, and the size is the child's plus them. A space below zero is <see cref="Fit.None"/>, as for
/// <see cref="Padding"/>. On every page part it draws the child, then fills the top, bottom, left and right bands of its
/// box: the width it is drawn at, and by default the height it is drawn at, so a Row's cell is framed to the row's
/// height; without stretching, the child's height plus the top and bottom widths (P1.10 plan, ruling 3, amended by the
/// user's decision of 2026-11-24). In a <c>CornerRadius</c> chain it fills the ring between its box's rounded outline and
/// its child's, so a band of no width tapers to nothing at the corner, and the chain's last clips its child to the inner
/// outline (spec DC-01; P3.19 plan, ruling 6).
/// </summary>
internal sealed class Border : Element
{
    private readonly double _left;
    private readonly double _top;
    private readonly double _right;
    private readonly double _bottom;
    private readonly DeviceColor _color;
    private readonly Element _child;
    private readonly bool _stretch;
    private readonly Rounding? _rounding;

    /// <param name="left">The left band's width in points, zero or more and finite.</param>
    /// <param name="top">The top band's width in points, zero or more and finite.</param>
    /// <param name="right">The right band's width in points, zero or more and finite.</param>
    /// <param name="bottom">The bottom band's width in points, zero or more and finite.</param>
    /// <param name="color">The bands' colour.</param>
    /// <param name="child">The framed element.</param>
    /// <param name="stretch">Whether the box is the height it is drawn at, or wraps its child.</param>
    /// <param name="rounding">How it rounds its box in a <c>CornerRadius</c> chain, or null for plain bands.</param>
    public Border(double left, double top, double right, double bottom, DeviceColor color, Element child, bool stretch = true, Rounding? rounding = null)
        : base("Border")
    {
        _stretch = stretch;
        _rounding = rounding;
        _left = Padding.Length(left, nameof(left));
        _top = Padding.Length(top, nameof(top));
        _right = Padding.Length(right, nameof(right));
        _bottom = Padding.Length(bottom, nameof(bottom));
        _color = color;
        _child = Adopt(child);
    }

    public override bool ShowsPageCount => _child.ShowsPageCount;

    internal override Element? OnlyChild => _child;

    public override Measurement Measure(Size available, PageContext page)
    {
        if (available.Width - _left - _right < -LayoutTolerance.Points || available.Height - _top - _bottom < -LayoutTolerance.Points)
        {
            return Measurement.None(this, available);
        }

        var measurement = _child.Measure(Inner(available), page);
        if (measurement.Fit == Fit.None)
        {
            return measurement;
        }

        var size = new Size(measurement.Size.Width + _left + _right, measurement.Size.Height + _top + _bottom);
        return measurement.Fit == Fit.Full ? Measurement.Full(size, this) : measurement.WithSize(size);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        var inner = Inner(available);
        var height = _stretch ? available.Height : _child.Measure(inner, page).Size.Height + _top + _bottom;
        if (_rounding is not null)
        {
            return DrawRounded(_rounding, available, height, inner, canvas, page);
        }

        if (PaintsBands(available.Width, height))
        {
            CmykRefusal.ThrowIfRefused(_color, page, this, available);
        }

        canvas.PushOffset(_left, _top);
        var advanced = _child.Draw(inner, canvas, page);
        canvas.PopOffset();

        Band(canvas, 0, 0, available.Width, _top);
        Band(canvas, 0, height - _bottom, available.Width, _bottom);
        Band(canvas, 0, 0, _left, height);
        Band(canvas, available.Width - _right, 0, _right, height);
        return advanced;
    }

    /// <summary>
    /// Draws the child, clipped to the inner outline when the border ends its chain, then the bands: as rectangles when no
    /// corner is round, and otherwise as the ring between the outlines.
    /// </summary>
    private bool DrawRounded(Rounding rounding, Size available, double height, Size inner, ICanvas canvas, PageContext page)
    {
        var width = available.Width;
        var radii = rounding.RadiiOf(width, height);
        if (!radii.IsZero || PaintsBands(width, height))
        {
            CmykRefusal.ThrowIfRefused(_color, page, this, available);
        }

        var innerWidth = Math.Max(0, width - _left - _right);
        var innerHeight = Math.Max(0, height - _top - _bottom);
        var innerRadii = radii.Inset(_left, _top, _right, _bottom);
        if (rounding.Clips)
        {
            canvas.PushClip(RoundedBox.Path(_left, _top, innerWidth, innerHeight, innerRadii));
        }

        canvas.PushOffset(_left, _top);
        var advanced = _child.Draw(inner, canvas, page);
        canvas.PopOffset();
        if (rounding.Clips)
        {
            canvas.PopClip();
        }

        if (radii.IsZero)
        {
            Band(canvas, 0, 0, width, _top);
            Band(canvas, 0, height - _bottom, width, _bottom);
            Band(canvas, 0, 0, _left, height);
            Band(canvas, width - _right, 0, _right, height);
        }
        else
        {
            canvas.FillPath(RoundedBox.Ring(0, 0, width, height, radii, _left, _top, innerWidth, innerHeight, innerRadii), _color);
        }

        return advanced;
    }

    /// <summary>Fills one side's band, unless it has no width or height, as a side the call didn't set.</summary>
    private void Band(ICanvas canvas, double x, double y, double width, double height)
    {
        if (HasArea(width, height))
        {
            canvas.FillRectangle(x, y, width, height, _color);
        }
    }

    /// <summary>Whether <see cref="Band"/> fills any of the four bands of a box of this size, so that the border paints
    /// with its colour, and PDF/A asks about a CMYK one (#223's review).</summary>
    private bool PaintsBands(double width, double height) =>
        HasArea(width, _top) || HasArea(width, _bottom) || HasArea(_left, height) || HasArea(_right, height);

    private static bool HasArea(double width, double height) => width > 0 && height > 0;

    public override void Reset() => _child.Reset();

    private Size Inner(Size available) => new(Math.Max(0, available.Width - _left - _right), Math.Max(0, available.Height - _top - _bottom));
}
