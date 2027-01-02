using System.Collections.Immutable;

namespace Maviray.Pdf.Layout;

/// <summary>
/// What an element may need to know about the page it is measured or drawn on (spec L-04), and which elements it relaxes
/// keep-together for: none, the ones it names, or every one (TB-08 and TB-12). That is a property of the page rather than
/// state in the elements, so <c>Measure</c> stays free of side effects (P2.8 plan, ruling 1; P2.10 plan, ruling 1).
/// </summary>
internal sealed class PageContext
{
    private static readonly ImmutableHashSet<Element> None = ImmutableHashSet.Create<Element>(ReferenceEqualityComparer.Instance);

    private readonly ImmutableHashSet<Element> _relaxed;
    private readonly bool _relaxesEvery;

    /// <param name="pageNumber">The page's position, counted from 1 through the whole document, which paths, diagnostics
    /// and places keep (PN-02).</param>
    /// <param name="pageCount">What a page-count span shows on this page, as a number: the number of its run's last page,
    /// as the pass before ended the run, or the page's own number in the first layout pass (PN-02).</param>
    /// <param name="isRenderPass">Whether this is the pass that draws on the output, not a layout pass.</param>
    /// <param name="diagnostics">Where diagnostics go, which only the render pass carries (L-14), or null.</param>
    /// <param name="isFirst">Whether the page is the first of its page set (CO-04).</param>
    /// <param name="isLast">Whether the page was the last of its page set in the pass before (CO-04).</param>
    /// <param name="tallies">The page's tallies from the pass before, and those before it (CO-04), or none.</param>
    /// <param name="recorder">Where the tallies drawn on the page go (CO-06), or null.</param>
    /// <param name="navigation">Where the pass's sections report their places (LK-01), or null.</param>
    /// <param name="known">The places the pass before ended with (TC-02), or null in the first pass.</param>
    /// <param name="label">The page's number in its run, and the run's format (PN-01), or null for its position in
    /// <see cref="NumberFormat.Decimal"/>, as in a document that never restarts the numbering.</param>
    public PageContext(int pageNumber, int pageCount, bool isRenderPass, DiagnosticSink? diagnostics = null, bool isFirst = false, bool isLast = false, PageTallies? tallies = null, TallyRecorder? recorder = null, NavigationRecorder? navigation = null, NavigationRecorder? known = null, PageLabel? label = null)
        : this(pageNumber, pageCount, isRenderPass, diagnostics, isFirst, isLast, tallies ?? PageTallies.None, recorder, navigation, known, label ?? new PageLabel(pageNumber, NumberFormat.Decimal), None, relaxesEvery: false, keepsOwnHeights: false)
    {
    }

    private PageContext(int pageNumber, int pageCount, bool isRenderPass, DiagnosticSink? diagnostics, bool isFirst, bool isLast, PageTallies tallies, TallyRecorder? recorder, NavigationRecorder? navigation, NavigationRecorder? known, PageLabel label, ImmutableHashSet<Element> relaxed, bool relaxesEvery, bool keepsOwnHeights)
    {
        Navigation = navigation;
        Label = label;
        Known = known;
        PageNumber = pageNumber;
        PageCount = pageCount;
        IsRenderPass = isRenderPass;
        Diagnostics = diagnostics;
        IsFirst = isFirst;
        IsLast = isLast;
        Tallies = tallies;
        Recorder = recorder;
        Info = new PageInfo(label.Number, pageCount, isFirst, isLast, tallies);
        _relaxed = relaxed;
        _relaxesEvery = relaxesEvery;
        KeepsOwnHeights = keepsOwnHeights;
    }

    /// <summary>The page's position, counted from 1 through the whole document (PN-02).</summary>
    public int PageNumber { get; }

    /// <summary>The number of the last page of the page's run, as a page-count span shows it in the run's format.</summary>
    public int PageCount { get; }

    /// <summary>The page's number in its run, and the run's format, as a page-number span shows it (PN-01).</summary>
    public PageLabel Label { get; }

    public bool IsRenderPass { get; }

    public DiagnosticSink? Diagnostics { get; }

    /// <summary>Whether the page is the first of its page set.</summary>
    public bool IsFirst { get; }

    /// <summary>Whether the page was the last of its page set in the pass before, or false in the first pass.</summary>
    public bool IsLast { get; }

    /// <summary>The page's tallies from the pass before, and those before it (CO-04).</summary>
    public PageTallies Tallies { get; }

    /// <summary>Where the tallies drawn on the page go (CO-06), or null.</summary>
    public TallyRecorder? Recorder { get; }

    /// <summary>What a page component or a page condition is told about the page (CO-04).</summary>
    public PageInfo Info { get; }

    /// <summary>Where the pass's sections report their places (LK-01), or null.</summary>
    public NavigationRecorder? Navigation { get; }

    /// <summary>
    /// The places the pass before ended with (TC-02): each section's page and, from the layout passes that settle them,
    /// each heading's place. Null in the first pass, and in a document that runs no layout passes.
    /// </summary>
    public NavigationRecorder? Known { get; }

    /// <summary>
    /// Whether content gets the heights it has in an unbounded height, where they fit. An item of a wrap or an element in a
    /// line of text, which is measured in one, is drawn so where it doesn't fit in the size that it measured (#285).
    /// </summary>
    public bool KeepsOwnHeights { get; }

    /// <summary>
    /// Whether keep-together is relaxed for <paramref name="element"/> on this page: whether a <c>KeepTogether</c> or
    /// <c>RequireSpace</c> acts as its child, because the page's content could be placed no other way.
    /// </summary>
    public bool Relaxes(Element element) => _relaxesEvery || _relaxed.Contains(element);

    /// <summary>The same page, with keep-together relaxed for every element (TB-08).</summary>
    public PageContext Relaxed() => new(PageNumber, PageCount, IsRenderPass, Diagnostics, IsFirst, IsLast, Tallies, Recorder, Navigation, Known, Label, _relaxed, relaxesEvery: true, KeepsOwnHeights);

    /// <summary>
    /// The same page, which records nothing: no diagnostics, tallies or navigation. <c>Columns</c> draw their child again
    /// through it to measure it, so only the real draw records (spec FL-01; P3.21 plan, ruling 6). To an element
    /// that keeps answers for a page, each call gives another page, so a <c>ShrinkToFit</c> tries each of its scales on one
    /// (#281).
    /// </summary>
    public PageContext Quiet() => new(PageNumber, PageCount, IsRenderPass, null, IsFirst, IsLast, Tallies, null, null, Known, Label, _relaxed, _relaxesEvery, KeepsOwnHeights);

    /// <summary>The same page, with keep-together relaxed for <paramref name="element"/> too (TB-12).</summary>
    public PageContext Relaxed(Element element) =>
        new(PageNumber, PageCount, IsRenderPass, Diagnostics, IsFirst, IsLast, Tallies, Recorder, Navigation, Known, Label, _relaxed.Add(element), _relaxesEvery, KeepsOwnHeights);

    /// <summary>The same page, whose content keeps its own heights (#285).</summary>
    public PageContext KeepingOwnHeights() =>
        new(PageNumber, PageCount, IsRenderPass, Diagnostics, IsFirst, IsLast, Tallies, Recorder, Navigation, Known, Label, _relaxed, _relaxesEvery, keepsOwnHeights: true);
}
