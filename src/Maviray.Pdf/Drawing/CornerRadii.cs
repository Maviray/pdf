namespace Maviray.Pdf.Drawing;

/// <summary>
/// A box's four corners, each with its horizontal radius X and its vertical radius Y, in points (spec DC-01; P3.19 plan,
/// ruling 1). A corner whose X or Y is 0 is sharp, as in CSS: where it is drawn, both count as 0.
/// </summary>
internal readonly record struct CornerRadii(
    (double X, double Y) TopLeft,
    (double X, double Y) TopRight,
    (double X, double Y) BottomRight,
    (double X, double Y) BottomLeft)
{
    /// <summary>Whether every corner is sharp, so the box is a plain rectangle.</summary>
    public bool IsZero => IsSharp(TopLeft) && IsSharp(TopRight) && IsSharp(BottomRight) && IsSharp(BottomLeft);

    /// <summary>The same <paramref name="radius"/>, both ways, at every corner.</summary>
    public static CornerRadii Uniform(double radius) => new((radius, radius), (radius, radius), (radius, radius), (radius, radius));

    /// <summary>Whether <paramref name="corner"/> is sharp: its X or its Y is 0.</summary>
    public static bool IsSharp((double X, double Y) corner) => corner.X <= 0 || corner.Y <= 0;

    /// <summary>
    /// CSS's reduction, so corners never overlap: every radius times the smallest of 1 and each side over the radii along
    /// it, for a box of <paramref name="width"/> × <paramref name="height"/>. A side along which the radii add up to 0 is
    /// left out.
    /// </summary>
    public CornerRadii FitTo(double width, double height)
    {
        var factor = Fit(1, width, TopLeft.X + TopRight.X);
        factor = Fit(factor, width, BottomLeft.X + BottomRight.X);
        factor = Fit(factor, height, TopLeft.Y + BottomLeft.Y);
        factor = Fit(factor, height, TopRight.Y + BottomRight.Y);
        return factor < 1
            ? new(Scaled(TopLeft, factor), Scaled(TopRight, factor), Scaled(BottomRight, factor), Scaled(BottomLeft, factor))
            : this;
    }

    /// <summary>
    /// The radii of the box inside bands of <paramref name="left"/>, <paramref name="top"/>, <paramref name="right"/> and
    /// <paramref name="bottom"/>: each X less its side's band, and each Y less the top or bottom band, at least 0, as CSS's
    /// inner radii are.
    /// </summary>
    public CornerRadii Inset(double left, double top, double right, double bottom) => new(
        (Math.Max(0, TopLeft.X - left), Math.Max(0, TopLeft.Y - top)),
        (Math.Max(0, TopRight.X - right), Math.Max(0, TopRight.Y - top)),
        (Math.Max(0, BottomRight.X - right), Math.Max(0, BottomRight.Y - bottom)),
        (Math.Max(0, BottomLeft.X - left), Math.Max(0, BottomLeft.Y - bottom)));

    private static double Fit(double factor, double side, double sum) => sum > 0 ? Math.Min(factor, Math.Max(0, side) / sum) : factor;

    private static (double X, double Y) Scaled((double X, double Y) corner, double factor) => (corner.X * factor, corner.Y * factor);
}
