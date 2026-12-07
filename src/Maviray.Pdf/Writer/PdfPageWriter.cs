using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Writer;

/// <summary>The page that <see cref="PdfDocumentWriter"/> has open, with the builder for its content stream.</summary>
internal sealed class PdfPageWriter
{
    private List<(string Name, double Top)>? _destinations;
    private List<(double Left, double Bottom, double Right, double Top, LinkTarget Target)>? _links;
    private List<(string Title, int Level, string? Section, double Top)>? _headings;

    internal PdfPageWriter(double width, double height, FontResources fonts, ImageResources images)
    {
        Width = width;
        Height = height;
        Content = new ContentStreamBuilder(fonts, images);
    }

    /// <summary>The page width in points.</summary>
    public double Width { get; }

    /// <summary>The page height in points.</summary>
    public double Height { get; }

    /// <summary>The page's content stream. <see cref="PdfDocumentWriter.EndPage"/> finishes and writes it.</summary>
    public ContentStreamBuilder Content { get; }

    /// <summary>The named destinations on the page, in the order they were added (spec LK-04).</summary>
    public IReadOnlyList<(string Name, double Top)> Destinations => _destinations ?? [];

    /// <summary>The link areas on the page, in PDF space, in the order they were added (spec LK-04).</summary>
    public IReadOnlyList<(double Left, double Bottom, double Right, double Top, LinkTarget Target)> Links => _links ?? [];

    /// <summary>Adds a link area, in PDF space.</summary>
    public void AddLink(double left, double bottom, double right, double top, LinkTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        (_links ??= []).Add((left, bottom, right, top, target));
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
