using System.Globalization;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Layout;

/// <summary>
/// Refuses a CMYK colour that is drawn in a document that conforms to PDF/A, which needs the document's colours in RGB, to
/// match its sRGB profile (spec CM-03; P4.3 plan, ruling 7). Only the render pass carries the sink, so a layout pass never
/// throws. Each caller asks before it draws anything, and only when it paints with the colour: a shadow of no opacity, a
/// border of no width or a canvas shape with no path isn't refused (#223's review).
/// </summary>
internal static class CmykRefusal
{
    /// <summary>Throws when <paramref name="color"/> is a CMYK colour that <paramref name="source"/> draws on
    /// <paramref name="page"/>, and the document refuses one.</summary>
    /// <exception cref="LayoutException">The colour is refused: the page, the element's path, the colour and why.</exception>
    public static void ThrowIfRefused(DeviceColor color, PageContext page, Element source, Size available)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (Refuses(color, page))
        {
            throw LayoutErrors.Error(page, source, Reason(color.Cmyk!), available);
        }
    }

    /// <summary>
    /// As the other, for the page's own colour, which no element draws: its path is <c>Page n</c>, as the layout's
    /// page-number errors have it, and it names no space.
    /// </summary>
    /// <exception cref="LayoutException">The colour is refused.</exception>
    public static void ThrowIfRefused(DeviceColor color, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(page);
        if (Refuses(color, page))
        {
            throw new LayoutException(
                string.Create(CultureInfo.InvariantCulture, $"Page {page.PageNumber}"), Reason(color.Cmyk!), double.NaN, double.NaN);
        }
    }

    private static bool Refuses(DeviceColor color, PageContext page) => color.IsCmyk && page.Diagnostics is { RefusesCmykColors: true };

    private static string Reason(CmykColor color) =>
        $"PDF/A doesn't allow the CMYK colour {color}: it needs the document's colours in RGB, to match its sRGB profile. "
        + "Use an RGB colour, or leave the conformance unset.";
}
