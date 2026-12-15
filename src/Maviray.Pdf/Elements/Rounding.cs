using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Elements;

/// <summary>
/// How a border or background in a <c>CornerRadius</c> chain rounds its box (spec DC-01; P3.19 plan, ruling 5): the
/// radius, the widths of the chain's bands outside the element on each side, and whether the element is the chain's
/// last, which clips its child.
/// </summary>
/// <param name="Radius">The radius in points, above 0.</param>
/// <param name="Left">The left bands' widths outside the element, in points.</param>
/// <param name="Top">The top bands' widths outside the element, in points.</param>
/// <param name="Right">The right bands' widths outside the element, in points.</param>
/// <param name="Bottom">The bottom bands' widths outside the element, in points.</param>
/// <param name="Clips">Whether the element is the chain's last, and clips its child.</param>
internal sealed record Rounding(double Radius, double Left, double Top, double Right, double Bottom, bool Clips)
{
    /// <summary>
    /// The corners of a box of <paramref name="width"/> × <paramref name="height"/>: the radius on the outermost box,
    /// rebuilt around this one by the bands, made smaller in proportion for its size, then less the bands outside this
    /// box, as CSS's inner radii are.
    /// </summary>
    public CornerRadii RadiiOf(double width, double height) =>
        CornerRadii.Uniform(Radius).FitTo(width + Left + Right, height + Top + Bottom).Inset(Left, Top, Right, Bottom);
}
