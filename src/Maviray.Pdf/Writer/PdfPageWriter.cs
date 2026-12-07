namespace Maviray.Pdf.Writer;

/// <summary>The page that <see cref="PdfDocumentWriter"/> has open, with the builder for its content stream.</summary>
internal sealed class PdfPageWriter
{
    private List<(string Name, double Top)>? _destinations;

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

    /// <summary>Adds a named destination at <paramref name="top"/>, in PDF space.</summary>
    public void AddDestination(string name, double top)
    {
        ArgumentNullException.ThrowIfNull(name);
        (_destinations ??= []).Add((name, top));
    }
}
