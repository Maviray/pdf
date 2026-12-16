using System.Diagnostics;
using System.Globalization;
using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Layout;

/// <summary>
/// Lays page sets out on pages and draws them (spec L-04). Every loop stops: content that can never fit, a header, a
/// footer or a page layer that doesn't fit in full, and an element that splits without drawing anything each throw a
/// <see cref="LayoutException"/> on the page where it happens, naming the element. Content that can never fit gives
/// the reason its measurement carries, when it carries one (P2.7 plan, ruling 1). Before that, a page whose content is
/// <see cref="Fit.None"/> is measured again with keep-together relaxed, and drawn so if the content then fits (TB-08).
/// </summary>
internal static class LayoutEngine
{
    // The layout passes a page count alone may take (L-04), and those that page information or places may take (CO-04,
    // TC-02).
    private const int MaxLayoutPasses = 3;
    private const int MaxPageInfoPasses = 4;

    // PDF's smallest page side, in points: no page that AutoHeight makes is lower (PG-02).
    private const double MinPageSide = 3;

    /// <summary>Generates <paramref name="sets"/> on <paramref name="canvas"/>, as the overload that opens it does.</summary>
    /// <exception cref="LayoutException">Content can't be laid out, or the passes don't settle.</exception>
    public static int Generate(IReadOnlyList<PageSet> sets, ICanvas canvas, DiagnosticSink? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        return Generate(sets, () => canvas, diagnostics);
    }

    /// <summary>
    /// Generates <paramref name="sets"/>. When a slot shows the page count, or a set uses page information or lists
    /// places, layout passes settle them first (L-04, CO-04, TC-02): the first shows each page its own number as the count,
    /// no page as the last of its set, and no places, and each later one what the pass before ended with, until a pass ends
    /// with what it was given. They draw on the null canvas, or, when places are settled, on a <see cref="PlaceCanvas"/>,
    /// which finds the headings' places. Only then is <paramref name="openCanvas"/> called, once, for the render pass, so
    /// nothing is written for a document that can't be laid out (P2.15 plan, ruling 2).
    /// </summary>
    /// <param name="sets">The page sets, in order.</param>
    /// <param name="openCanvas">Opens the canvas the render pass draws on.</param>
    /// <param name="diagnostics">Where the render pass reports diagnostics (L-14), or null.</param>
    /// <returns>The number of pages.</returns>
    /// <exception cref="LayoutException">Content can't be laid out, or the passes don't settle: after three layout passes
    /// for a page count alone, and after four with page information or places.</exception>
    public static int Generate(IReadOnlyList<PageSet> sets, Func<ICanvas> openCanvas, DiagnosticSink? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(openCanvas);
        var usesPageInfo = sets.Any(set => set.UsesPageInfo);
        var runs = new PageRuns(sets);
        var listsPlaces = sets.Any(set => set.ListsPlaces);
        if (!usesPageInfo && !listsPlaces && !sets.Any(set => set.ShowsPageCount))
        {
            // Without layout passes, a link to a name no section has is found after the render pass, before the document
            // closes (LK-03).
            var rendered = RunPass(sets, runs, openCanvas(), null, isRenderPass: true, diagnostics, new NavigationRecorder());
            ThrowIfUnresolved(rendered);
            return rendered.Count;
        }

        // A page component may compose a contents element or a PageNumberOf span, so with page information the layout
        // passes find places too. They compare them only when something lists them: a set built with it, or a pass that
        // measured one, so a heading nothing lists doesn't hold the passes back (P3.8 plan, ruling 2; P3.8 review,
        // Important 1).
        var tracksPlaces = usesPageInfo || listsPlaces;
        var cap = tracksPlaces ? MaxPageInfoPasses : MaxLayoutPasses;
        var ended = new List<PassEnd>(cap);
        PassEnd? given = null;
        for (var pass = 1; ; pass++)
        {
            var navigation = new NavigationRecorder();
            var canvas = tracksPlaces ? new PlaceCanvas(navigation) : (ICanvas)NullCanvas.Instance;
            var end = RunPass(sets, runs, canvas, given, isRenderPass: false, diagnostics: null, navigation);
            ended.Add(end);
            var comparesPlaces = listsPlaces || end.Navigation.ListsPlaces || given?.Navigation.ListsPlaces == true;
            if (end.Matches(given, usesPageInfo, runs.Restarts, comparesPlaces))
            {
                // Before the canvas opens, so a link to a name no section has writes nothing (LK-03).
                ThrowIfUnresolved(end);
                return RunPass(sets, runs, openCanvas(), end, isRenderPass: true, diagnostics, new NavigationRecorder()).Count;
            }

            if (pass == cap)
            {
                throw Unsettled(ended, comparesPlaces);
            }

            given = end;
        }
    }

    private static void ThrowIfUnresolved(PassEnd end)
    {
        if (end.Navigation.Unresolved() is { } error)
        {
            throw error;
        }
    }

    /// <summary>
    /// One pass over every set, with the tree reset first. <paramref name="given"/> is what the pass before ended with,
    /// or null for the first pass, whose pages show their own numbers as the count, none as the last of its set, and no
    /// places. A layout pass has no sink; the render pass may. The pass's sections, links and headings report to
    /// <paramref name="navigation"/>. Each page is numbered in its run of <paramref name="runs"/>, from the run's first
    /// page in this pass, and its count is the number of the run's last page as <paramref name="given"/> ended it (PN-02;
    /// P3.9 plan, ruling 4).
    /// </summary>
    /// <exception cref="LayoutException">A page's number is past the largest, or past 3,999 in Roman numerals or
    /// letters.</exception>
    private static PassEnd RunPass(IReadOnlyList<PageSet> sets, PageRuns runs, ICanvas canvas, PassEnd? given, bool isRenderPass, DiagnosticSink? diagnostics, NavigationRecorder navigation)
    {
        foreach (var set in sets)
        {
            set.Reset();
        }

        var pageNumber = 0;
        var setEnds = new int[sets.Count];
        var tallies = new List<IReadOnlyDictionary<string, decimal>>();
        var before = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var runStart = 1;
        for (var s = 0; s < sets.Count; s++)
        {
            var set = sets[s];
            var first = pageNumber + 1;
            if (runs.StartsRun(s))
            {
                runStart = first;
            }

            var numbering = runs.Numbering(s);
            bool done;
            do
            {
                pageNumber++;
                var label = Label(numbering, pageNumber - runStart, pageNumber);
                var count = given is null ? label.Number : runs.LastNumber(s, given);
                if (runs.Restarts)
                {
                    navigation.PageNumbered(label);
                }

                var isLast = given?.EndsSet(s, pageNumber) == true;
                var told = Told(given, pageNumber, before);
                var recorder = new TallyRecorder();
                // PN-03: a run's first page labels the pages from it on, when the numbering restarts anywhere.
                var labels = runs.Restarts && runs.StartsRun(s) && pageNumber == first ? numbering : null;
                done = RunPage(set, canvas, labels, new PageContext(pageNumber, count, isRenderPass, diagnostics, pageNumber == first, isLast, told, recorder, navigation, given?.Navigation, label));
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
    /// The error for passes that didn't settle (P2.15 plan, ruling 3; P2.16 plan, ruling 3; P3.8 plan, ruling 4). When the
    /// last two passes compared places, the places come first: a heading, then a section (TC-02); then, or otherwise
    /// only, CO-04's values. Each names the first thing that changed between the last two passes.
    /// </summary>
    private static LayoutException Unsettled(IReadOnlyList<PassEnd> ended, bool comparesPlaces)
    {
        var places = comparesPlaces ? NavigationRecorder.Changed([.. ended.Select(end => end.Navigation)]) : null;
        var reason = places ?? Counted(ended);

        // A pass that didn't settle changed something one of them names.
        return new LayoutException("Document", reason ?? throw new UnreachableException("The passes settled."), double.NaN, double.NaN);
    }

    /// <summary>
    /// What changed of CO-04's values between the last two passes, or null for none: the page count; otherwise the first
    /// set whose last page did; otherwise the first page whose tallies did, with its first key, ordinally, whose amount
    /// did.
    /// </summary>
    private static string? Counted(IReadOnlyList<PassEnd> ended)
    {
        var (before, last) = (ended[^2], ended[^1]);
        if (before.Count != last.Count)
        {
            return $"the page count keeps changing the layout: the passes ended with {LayoutErrors.Listed(ended.Select(end => Invariant(end.Count)))} pages.";
        }

        if (Enumerable.Range(0, last.SetEnds.Count).FirstOrDefault(s => before.SetEnds[s] != last.SetEnds[s], -1) is var set and >= 0)
        {
            return $"the last page of page set {set + 1} keeps changing the layout: the passes ended it on pages {LayoutErrors.Listed(ended.Select(end => Invariant(end.SetEnds[set])))}.";
        }

        var page = Enumerable.Range(1, last.Count).FirstOrDefault(n => !PageTallies.SameSums(before.TalliesOf(n), last.TalliesOf(n)), 0);
        if (page == 0)
        {
            return null;
        }

        var key = before.TalliesOf(page).Keys.Union(last.TalliesOf(page).Keys).Order(StringComparer.Ordinal)
            .First(k => before.TalliesOf(page).GetValueOrDefault(k) != last.TalliesOf(page).GetValueOrDefault(k));
        return $"the tally '{key}' of page {page} keeps changing the layout: the passes ended it at {LayoutErrors.Listed(ended.Select(end => Invariant(end.TalliesOf(page).GetValueOrDefault(key))))}.";
    }

    private static string Invariant(int number) => number.ToString(CultureInfo.InvariantCulture);

    private static string Invariant(long number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The label of the page at <paramref name="position"/>, <paramref name="offset"/> pages into its run (PN-01, PN-04;
    /// P3.9 plan, ruling 4). It is checked before the page begins, in every pass.
    /// </summary>
    /// <exception cref="LayoutException">The number is past <see cref="int.MaxValue"/>, or past 3,999 in Roman
    /// numerals or letters.</exception>
    private static PageLabel Label(NumberingRestart numbering, int offset, int position)
    {
        var number = (long)numbering.Start + offset;
        if (number > int.MaxValue)
        {
            throw new LayoutException($"Page {Invariant(position)}", $"the page would be number {Invariant(number)}, past the largest page number, {Invariant(int.MaxValue)}.", double.NaN, double.NaN);
        }

        if (PageLabel.IsCapped(numbering.Format) && number > PageLabel.Cap)
        {
            var written = PageLabel.IsRoman(numbering.Format) ? "Roman numerals" : "letters";
            throw new LayoutException($"Page {Invariant(position)}", $"the page would be number {Invariant(number)}, and {written} end at {Invariant(PageLabel.Cap)}.", double.NaN, double.NaN);
        }

        return new PageLabel((int)number, numbering.Format);
    }

    private static string Invariant(decimal amount) => amount.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// One page of <paramref name="set"/>. Returns whether its content ended on it. A page that starts a run of
    /// <paramref name="labels"/> labels the pages from it on, right after it begins (PN-03). Everything on the page is
    /// measured before it begins, and measuring draws nothing, so the canvas sees the same calls in the same order as if
    /// the page began first.
    /// </summary>
    private static bool RunPage(PageSet set, ICanvas canvas, NumberingRestart? labels, PageContext page)
    {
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
            throw Error(page, content, content.Reason ?? "it can never fit. The space is " + LayoutErrors.Size(content.Space) + LayoutErrors.Needs(content) + ".");
        }

        // PG-02: with AutoHeight, a page is as tall as what it holds, at least PDF's smallest side and at most the set's
        // height. A set lower than the smallest side keeps its height (P3.20 plan, ruling 3). A layer that doesn't fit
        // grows the page, as PG-02 has it since P3.20's review.
        var height = set.Height;
        if (set.AutoHeight)
        {
            height = Math.Min(set.Height, Math.Max(MinPageSide, margins.Top + headerHeight + content.Size.Height + footerHeight + margins.Bottom));
            height = Math.Max(height, LayerHeight(set.BackgroundLayer, set, height, page, "background layer"));
            height = Math.Max(height, LayerHeight(set.ForegroundLayer, set, height, page, "foreground layer"));
        }

        // The page layers cover the whole page, margins included, and fit in full on it (PG-01).
        var pageSize = new Size(set.Width, height);
        _ = MeasureRepeating(set.BackgroundLayer, pageSize, page, "background layer");
        _ = MeasureRepeating(set.ForegroundLayer, pageSize, page, "foreground layer");

        canvas.BeginPage(pageSize.Width, pageSize.Height);
        if (labels is not null)
        {
            canvas.LabelPages(labels.Format, labels.Start);
        }

        if (set.Background is { } background)
        {
            canvas.FillRectangle(0, 0, pageSize.Width, pageSize.Height, background);
        }

        // PG-01's order: the page's colour, the background layer, the header, content and footer, the foreground layer.
        DrawRepeating(set.BackgroundLayer, canvas, page, 0, 0, pageSize);

        // The header goes first, so a page's content stream reads header, content, footer: tools that read it in order,
        // such as screen readers on untagged files, meet them in that order.
        DrawRepeating(set.Header, canvas, page, margins.Left, margins.Top, new Size(inner.Width, headerHeight));
        // With AutoHeight, the content is drawn in the height it measured (PG-02), which gives the same fit and size as
        // the space it was measured in, by L-03's contract. So what stretches to its space ends with the content.
        canvas.PushOffset(margins.Left, margins.Top + headerHeight);
        var advanced = set.Content.Draw(set.AutoHeight ? new Size(space.Width, content.Size.Height) : space, canvas, contentPage);
        canvas.PopOffset();
        if (content.Fit == Fit.Partial && !advanced)
        {
            throw Error(page, content, "it split across pages but drew nothing of itself on this page. The space is " + LayoutErrors.Size(content.Space) + ".");
        }

        DrawRepeating(set.Footer, canvas, page, margins.Left, pageSize.Height - margins.Bottom - footerHeight, new Size(inner.Width, footerHeight));
        DrawRepeating(set.ForegroundLayer, canvas, page, 0, 0, pageSize);
        canvas.EndPage();
        return content.Fit == Fit.Full;
    }

    /// <summary>
    /// The height of a header, a footer or a page layer, which must fit in full because it repeats on every page; 0 for
    /// none.
    /// </summary>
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
                $"the {kind} must fit in full, because it repeats on every page. The space is {LayoutErrors.Size(measurement.Space)}{LayoutErrors.Needs(measurement)}.");
        }

        return measurement.Size.Height;
    }

    /// <summary>
    /// The height an <c>AutoHeight</c> page needs for a page layer: <paramref name="height"/>, the page's height so far, if
    /// the layer fits a page of that height, and otherwise the height the layer takes on a page of the set's height, which
    /// grows the page to it (PG-02). So a layer that takes all the height it is given doesn't grow the page.
    /// </summary>
    /// <exception cref="LayoutException">The layer doesn't fit in full even on a page of the set's height.</exception>
    private static double LayerHeight(Slot? slot, PageSet set, double height, PageContext page, string kind) =>
        slot is null || slot.Measure(new Size(set.Width, height), page).Fit == Fit.Full
            ? height
            : MeasureRepeating(slot, new Size(set.Width, set.Height), page, kind);

    /// <summary>
    /// Draws a header or footer at its measured height, or a page layer at the page's size, then resets it, so it draws
    /// again on the next page.
    /// </summary>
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

    /// <summary>An error that names the measurement's source, with <c>Page n</c> first, and the space the source had.</summary>
    private static LayoutException Error(PageContext page, Measurement measurement, string reason) =>
        LayoutErrors.Error(page, measurement.Source, reason, measurement.Space);
}
