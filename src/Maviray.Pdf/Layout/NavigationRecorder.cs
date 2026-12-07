namespace Maviray.Pdf.Layout;

/// <summary>
/// What one pass learns of a document's sections (spec LK-01): the page each name is first drawn on. The engine makes one
/// per pass, and every page's context carries it, so a section reports to it when it draws (P3.6 plan, ruling 9).
/// </summary>
internal sealed class NavigationRecorder
{
    private Dictionary<string, int>? _places;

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
}
