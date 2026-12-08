namespace Maviray.Pdf.Drawing;

/// <summary>
/// A link to a place on a page, through an explicit destination (spec LK-04): a contents entry's link to a heading that
/// has no section (P3.8 plan, ruling 8).
/// </summary>
/// <param name="Page">The page, counted from 1 through the whole document.</param>
/// <param name="Top">The place's top, in points up from the page's bottom edge.</param>
internal sealed record PlaceTarget(int Page, double Top) : LinkTarget;
