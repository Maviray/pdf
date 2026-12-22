using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Layout;

/// <summary>
/// A page set (spec L-04): pages of one width, margins and background, whose content flows across as many pages as it
/// needs, with the header and footer on every page, and the page layers under and over each page (PG-01). Each page is
/// the set's height, or, with <see cref="AutoHeight"/>, as tall as what it holds, up to that height (PG-02). The next
/// set starts on a new page.
/// </summary>
internal sealed class PageSet
{
    /// <param name="width">The page width in points, positive and finite.</param>
    /// <param name="height">The page height in points, positive and finite.</param>
    /// <param name="margins">The margins, each zero or more and finite.</param>
    /// <param name="background">The colour that fills each page first, or null for none.</param>
    /// <param name="header">The header, drawn at the top of the inner area of every page, or null.</param>
    /// <param name="content">The content, which flows across the pages.</param>
    /// <param name="footer">The footer, drawn at the bottom of the inner area of every page, or null.</param>
    /// <param name="usesPageInfo">Whether a page condition or a page component in it uses page information, so the engine
    /// settles it over layout passes (spec CO-04).</param>
    /// <param name="listsPlaces">Whether a contents element or a <c>PageNumberOf</c> span in it lists places, so the engine
    /// settles them over layout passes (spec TC-02).</param>
    /// <param name="restart">Where the set restarts the page numbers (spec PN-01), or null for a set that continues the
    /// numbering before it.</param>
    /// <param name="backgroundLayer">The layer over the page's colour and under everything else, across the whole page
    /// (spec PG-01), or null.</param>
    /// <param name="foregroundLayer">The layer over everything else, across the whole page (spec PG-01), or null.</param>
    /// <param name="autoHeight">Whether each page is as tall as what it holds, with <paramref name="height"/> as its
    /// maximum (spec PG-02).</param>
    public PageSet(double width, double height, Margins margins, DeviceColor? background, Element? header, Element content, Element? footer, bool usesPageInfo = false, bool listsPlaces = false, NumberingRestart? restart = null, Element? backgroundLayer = null, Element? foregroundLayer = null, bool autoHeight = false)
    {
        ArgumentNullException.ThrowIfNull(content);
        Width = Positive(width, nameof(width));
        Height = Positive(height, nameof(height));
        _ = NotNegative(margins.Left, nameof(margins));
        _ = NotNegative(margins.Top, nameof(margins));
        _ = NotNegative(margins.Right, nameof(margins));
        _ = NotNegative(margins.Bottom, nameof(margins));
        Margins = margins;
        Background = background;
        Header = header is null ? null : new Slot("Header", header);
        Content = new Slot("Content", content);
        Footer = footer is null ? null : new Slot("Footer", footer);
        BackgroundLayer = backgroundLayer is null ? null : new Slot("Background", backgroundLayer);
        ForegroundLayer = foregroundLayer is null ? null : new Slot("Foreground", foregroundLayer);
        UsesPageInfo = usesPageInfo;
        ListsPlaces = listsPlaces;
        Restart = restart;
        AutoHeight = autoHeight;
    }

    public double Width { get; }

    public double Height { get; }

    public Margins Margins { get; }

    public DeviceColor? Background { get; }

    public Slot? Header { get; }

    public Slot Content { get; }

    public Slot? Footer { get; }

    /// <summary>The layer under the header, content and footer, across the whole page (PG-01), or null.</summary>
    public Slot? BackgroundLayer { get; }

    /// <summary>The layer over the header, content and footer, across the whole page (PG-01), or null.</summary>
    public Slot? ForegroundLayer { get; }

    /// <summary>Whether a page condition or a page component in it uses page information (CO-04).</summary>
    public bool UsesPageInfo { get; }

    /// <summary>Whether a contents element or a <c>PageNumberOf</c> span in it lists places (TC-02).</summary>
    public bool ListsPlaces { get; }

    /// <summary>Where the set restarts the page numbers (PN-01), or null for a set that continues them.</summary>
    public NumberingRestart? Restart { get; }

    /// <summary>Whether each page is as tall as what it holds, with <see cref="Height"/> as its maximum (PG-02).</summary>
    public bool AutoHeight { get; }

    /// <summary>Whether any of its slots shows the page count.</summary>
    public bool ShowsPageCount =>
        Content.ShowsPageCount
        || Header?.ShowsPageCount == true
        || Footer?.ShowsPageCount == true
        || BackgroundLayer?.ShowsPageCount == true
        || ForegroundLayer?.ShowsPageCount == true;

    /// <summary>Resets every slot, before a pass.</summary>
    public void Reset()
    {
        Header?.Reset();
        Content.Reset();
        Footer?.Reset();
        BackgroundLayer?.Reset();
        ForegroundLayer?.Reset();
    }

    private static double Positive(double value, string paramName) => double.IsFinite(value) && value > 0
        ? value
        : throw new ArgumentOutOfRangeException(paramName, value, "A page dimension must be a positive, finite number of points.");

    private static double NotNegative(double value, string paramName) => double.IsFinite(value) && value >= 0
        ? value
        : throw new ArgumentOutOfRangeException(paramName, value, "A margin must be zero or more, and finite.");
}
