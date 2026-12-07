using System.Globalization;
using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Layout;

/// <summary>
/// Lays page sets out on pages and draws them (spec L-04). Every loop stops: content that can never fit, a header or
/// footer that doesn't fit in full, and an element that splits without drawing anything each throw a
/// <see cref="LayoutException"/> on the page where it happens, naming the element. Content that can never fit gives
/// the reason its measurement carries, when it carries one (P2.7 plan, ruling 1). Before that, a page whose content is
/// <see cref="Fit.None"/> is measured again with keep-together relaxed, and drawn so if the content then fits (TB-08).
/// </summary>
internal static class LayoutEngine
{
    // The layout passes a page count alone may take (L-04), and those that page information may take (CO-04).
    private const int MaxLayoutPasses = 3;
    private const int MaxPageInfoPasses = 4;

    /// <summary>Generates <paramref name="sets"/> on <paramref name="canvas"/>, as the overload that opens it does.</summary>
    /// <exception cref="LayoutException">Content can't be laid out, or the passes don't settle.</exception>
    public static int Generate(IReadOnlyList<PageSet> sets, ICanvas canvas, DiagnosticSink? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        return Generate(sets, () => canvas, diagnostics);
    }

    /// <summary>
    /// Generates <paramref name="sets"/>. When a slot shows the page count, or a set uses page information, layout passes
    /// on the null canvas settle them first (L-04, CO-04): the first shows each page its own number as the count and no
    /// page as the last of its set, and each later one what the pass before ended with, until a pass ends with what it
    /// was given. Only then is <paramref name="openCanvas"/> called, once, for the render pass, so nothing is written for
    /// a document that can't be laid out (P2.15 plan, ruling 2).
    /// </summary>
    /// <param name="sets">The page sets, in order.</param>
    /// <param name="openCanvas">Opens the canvas the render pass draws on.</param>
    /// <param name="diagnostics">Where the render pass reports diagnostics (L-14), or null.</param>
    /// <returns>The number of pages.</returns>
    /// <exception cref="LayoutException">Content can't be laid out, or the passes don't settle: after three layout passes
    /// for a page count alone, and after four with page information.</exception>
    public static int Generate(IReadOnlyList<PageSet> sets, Func<ICanvas> openCanvas, DiagnosticSink? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(openCanvas);
        var usesPageInfo = sets.Any(set => set.UsesPageInfo);
        if (!usesPageInfo && !sets.Any(set => set.ShowsPageCount))
        {
            // Without layout passes, a link to a name no section has is found after the render pass, before the document
            // closes (LK-03).
            var rendered = RunPass(sets, openCanvas(), null, isRenderPass: true, diagnostics);
            ThrowIfUnresolved(rendered);
            return rendered.Count;
        }

        var cap = usesPageInfo ? MaxPageInfoPasses : MaxLayoutPasses;
        var ended = new List<PassEnd>(cap);
        PassEnd? given = null;
        for (var pass = 1; ; pass++)
        {
            var end = RunPass(sets, NullCanvas.Instance, given, isRenderPass: false, diagnostics: null);
            ended.Add(end);
            if (end.Matches(given, usesPageInfo))
            {
                // Before the canvas opens, so a link to a name no section has writes nothing (LK-03).
                ThrowIfUnresolved(end);
                return RunPass(sets, openCanvas(), end, isRenderPass: true, diagnostics).Count;
            }

            if (pass == cap)
            {
                throw Unsettled(ended);
            }

            given = end;
        }
    }

    private static void ThrowIfUnresolved(PassEnd end)
    {
        if (end.Navigation?.Unresolved() is { } error)
        {
            throw error;
        }
    }

    /// <summary>
    /// One pass over every set, with the tree reset first. <paramref name="given"/> is what the pass before ended with,
    /// or null for the first pass, whose pages show their own numbers as the count and none as the last of its set. A
    /// layout pass has no sink; the render pass may.
    /// </summary>
    private static PassEnd RunPass(IReadOnlyList<PageSet> sets, ICanvas canvas, PassEnd? given, bool isRenderPass, DiagnosticSink? diagnostics)
    {
        foreach (var set in sets)
        {
            set.Reset();
        }

        var pageNumber = 0;
        var setEnds = new int[sets.Count];
        var tallies = new List<IReadOnlyDictionary<string, decimal>>();
        var before = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var navigation = new NavigationRecorder();
        for (var s = 0; s < sets.Count; s++)
        {
            var set = sets[s];
            var first = pageNumber + 1;
            bool done;
            do
            {
                pageNumber++;
                var isLast = given?.EndsSet(s, pageNumber) == true;
                var told = Told(given, pageNumber, before);
                var recorder = new TallyRecorder();
                done = RunPage(set, canvas, new PageContext(pageNumber, given?.Count ?? pageNumber, isRenderPass, diagnostics, pageNumber == first, isLast, told, recorder, navigation));
                tallies.Add(new Dictionary<string, decimal>(recorder.Amounts, StringComparer.Ordinal));
            }
            while (!done);

            setEnds[s] = pageNumber;
        }

        return new PassEnd(pageNumber, setEnds, tallies, navigation);
    }

    /// <summary>
    /// What page <paramref name="pageNumber"/> is told of the tallies (CO-04; P2.16 plan, ruling 2): its sums from the pass
    /// before, and the sums of the pages before it, which <paramref name="before"/> runs up page by page. The first pass,
    /// and a page the pass before didn't reach, get none.
    /// </summary>
    /// <exception cref="LayoutException">A sum before the page overflows a <see cref="decimal"/>.</exception>
    private static PageTallies Told(PassEnd? given, int pageNumber, Dictionary<string, decimal> before)
    {
        if (given is null || pageNumber > given.Count)
        {
            return PageTallies.None;
        }

        foreach (var (key, amount) in given.TalliesOf(pageNumber - 1))
        {
            _ = before.TryGetValue(key, out var sum);
            try
            {
                before[key] = sum + amount;
            }
            catch (OverflowException)
            {
                throw new LayoutException("Document", $"the tally '{key}' overflows a decimal before page {pageNumber}.", double.NaN, double.NaN);
            }
        }

        return new PageTallies(given.TalliesOf(pageNumber), new Dictionary<string, decimal>(before, StringComparer.Ordinal));
    }

    /// <summary>
    /// The error for passes that didn't settle (P2.15 plan, ruling 3; P2.16 plan, ruling 3): the page count, when it
    /// changed between the last two passes; otherwise the first set whose last page did; otherwise the first page whose
    /// tallies did, with its first key, ordinally, whose amount did.
    /// </summary>
    private static LayoutException Unsettled(IReadOnlyList<PassEnd> ended)
    {
        var (before, last) = (ended[^2], ended[^1]);
        string reason;
        if (before.Count != last.Count)
        {
            reason = $"the page count keeps changing the layout: the passes ended with {Listed(ended.Select(end => Invariant(end.Count)))} pages.";
        }
        else if (Enumerable.Range(0, last.SetEnds.Count).FirstOrDefault(s => before.SetEnds[s] != last.SetEnds[s], -1) is var set and >= 0)
        {
            reason = $"the last page of page set {set + 1} keeps changing the layout: the passes ended it on pages {Listed(ended.Select(end => Invariant(end.SetEnds[set])))}.";
        }
        else
        {
            var page = Enumerable.Range(1, last.Count).First(n => !PageTallies.SameSums(before.TalliesOf(n), last.TalliesOf(n)));
            var key = before.TalliesOf(page).Keys.Union(last.TalliesOf(page).Keys).Order(StringComparer.Ordinal)
                .First(k => before.TalliesOf(page).GetValueOrDefault(k) != last.TalliesOf(page).GetValueOrDefault(k));
            reason = $"the tally '{key}' of page {page} keeps changing the layout: the passes ended it at {Listed(ended.Select(end => Invariant(end.TalliesOf(page).GetValueOrDefault(key))))}.";
        }

        return new LayoutException("Document", reason, double.NaN, double.NaN);
    }

    private static string Invariant(int number) => number.ToString(CultureInfo.InvariantCulture);

    private static string Invariant(decimal amount) => amount.ToString(CultureInfo.InvariantCulture);

    // "1, 2, 1 and 2": the values in order, the last joined with "and".
    private static string Listed(IEnumerable<string> values)
    {
        var all = values.ToList();
        return string.Join(", ", all.Take(all.Count - 1)) + " and " + all[^1];
    }

    /// <summary>One page of <paramref name="set"/>. Returns whether its content ended on it.</summary>
    private static bool RunPage(PageSet set, ICanvas canvas, PageContext page)
    {
        canvas.BeginPage(set.Width, set.Height);
        if (set.Background is { } background)
        {
            canvas.FillRectangle(0, 0, set.Width, set.Height, background);
        }

        var margins = set.Margins;
        var inner = new Size(Math.Max(0, set.Width - margins.Left - margins.Right), Math.Max(0, set.Height - margins.Top - margins.Bottom));
        var headerHeight = MeasureRepeating(set.Header, inner, page, "header");
        var footerHeight = MeasureRepeating(set.Footer, new Size(inner.Width, Math.Max(0, inner.Height - headerHeight)), page, "footer");

        var space = new Size(inner.Width, Math.Max(0, inner.Height - headerHeight - footerHeight));
        var contentPage = page;
        var content = set.Content.Measure(space, contentPage);

        // Content that can't be kept together splits instead, on this page only. Only the content is relaxed: the header
        // and footer fit in full, and relaxing changes nothing for what fits in full (P2.8 plan, ruling 2). It is relaxed
        // one element at a time, the one that can't fit first, so a group that would fit on the next page still moves
        // there whole (TB-12). Each round relaxes an element not relaxed yet, so it ends.
        while (content.Fit == Fit.None && content.Source.KeepsTogether && !contentPage.Relaxes(content.Source))
        {
            contentPage = contentPage.Relaxed(content.Source);
            content = set.Content.Measure(space, contentPage);
        }

        if (content.Fit == Fit.None)
        {
            // What can't fit can't be relaxed, such as a table's header that leaves its first row no room: relax every
            // element, as TB-08 has it (P2.10 plan, ruling 2).
            contentPage = page.Relaxed();
            content = set.Content.Measure(space, contentPage);
        }

        if (content.Fit == Fit.None)
        {
            throw Error(page, content, content.Reason ?? "it can never fit. The space is " + LayoutErrors.Size(content.Space) + Needs(content) + ".");
        }

        // The header goes first, so a page's content stream reads header, content, footer: tools that read it in order,
        // such as screen readers on untagged files, meet them in that order.
        DrawRepeating(set.Header, canvas, page, margins.Left, margins.Top, new Size(inner.Width, headerHeight));
        canvas.PushOffset(margins.Left, margins.Top + headerHeight);
        var advanced = set.Content.Draw(space, canvas, contentPage);
        canvas.PopOffset();
        if (content.Fit == Fit.Partial && !advanced)
        {
            throw Error(page, content, "it split across pages but drew nothing of itself on this page. The space is " + LayoutErrors.Size(content.Space) + ".");
        }

        DrawRepeating(set.Footer, canvas, page, margins.Left, set.Height - margins.Bottom - footerHeight, new Size(inner.Width, footerHeight));
        canvas.EndPage();
        return content.Fit == Fit.Full;
    }

    /// <summary>The height of a header or footer, which must fit in full because it repeats on every page; 0 for none.</summary>
    private static double MeasureRepeating(Slot? slot, Size space, PageContext page, string kind)
    {
        if (slot is null)
        {
            return 0;
        }

        var measurement = slot.Measure(space, page);
        if (measurement.Fit != Fit.Full)
        {
            throw Error(
                page,
                measurement,
                $"the {kind} must fit in full, because it repeats on every page. The space is {LayoutErrors.Size(measurement.Space)}{Needs(measurement)}.");
        }

        return measurement.Size.Height;
    }

    /// <summary>Draws a header or footer at its measured height, then resets it, so it draws again on the next page.</summary>
    private static void DrawRepeating(Slot? slot, ICanvas canvas, PageContext page, double x, double y, Size size)
    {
        if (slot is null)
        {
            return;
        }

        canvas.PushOffset(x, y);
        _ = slot.Draw(size, canvas, page);
        canvas.PopOffset();
        slot.Reset();
    }

    private static string Needs(Measurement measurement) =>
        measurement.Needed is { } needed ? ", and it needs " + LayoutErrors.Size(needed) : "";

    /// <summary>An error that names the measurement's source, with <c>Page n</c> first, and the space the source had.</summary>
    private static LayoutException Error(PageContext page, Measurement measurement, string reason) =>
        LayoutErrors.Error(page, measurement.Source, reason, measurement.Space);
}
