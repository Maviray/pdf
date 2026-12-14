namespace Maviray.Pdf.Writer;

/// <summary>
/// Writes the outline (spec BK-02; P3.7 plan, ruling 5): one item for each heading, in drawing order. A heading goes under
/// the nearest heading before it of a lower level, and one with none is at the top. Every item is open, so its
/// <c>/Count</c> is the number of its descendants.
/// </summary>
internal static class OutlineWriter
{
    /// <summary>Writes the items and the outline dictionary.</summary>
    /// <param name="file">The file they are written to.</param>
    /// <param name="headings">The headings, in drawing order; at least one.</param>
    /// <returns>The outline dictionary, for the catalog's <c>/Outlines</c>.</returns>
    public static PdfReference Write(PdfFileWriter file, IReadOnlyList<PdfHeading> headings)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(headings);
        if (headings.Count == 0)
        {
            throw new ArgumentException("An outline needs at least one heading.", nameof(headings));
        }

        // Items refer to each other, so every object number is reserved first.
        var root = file.Reserve();
        var items = headings.Select(_ => file.Reserve()).ToArray();
        var parents = new int[headings.Count];

        // Each item's place among its siblings, noted as it is added, so the links take time in proportion to the headings
        // (spec MN-02).
        var position = new int[headings.Count];
        var children = headings.Select(_ => new List<int>()).ToArray();
        var top = new List<int>();
        var open = new Stack<int>();
        for (var i = 0; i < headings.Count; i++)
        {
            while (open.Count > 0 && headings[open.Peek()].Level >= headings[i].Level)
            {
                _ = open.Pop();
            }

            parents[i] = open.Count > 0 ? open.Peek() : -1;
            var siblings = parents[i] < 0 ? top : children[parents[i]];
            position[i] = siblings.Count;
            siblings.Add(i);
            open.Push(i);
        }

        // A parent always comes before its children, so the counts add up from the end.
        var descendants = new int[headings.Count];
        for (var i = headings.Count - 1; i >= 0; i--)
        {
            if (parents[i] >= 0)
            {
                descendants[parents[i]] += 1 + descendants[i];
            }
        }

        for (var i = 0; i < headings.Count; i++)
        {
            var siblings = parents[i] < 0 ? top : children[parents[i]];
            var at = position[i];
            var item = new PdfDictionary()
                .Set(new PdfName("Title"), PdfString.FromText(headings[i].Title))
                .Set(PdfName.Parent, parents[i] < 0 ? root : items[parents[i]]);
            if (at > 0)
            {
                item.Set(new PdfName("Prev"), items[siblings[at - 1]]);
            }

            if (at < siblings.Count - 1)
            {
                item.Set(new PdfName("Next"), items[siblings[at + 1]]);
            }

            if (children[i].Count > 0)
            {
                item.Set(new PdfName("First"), items[children[i][0]])
                    .Set(new PdfName("Last"), items[children[i][^1]])
                    .Set(PdfName.Count, new PdfInteger(descendants[i]));
            }

            file.Write(items[i], item.Set(new PdfName("Dest"), Destination(headings[i])));
        }

        file.Write(root, new PdfDictionary()
            .Set(PdfName.Type, new PdfName("Outlines"))
            .Set(new PdfName("First"), items[top[0]])
            .Set(new PdfName("Last"), items[top[^1]])
            .Set(PdfName.Count, new PdfInteger(headings.Count)));
        return root;
    }

    // The section's named destination, or the heading's place, keeping the viewer's left edge and zoom (LK-04).
    private static PdfObject Destination(PdfHeading heading) => heading.Section is { } section
        ? PdfString.FromText(section)
        : new PdfArray(heading.Page, new PdfName("XYZ"), PdfNull.Instance, new PdfReal(heading.Top), PdfNull.Instance);
}
