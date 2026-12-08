using System.Globalization;

namespace Maviray.Pdf.Layout;

/// <summary>
/// What one pass learns of a document's sections and headings (spec LK-01, BK-01): the page each name is first drawn
/// on, in drawing order, the first link drawn to each name, and, in the layout passes that settle places, where each
/// heading is first drawn. The engine makes one per pass, and every page's context carries it, so a section or a link
/// reports to it when it draws, and the engine asks it for the names no section has (LK-03; P3.6 plan, ruling 9). The
/// next pass is given it, as <see cref="PageContext.Known"/>, and the passes settle when one ends with the places it was
/// given (TC-02; P3.8 plan, ruling 3).
/// </summary>
internal sealed class NavigationRecorder
{
    private OrderedDictionary<string, int>? _places;
    private OrderedDictionary<string, string>? _links;
    private HashSet<object>? _headings;
    private List<PlacedHeading>? _placed;
    private List<PageLabel>? _labels;

    /// <summary>
    /// Whether something in the pass lists places: a contents element, or a Text element with a <c>PageNumberOf</c> span
    /// (TC-02). The passes compare places only then, so a heading nothing lists doesn't hold back page information's
    /// passes (P3.8 review, Important 1).
    /// </summary>
    public bool ListsPlaces { get; private set; }

    /// <summary>Where each heading was first drawn, in the order of BK-01, by the layout passes that settle places.</summary>
    public IReadOnlyList<PlacedHeading> Headings => _placed is null ? [] : _placed;

    /// <summary>Records that section <paramref name="name"/> is drawn on <paramref name="page"/>.</summary>
    /// <param name="name">The section's name.</param>
    /// <param name="source">The section.</param>
    /// <param name="page">The page it is drawn on.</param>
    /// <returns>Whether this is the name's first drawing in the pass, which is its place.</returns>
    public bool Place(string name, Element source, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(page);
        _places ??= new OrderedDictionary<string, int>(StringComparer.Ordinal);
        return _places.TryAdd(name, page.PageNumber);
    }

    /// <summary>Records that something in the pass lists places, as it is measured or drawn.</summary>
    public void MarkListsPlaces() => ListsPlaces = true;

    /// <summary>The page section <paramref name="name"/> was first drawn on, or null if the pass didn't draw it.</summary>
    public int? PageOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _places is not null && _places.TryGetValue(name, out var page) ? page : null;
    }

    /// <summary>
    /// Records the label of the pass's next page, in page order (PN-02; P3.9 plan, ruling 7). The engine records them
    /// only when the numbering restarts, so other documents keep none.
    /// </summary>
    public void PageNumbered(PageLabel label)
    {
        _labels ??= [];
        _labels.Add(label);
    }

    /// <summary>
    /// The label of page <paramref name="page"/>, counted from 1 through the document, as the pass numbered it, or its
    /// position in <see cref="NumberFormat.Decimal"/> when no label was recorded.
    /// </summary>
    public PageLabel LabelOf(int page) =>
        _labels is not null && page >= 1 && page <= _labels.Count ? _labels[page - 1] : new PageLabel(page, NumberFormat.Decimal);

    /// <summary>Records where a heading was first drawn (P3.8 plan, ruling 3).</summary>
    public void HeadingPlaced(PlacedHeading heading)
    {
        ArgumentNullException.ThrowIfNull(heading);
        (_placed ??= []).Add(heading);
    }

    /// <summary>
    /// Whether this pass ended with the places <paramref name="other"/> did (TC-02): every section's page, and the
    /// headings in order, each one's title, level, section and page. The top isn't compared: the render pass draws as the
    /// last pass drew, so the tops it is given are its own (P3.8 plan, ruling 2).
    /// </summary>
    public bool SamePlaces(NavigationRecorder other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Sections.Count == other.Sections.Count
            && Sections.All(place => other.PageOf(place.Key) == place.Value)
            && Headings.Count == other.Headings.Count
            && Headings.Zip(other.Headings).All(pair => Same(pair.First, pair.Second));
    }

    /// <summary>
    /// Why the passes that ended as <paramref name="ended"/> did haven't settled their places, or null when the last two
    /// ended with the same places (TC-02; P3.8 plan, ruling 4): the heading at the first index where the last two passes'
    /// headings differ, when both have one there with the same title and level, or the headings as a whole; otherwise the
    /// first section whose page differs, in the last pass's drawing order, then the pass before's.
    /// </summary>
    public static string? Changed(IReadOnlyList<NavigationRecorder> ended)
    {
        ArgumentNullException.ThrowIfNull(ended);
        var (before, last) = (ended[^2], ended[^1]);
        var count = Math.Max(before.Headings.Count, last.Headings.Count);
        for (var i = 0; i < count; i++)
        {
            if (i < before.Headings.Count && i < last.Headings.Count && Same(before.Headings[i], last.Headings[i]))
            {
                continue;
            }

            if (i < before.Headings.Count && i < last.Headings.Count
                && before.Headings[i].Title == last.Headings[i].Title && before.Headings[i].Level == last.Headings[i].Level)
            {
                var pages = ended.Select(end => i < end.Headings.Count ? Invariant(end.Headings[i].Page) : "none");
                return $"the heading '{last.Headings[i].Title}' keeps changing the layout: the passes ended it on pages {LayoutErrors.Listed(pages)}.";
            }

            return "the document's headings keep changing the layout.";
        }

        foreach (var name in last.Sections.Keys.Concat(before.Sections.Keys))
        {
            if (last.PageOf(name) != before.PageOf(name))
            {
                var pages = ended.Select(end => end.PageOf(name) is { } page ? Invariant(page) : "none");
                return $"the section '{name}' keeps changing the layout: the passes ended it on pages {LayoutErrors.Listed(pages)}.";
            }
        }

        return null;
    }

    /// <summary>Records that the heading <paramref name="identity"/> names is drawn on <paramref name="page"/> (BK-01).</summary>
    /// <param name="identity">What makes two drawings the same heading (P3.7 plan, ruling 2).</param>
    /// <param name="page">The page it is drawn on.</param>
    /// <returns>Whether this is the heading's first drawing in the pass, which is its place.</returns>
    public bool Heading(object identity, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(page);
        _headings ??= [];
        return _headings.Add(identity);
    }

    /// <summary>Records that <paramref name="source"/>, drawn on <paramref name="page"/>, links to section <paramref name="name"/>.</summary>
    /// <param name="name">The section's name.</param>
    /// <param name="source">The link, or the Text element of a linked span.</param>
    /// <param name="page">The page it is drawn on.</param>
    public void Linked(string name, Element source, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(page);
        _links ??= new OrderedDictionary<string, string>(StringComparer.Ordinal);
        _ = _links.TryAdd(name, $"Page {page.PageNumber} > {source.Path}");
    }

    /// <summary>
    /// The error for the first name, in the order the links were first drawn, that no section of the pass has, or null
    /// when every link leads somewhere (LK-03).
    /// </summary>
    public LayoutException? Unresolved()
    {
        if (_links is null)
        {
            return null;
        }

        foreach (var (name, path) in _links)
        {
            if (_places?.ContainsKey(name) != true)
            {
                return new LayoutException(path, $"no section named '{name}' is drawn in the document.", double.NaN, double.NaN);
            }
        }

        return null;
    }

    private IReadOnlyDictionary<string, int> Sections => _places is null ? NoSections : _places;

    private static readonly IReadOnlyDictionary<string, int> NoSections = new Dictionary<string, int>(StringComparer.Ordinal);

    private static bool Same(PlacedHeading a, PlacedHeading b) =>
        a.Title == b.Title && a.Level == b.Level && a.Section == b.Section && a.Page == b.Page;

    private static string Invariant(int number) => number.ToString(CultureInfo.InvariantCulture);
}
