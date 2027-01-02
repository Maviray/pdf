using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Layout;

/// <summary>
/// How an element set in a line whole is measured and drawn (IE-01): an inline element of a text, and an item of a wrap (FL-02;
/// P3.22 plan, ruling 2).
/// </summary>
internal static class InlineSizing
{
    /// <summary>
    /// An inline element's measurement, shrunk to fit, with an unbounded height (IE-01; P3.15's final review, minor 2):
    /// at its own width, measured at an unbounded width, or at the <paramref name="narrowest"/> line's width when that is
    /// less, so an image without a size is its own size, as in a Row's <c>Auto</c> item, and fits every line. One that
    /// can't fit the narrowest line in full, such as a block of a fixed width, is measured at the text's
    /// <paramref name="width"/> instead, and takes a line it fits.
    /// </summary>
    public static Measurement Measure(Element element, double width, double narrowest, PageContext page)
    {
        var own = element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity), page);
        var ownWidth = own.Fit == Fit.Full ? own.Size.Width : double.PositiveInfinity;
        var measurement = element.Measure(new Size(Math.Min(ownWidth, narrowest), double.PositiveInfinity), page);
        return measurement.Fit == Fit.Full || narrowest >= width
            ? measurement
            : element.Measure(new Size(Math.Min(ownWidth, width), double.PositiveInfinity), page);
    }

    /// <summary>
    /// Draws the element in the <paramref name="size"/> it measured. Where it doesn't fit there in full, as a column with a
    /// turned wrap above another item doesn't, it is drawn on a page whose content keeps its own heights, as it was
    /// measured (#285).
    /// </summary>
    /// <exception cref="LayoutException">It doesn't fit with its own heights either, so a part of it would be lost. An
    /// element without a height has nothing to lose.</exception>
    public static void Draw(Element element, Size size, ICanvas canvas, PageContext page)
    {
        if (OwnHeights.InFull(element, size, page) is null)
        {
            page = page.KeepingOwnHeights();
            if (size.Height > LayoutTolerance.Points && element.Measure(size, page) is { Fit: not Fit.Full } own)
            {
                throw LayoutErrors.Error(
                    page,
                    own.Source,
                    own.Reason ?? $"an element in a line is drawn in the size that it measured, and it doesn't fit there. The space is {LayoutErrors.Size(own.Space)}{LayoutErrors.Needs(own)}. Give each image and each AspectRatio in it a width.",
                    own.Space);
            }
        }

        _ = element.Draw(size, canvas, page);
    }
}
