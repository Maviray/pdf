namespace Maviray.Pdf.Layout;

/// <summary>
/// Where a layout pass drew a heading (spec TC-02): its title, level and chained section, the page it is first drawn on,
/// and its top on that page, in PDF space, as its bookmark points at it (P3.8 plan, ruling 3).
/// </summary>
/// <param name="Title">The heading's title.</param>
/// <param name="Level">Its level, from 1 to 6.</param>
/// <param name="Section">The name of the section chained with it, or null.</param>
/// <param name="Page">The page it is first drawn on, counted from 1 through the whole document.</param>
/// <param name="Top">Its top, in points up from the page's bottom edge.</param>
internal sealed record PlacedHeading(string Title, int Level, string? Section, int Page, double Top);
