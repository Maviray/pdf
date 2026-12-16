namespace Maviray.Pdf.Layout;

/// <summary>
/// Measures content at the top of an empty space, a page's or, since #179's review, a column's (spec TB-08 and TB-12).
/// Content that can't be kept together there splits instead, in that space only. It is relaxed one element at a time,
/// the one that can't fit first, so a group that would fit in the next space still moves there whole. Each round relaxes
/// an element not relaxed yet, so it ends. What can't fit and can't be relaxed, such as a table's header that leaves its
/// first row no room, is measured with every element relaxed, as TB-08 has it (P2.10 plan, ruling 2).
/// </summary>
internal static class Relaxing
{
    /// <summary>
    /// <paramref name="content"/>'s measurement in <paramref name="space"/>, and the page it was measured on, which relaxes
    /// what the content needs. The measurement is <see cref="Fit.None"/> only where relaxing every element doesn't help.
    /// </summary>
    public static (Measurement Measurement, PageContext Page) Measure(Element content, Size space, PageContext page)
    {
        var relaxed = page;
        var measurement = content.Measure(space, relaxed);
        while (measurement.Fit == Fit.None && measurement.Source.KeepsTogether && !relaxed.Relaxes(measurement.Source))
        {
            relaxed = relaxed.Relaxed(measurement.Source);
            measurement = content.Measure(space, relaxed);
        }

        if (measurement.Fit == Fit.None)
        {
            relaxed = page.Relaxed();
            measurement = content.Measure(space, relaxed);
        }

        return (measurement, relaxed);
    }
}
