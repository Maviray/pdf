namespace Maviray.Pdf.Elements;

/// <summary>
/// A list (spec LS-01): a <see cref="Column"/> of <see cref="ListItem"/>s, named <c>List</c> in paths, that splits between
/// its items and inside them as a column does. Its items share its <see cref="ListMarkers"/>, which count the markers drawn.
/// </summary>
internal sealed class ListElement : Column
{
    private readonly ListMarkers _markers;

    /// <param name="items">The items, in order, each named <c>Item n</c>.</param>
    /// <param name="spacing">The space in points between two items on one page, zero or more and finite.</param>
    /// <param name="markers">The markers that every item was made with.</param>
    public ListElement(IEnumerable<ListItem> items, double spacing, ListMarkers markers)
        : base("List", items, spacing)
    {
        ArgumentNullException.ThrowIfNull(markers);
        _markers = markers;
    }

    public override void Reset()
    {
        base.Reset();
        _markers.Reset();
    }
}
