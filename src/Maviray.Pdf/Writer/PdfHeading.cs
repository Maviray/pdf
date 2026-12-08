namespace Maviray.Pdf.Writer;

/// <summary>A heading on a written page (spec BK-02): its title, level, chained section, page and top in PDF space.</summary>
/// <param name="Title">The bookmark's title.</param>
/// <param name="Level">The level, from 1 to 6, which decides the nesting.</param>
/// <param name="Section">The name of the section chained with it, whose named destination it points at, or null.</param>
/// <param name="Page">The page's object.</param>
/// <param name="Top">The heading's top, in PDF space.</param>
internal sealed record PdfHeading(string Title, int Level, string? Section, PdfReference Page, double Top);
