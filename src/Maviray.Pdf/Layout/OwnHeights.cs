namespace Maviray.Pdf.Layout;

/// <summary>
/// The heights that content has in an unbounded height, for a page whose content keeps them
/// (<see cref="PageContext.KeepsOwnHeights"/>, #285).
/// </summary>
internal static class OwnHeights
{
    /// <summary>
    /// The space to lay <paramref name="element"/> out in: an unbounded height where, on such a page, it doesn't fit in
    /// <paramref name="available"/>, and its own height does. Otherwise it is <paramref name="available"/>. A column, a row, a
    /// table and a table's header and footer lay their items out so. An item that fills a bounded height, such as a turned
    /// wrap or a stretched image, would take all that is left of it, and nothing would be left for the next. In a row it
    /// would be wider, and the items beside it narrower.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="available">The space it is given.</param>
    /// <param name="page">The page.</param>
    /// <param name="measure">Measures the element in just the space it is given, not in the one that this method gives.</param>
    public static Size Space<T>(T element, Size available, PageContext page, Func<T, Size, PageContext, Measurement> measure)
        where T : Element
    {
        if (!page.KeepsOwnHeights || double.IsPositiveInfinity(available.Height) || InFull(element, available, page, measure) is not null)
        {
            return available;
        }

        var unbounded = new Size(available.Width, double.PositiveInfinity);
        return InFull(element, unbounded, page, measure) is { } own && LayoutTolerance.Fits(own.Height, available.Height)
            ? unbounded
            : available;
    }

    /// <summary>The element's size if it fits in full in <paramref name="space"/>, and null if it doesn't or throws.</summary>
    public static Size? InFull(Element element, Size space, PageContext page) =>
        InFull(element, space, page, static (measured, given, on) => measured.Measure(given, on));

    private static Size? InFull<T>(T element, Size space, PageContext page, Func<T, Size, PageContext, Measurement> measure)
    {
        try
        {
            var measurement = measure(element, space, page);
            return measurement.Fit == Fit.Full ? measurement.Size : null;
        }
        catch (LayoutException)
        {
            return null;
        }
    }
}
