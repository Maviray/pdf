using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Writer;

/// <summary>The page that <see cref="PdfDocumentWriter"/> has open, with the builder for its content stream.</summary>
internal sealed class PdfPageWriter
{
    private List<(string Name, double Top)>? _destinations;
    private List<(double Left, double Bottom, double Right, double Top, LinkTarget Target, IReadOnlyList<double>? QuadPoints)>? _links;
    private List<(string Title, int Level, string? Section, double Top)>? _headings;

    internal PdfPageWriter(double width, double height, FontResources fonts, ImageResources images, int? nestingLimit = null)
    {
        Width = width;
        Height = height;
        Content = new ContentStreamBuilder(fonts, images) { NestingLimit = nestingLimit };
    }

    /// <summary>The page width in points.</summary>
    public double Width { get; }

    /// <summary>The page height in points.</summary>
    public double Height { get; }

    /// <summary>The page's content stream. <see cref="PdfDocumentWriter.EndPage"/> finishes and writes it.</summary>
    public ContentStreamBuilder Content { get; }

    /// <summary>The named destinations on the page, in the order they were added (spec LK-04).</summary>
    public IReadOnlyList<(string Name, double Top)> Destinations => _destinations ?? [];

    /// <summary>
    /// The link areas on the page, in PDF space, in the order they were added (spec LK-04): each one's bounding box, and
    /// the corners of an area that isn't an upright rectangle, or null.
    /// </summary>
    public IReadOnlyList<(double Left, double Bottom, double Right, double Top, LinkTarget Target, IReadOnlyList<double>? QuadPoints)> Links =>
        _links ?? [];

    /// <summary>
    /// Adds a link area, in PDF space: its bounding box, and for an area that isn't an upright rectangle, its four corners,
    /// x and y each, as the annotation's <c>/QuadPoints</c> list them (P3.18 plan, ruling 4).
    /// </summary>
    public void AddLink(double left, double bottom, double right, double top, LinkTarget target, IReadOnlyList<double>? quadPoints = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        (_links ??= []).Add((left, bottom, right, top, target, quadPoints));
    }

    /// <summary>The headings on the page, in the order they were added (spec BK-02).</summary>
    public IReadOnlyList<(string Title, int Level, string? Section, double Top)> Headings => _headings ?? [];

    /// <summary>Adds a heading at <paramref name="top"/>, in PDF space.</summary>
    public void AddHeading(string title, int level, string? section, double top)
    {
        ArgumentNullException.ThrowIfNull(title);
        (_headings ??= []).Add((title, level, section, top));
    }

    /// <summary>Adds a named destination at <paramref name="top"/>, in PDF space.</summary>
    public void AddDestination(string name, double top)
    {
        ArgumentNullException.ThrowIfNull(name);
        (_destinations ??= []).Add((name, top));
    }
}
