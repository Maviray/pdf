namespace Maviray.Pdf.Layout;

/// <summary>What an element may need to know about the page it is measured or drawn on (spec L-04).</summary>
/// <param name="pageNumber">The page's number, counted from 1 through the whole document.</param>
/// <param name="pageCount">What a page-count span shows on this page: the page number in the first layout pass, and
/// the count the pass before ended with in every later one.</param>
/// <param name="isRenderPass">Whether this is the pass that draws on the output, not a layout pass.</param>
/// <param name="diagnostics">Where diagnostics go, which only the render pass carries (L-14), or null.</param>
/// <param name="keepTogetherRelaxed">Whether every <c>KeepTogether</c> and <c>RequireSpace</c> acts as its child on this
/// page, because its content could be placed no other way (TB-08).</param>
internal sealed class PageContext(int pageNumber, int pageCount, bool isRenderPass, DiagnosticSink? diagnostics = null, bool keepTogetherRelaxed = false)
{
    public int PageNumber { get; } = pageNumber;

    public int PageCount { get; } = pageCount;

    public bool IsRenderPass { get; } = isRenderPass;

    public DiagnosticSink? Diagnostics { get; } = diagnostics;

    /// <summary>
    /// Whether keep-together is relaxed on this page (TB-08). It is a property of the page rather than state in the
    /// elements, so <c>Measure</c> stays free of side effects (P2.8 plan, ruling 1).
    /// </summary>
    public bool KeepTogetherRelaxed { get; } = keepTogetherRelaxed;

    /// <summary>The same page, with keep-together relaxed.</summary>
    public PageContext Relaxed() => new(PageNumber, PageCount, IsRenderPass, Diagnostics, keepTogetherRelaxed: true);
}
