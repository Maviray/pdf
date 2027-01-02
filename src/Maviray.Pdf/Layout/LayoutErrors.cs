using System.Globalization;

namespace Maviray.Pdf.Layout;

/// <summary>Builds <see cref="LayoutException"/>s, and writes their lengths and sizes the same under every culture.</summary>
internal static class LayoutErrors
{
    /// <summary>
    /// The error for <paramref name="source"/> on <paramref name="page"/>: its path with <c>Page n</c> first, the
    /// reason, and the space it had (L-05). An element that can never fit throws it from <c>Measure</c>.
    /// </summary>
    public static LayoutException Error(PageContext page, Element source, string reason, Size space)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(source);
        return new($"Page {page.PageNumber} > {source.Path}", reason, space.Width, space.Height);
    }

    /// <summary>
    /// The error for <paramref name="source"/> that needs more width than <paramref name="space"/> has. An upright element
    /// has the same width on every page, so this is an error, and a turned one moves on (TR-03, #288).
    /// </summary>
    public static LayoutException TooNarrow(PageContext page, Element source, string reason, Size space)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(source);
        return new($"Page {page.PageNumber} > {source.Path}", reason, space.Width, space.Height) { TooNarrow = (source, reason) };
    }

    /// <summary>
    /// ", and it needs" and the size <paramref name="measurement"/> needs, for a message that ends with its space, or nothing
    /// when it names none.
    /// </summary>
    public static string Needs(Measurement measurement) =>
        measurement.Needed is { } needed ? ", and it needs " + Size(needed) : "";

    /// <summary>A length in points with at most two decimals, such as <c>31.2 pt</c>.</summary>
    public static string Length(double points) => Number(points) + " pt";

    /// <summary>A size in points, such as <c>451.28 × 722 pt</c>. An infinite width, which a Row gives an Auto item
    /// (L-06), is written as ∞.</summary>
    public static string Size(Size size) => Number(size.Width) + " × " + Number(size.Height) + " pt";

    /// <summary>The values in order, the last joined with "and": <c>1, 2, 1 and 2</c>.</summary>
    public static string Listed(IEnumerable<string> values)
    {
        var all = values.ToList();
        return string.Join(", ", all.Take(all.Count - 1)) + " and " + all[^1];
    }

    private static string Number(double points) =>
        double.IsPositiveInfinity(points) ? "∞" : points.ToString("0.##", CultureInfo.InvariantCulture);
}
