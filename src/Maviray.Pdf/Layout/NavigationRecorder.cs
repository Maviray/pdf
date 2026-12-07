namespace Maviray.Pdf.Layout;

/// <summary>
/// What one pass learns of a document's sections (spec LK-01): the page each name is first drawn on, and the first link
/// drawn to each name. The engine makes one per pass, and every page's context carries it, so a section or a link
/// reports to it when it draws, and the engine asks it for the names no section has (LK-03; P3.6 plan, ruling 9).
/// </summary>
internal sealed class NavigationRecorder
{
    private Dictionary<string, int>? _places;
    private OrderedDictionary<string, string>? _links;
    private HashSet<object>? _headings;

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
        _places ??= new Dictionary<string, int>(StringComparer.Ordinal);
        return _places.TryAdd(name, page.PageNumber);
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
}
