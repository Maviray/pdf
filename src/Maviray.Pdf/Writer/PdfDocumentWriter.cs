using System.Text;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Fonts;

namespace Maviray.Pdf.Writer;

/// <summary>
/// Writes a document page by page on top of <see cref="PdfFileWriter"/> (spec D-06). Each page is written as soon as it
/// ends, and only its reference is kept. The page tree and the catalog are written at <see cref="Close"/>. The page tree
/// is flat in P0.
/// </summary>
internal sealed class PdfDocumentWriter : IDisposable
{
    // How deep PDF/A lets graphics states nest, q in q: ISO 19005-2's limit, veraPDF's rule 6.1.13-8 (P3.19 review,
    // minor 3).
    private const int PdfANestingLimit = 28;

    private readonly PdfFileWriter _file;
    private readonly FontResources _fonts;
    private readonly ImageResources _images;
    private readonly PdfReference _pageTree;
    private readonly PdfWriterOptions _options;
    private readonly PdfArray _kids = [];
    private readonly List<(string Name, PdfReference Page, double Top)> _destinations = [];
    private readonly List<PdfHeading> _headings = [];
    private readonly List<(int Page, NumberFormat Format, int Start)> _labels = [];
    private readonly Dictionary<int, PdfReference> _reservedPages = [];
    private PdfPageWriter? _openPage;
    private bool _closed;

    public PdfDocumentWriter(Stream output, PdfWriterOptions? options = null)
    {
        _options = options ?? new PdfWriterOptions();
        _file = new PdfFileWriter(output, _options);
        _fonts = new FontResources(_file);
        _images = new ImageResources(_file, _options.Downsampling, _options.ExactPixels);

        // Reserved first, so every page dictionary can name its /Parent as soon as it is written.
        _pageTree = _file.Reserve();
    }

    /// <summary>
    /// This document's embedded font for <paramref name="font"/>, the same instance for the same font (spec F-10). It is
    /// written when the document closes, and only if a page set it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The document is closed.</exception>
    public EmbeddedFont EmbedFont(TrueTypeFont font)
    {
        ThrowIfClosed();
        return _fonts.Embed(font);
    }

    /// <summary>Opens a page of <paramref name="width"/> by <paramref name="height"/> points.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A size isn't a positive, finite number.</exception>
    /// <exception cref="InvalidOperationException">A page is already open, or the document is closed.</exception>
    public PdfPageWriter BeginPage(double width, double height)
    {
        ThrowIfClosed();
        ThrowIfNotPositive(width, nameof(width));
        ThrowIfNotPositive(height, nameof(height));
        if (_openPage is not null)
        {
            throw new InvalidOperationException("A page is already open. End it before beginning the next one.");
        }

        _openPage = new PdfPageWriter(width, height, _fonts, _images, _options.Conformance == PdfConformance.None ? null : PdfANestingLimit);
        return _openPage;
    }

    /// <summary>
    /// Labels the open page, and the pages after it, from <paramref name="start"/>, in <paramref name="format"/>: a range
    /// of the catalog's <c>/PageLabels</c> (spec PN-03), written when the document closes.
    /// </summary>
    /// <exception cref="InvalidOperationException">No page is open, or the document is closed.</exception>
    public void LabelPages(NumberFormat format, int start)
    {
        ThrowIfClosed();
        if (_openPage is null)
        {
            throw new InvalidOperationException("No page is open.");
        }

        _labels.Add((_kids.Count, format, start));
    }

    /// <summary>
    /// Writes the open page's content stream, then its dictionary, and releases the page (spec D-06). A page with no
    /// content gets no <c>/Contents</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException"><paramref name="page"/> isn't this document's open page, or its content
    /// has an open path or an unmatched <c>q</c>. Nothing is written then.</exception>
    public void EndPage(PdfPageWriter page)
    {
        ThrowIfClosed();
        ArgumentNullException.ThrowIfNull(page);
        if (!ReferenceEquals(page, _openPage))
        {
            throw new InvalidOperationException("That page isn't the open page of this document.");
        }

        // Finished first, so unfinished content throws before anything reaches the file.
        var content = page.Content.Finish();

        // Only the fonts this page used, each pointing at the document's one object for that font.
        var resources = new PdfDictionary();
        if (page.Content.FontsUsed.Count > 0)
        {
            var fonts = new PdfDictionary();
            foreach (var font in page.Content.FontsUsed)
            {
                fonts.Set(_fonts.NameOf(font), _fonts.ReferenceOf(font));
            }

            resources.Set(PdfName.Font, fonts);
        }

        // Only the images this page drew, each written once for the document (spec IM-07).
        if (page.Content.ImagesUsed.Count > 0)
        {
            var images = new PdfDictionary();
            foreach (var (name, reference) in page.Content.ImagesUsed)
            {
                images.Set(name, reference);
            }

            resources.Set(new PdfName("XObject"), images);
        }

        // The opacity states this page set, each a direct dictionary, named in order of first use (VG-03).
        if (page.Content.ExtGStatesUsed.Count > 0)
        {
            var states = new PdfDictionary();
            foreach (var (name, fill, stroke) in page.Content.ExtGStatesUsed)
            {
                states.Set(name, new PdfDictionary()
                    .Set(PdfName.Type, new PdfName("ExtGState"))
                    .Set(new PdfName("ca"), new PdfReal(fill))
                    .Set(new PdfName("CA"), new PdfReal(stroke)));
            }

            resources.Set(new PdfName("ExtGState"), states);
        }

        var mediaBox = new PdfArray(new PdfInteger(0), new PdfInteger(0), new PdfReal(page.Width), new PdfReal(page.Height));
        var dictionary = new PdfDictionary()
            .Set(PdfName.Type, PdfName.Page)
            .Set(PdfName.Parent, _pageTree)
            .Set(PdfName.MediaBox, mediaBox)
            .Set(PdfName.Resources, resources);

        // A page that draws a soft mask (spec IM-07) or paints with opacity (VG-03) blends in one colour space, RGB,
        // whichever viewer draws it.
        if (page.Content.NeedsTransparencyGroup)
        {
            dictionary.Set(new PdfName("Group"), new PdfDictionary()
                .Set(PdfName.Type, new PdfName("Group"))
                .Set(new PdfName("S"), new PdfName("Transparency"))
                .Set(new PdfName("CS"), new PdfName("DeviceRGB")));
        }

        if (content.Length > 0)
        {
            dictionary.Set(PdfName.Contents, _file.Write(new PdfStream(new PdfDictionary(), content)));
        }

        if (page.Links.Count > 0)
        {
            var annotations = new PdfArray();
            foreach (var link in page.Links)
            {
                annotations.Add(_file.Write(LinkAnnotation(link.Left, link.Bottom, link.Right, link.Top, link.Target, link.QuadPoints)));
            }

            dictionary.Set(new PdfName("Annots"), annotations);
        }

        // A page a link reserved is written under its reserved number (P3.8 plan, ruling 8).
        PdfReference pageReference;
        if (_reservedPages.Remove(_kids.Count + 1, out var reserved))
        {
            _file.Write(reserved, dictionary);
            pageReference = reserved;
        }
        else
        {
            pageReference = _file.Write(dictionary);
        }

        _kids.Add(pageReference);
        foreach (var (name, top) in page.Destinations)
        {
            _destinations.Add((name, pageReference, top));
        }

        foreach (var (title, level, section, top) in page.Headings)
        {
            _headings.Add(new PdfHeading(title, level, section, pageReference, top));
        }

        page.Content.Dispose();
        _openPage = null;
    }

    /// <summary>
    /// Writes the fonts, the images of a document that scales them down, the page tree, the XMP metadata, the output intent of
    /// a conforming file, the attachments, the catalog, the document information, the cross-reference table and the trailer.
    /// The metadata comes before the attachments, because an attached PDF can carry an XMP packet of its own (spec E-05).
    /// </summary>
    /// <exception cref="InvalidOperationException">A page is still open, there are no pages, or the document is closed.</exception>
    public void Close()
    {
        ThrowIfClosed();
        if (_openPage is not null)
        {
            throw new InvalidOperationException("A page is still open. End it before closing the document.");
        }

        if (_kids.Count == 0)
        {
            throw new InvalidOperationException("A document needs at least one page.");
        }

        // Shared resources come first, once each (spec D-05).
        _fonts.WriteAll();
        _images.WriteAll();

        _file.Write(_pageTree, new PdfDictionary()
            .Set(PdfName.Type, PdfName.Pages)
            .Set(PdfName.Kids, _kids)
            .Set(PdfName.Count, new PdfInteger(_kids.Count)));

        // One cleaned copy for both the Info dictionary and the XMP metadata, so they say the same (spec E-02).
        var information = (_options.Info ?? PdfDocumentInfo.None).Cleaned();
        var metadata = _file.Write(MetadataStream(information));
        var catalogDictionary = new PdfDictionary()
            .Set(PdfName.Type, PdfName.Catalog)
            .Set(PdfName.Pages, _pageTree)
            .Set(new PdfName("Metadata"), metadata);
        if (_options.Conformance != PdfConformance.None)
        {
            var profile = _file.Write(new PdfStream(new PdfDictionary().Set(new PdfName("N"), new PdfInteger(3)), SrgbProfile.Data));
            catalogDictionary.Set(new PdfName("OutputIntents"), new PdfArray(_file.Write(OutputIntent(profile))));
        }

        // The catalog's /Names holds the named destinations (LK-04), then the attachments' tree (E-05), and comes before
        // /AF, so a file without destinations is written as before (P3.6 plan, ruling 8; review, minor 4).
        var names = new PdfDictionary();
        if (Destinations() is { } destinations)
        {
            names.Set(new PdfName("Dests"), destinations);
        }

        var associated = AttachmentWriter.Write(_file, _options.Attachments, information.CreationDate, names);
        if (names.Count > 0)
        {
            catalogDictionary.Set(new PdfName("Names"), names);
        }

        if (associated is not null)
        {
            catalogDictionary.Set(new PdfName("AF"), associated);
        }

        if (_options.Language is { } language)
        {
            catalogDictionary.Set(new PdfName("Lang"), PdfString.FromText(language));
        }

        if (information.Title is not null)
        {
            catalogDictionary.Set(new PdfName("ViewerPreferences"), new PdfDictionary().Set(new PdfName("DisplayDocTitle"), PdfBoolean.True));
        }

        // BK-02: the outline, and the viewer opens with its panel showing, only when there is a heading, so a document
        // without headings is written as before (P3.7 plan, ruling 5).
        if (_headings.Count > 0)
        {
            catalogDictionary.Set(new PdfName("Outlines"), OutlineWriter.Write(_file, _headings))
                .Set(new PdfName("PageMode"), new PdfName("UseOutlines"));
        }

        // PN-03: one range for each run, inline, in page order, only when a page set restarts the numbering, so a document
        // that never does is written as before (P3.9 plan, ruling 8).
        if (_labels.Count > 0)
        {
            catalogDictionary.Set(new PdfName("PageLabels"), new PdfDictionary().Set(new PdfName("Nums"), PageLabelNumbers()));
        }

        var catalog = _file.Write(catalogDictionary);
        var infoReference = _file.Write(InfoDictionary(information));
        _file.Close(catalog, infoReference);
        _closed = true;
    }

    /// <summary>
    /// The reference of page <paramref name="pageNumber"/>, counted from 1 (spec LK-04; P3.8 plan, ruling 8): a written
    /// page's own, or one reserved for a page not written yet, which <see cref="EndPage"/> writes that page under. Only a
    /// link to a place reserves one, so a document without such a link keeps its object numbers (RG-01).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageNumber"/> is less than 1.</exception>
    internal PdfReference PageReference(int pageNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        if (pageNumber <= _kids.Count)
        {
            return (PdfReference)_kids[pageNumber - 1];
        }

        if (!_reservedPages.TryGetValue(pageNumber, out var reference))
        {
            reference = _file.Reserve();
            _reservedPages.Add(pageNumber, reference);
        }

        return reference;
    }

    // A link annotation (spec LK-04; P3.6 plan, ruling 8): no border, the print flag PDF/A needs, and a URI action for a
    // web address, the section's name as a named destination, or a place as an explicit destination at its top, keeping
    // the viewer's left edge and zoom. A turned area's corners follow its /Rect as /QuadPoints (P3.18 plan, ruling 4).
    private PdfDictionary LinkAnnotation(double left, double bottom, double right, double top, LinkTarget target, IReadOnlyList<double>? quadPoints)
    {
        var annotation = new PdfDictionary()
            .Set(PdfName.Type, new PdfName("Annot"))
            .Set(PdfName.Subtype, new PdfName("Link"))
            .Set(new PdfName("Rect"), new PdfArray(new PdfReal(left), new PdfReal(bottom), new PdfReal(right), new PdfReal(top)));
        if (quadPoints is not null)
        {
            annotation.Set(new PdfName("QuadPoints"), new PdfArray([.. quadPoints.Select(point => new PdfReal(point))]));
        }

        annotation
            .Set(new PdfName("Border"), new PdfArray(new PdfInteger(0), new PdfInteger(0), new PdfInteger(0)))
            .Set(new PdfName("F"), new PdfInteger(4));
        return target switch
        {
            AddressTarget address => annotation.Set(new PdfName("A"), new PdfDictionary()
                .Set(new PdfName("S"), new PdfName("URI"))
                .Set(new PdfName("URI"), new PdfString(Encoding.ASCII.GetBytes(address.Address)))),
            SectionTarget section => annotation.Set(new PdfName("Dest"), PdfString.FromText(section.Name)),
            PlaceTarget place => annotation.Set(
                new PdfName("Dest"),
                new PdfArray(PageReference(place.Page), new PdfName("XYZ"), PdfNull.Instance, new PdfReal(place.Top), PdfNull.Instance)),
            _ => throw new ArgumentException($"A link to {target.GetType().Name} can't be written.", nameof(target)),
        };
    }

    // The page labels' number tree (spec PN-03): one node, each range's first page, from 0, then its style, with /St only
    // when the start isn't 1, and no prefix.
    private PdfArray PageLabelNumbers()
    {
        var numbers = new PdfArray();
        foreach (var (page, format, start) in _labels)
        {
            var range = new PdfDictionary().Set(new PdfName("S"), new PdfName(Style(format)));
            if (start != 1)
            {
                range.Set(new PdfName("St"), new PdfInteger(start));
            }

            numbers.Add(new PdfInteger(page));
            numbers.Add(range);
        }

        return numbers;

        static string Style(NumberFormat format) => format switch
        {
            NumberFormat.Decimal => "D",
            NumberFormat.LowerRoman => "r",
            NumberFormat.UpperRoman => "R",
            NumberFormat.LowerLetters => "a",
            NumberFormat.UpperLetters => "A",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "The number format isn't a defined value."),
        };
    }

    // The named destinations' tree (spec LK-04): one node, its keys sorted ordinally, each an /XYZ destination at its
    // top, keeping the viewer's left edge and zoom. Null without destinations.
    private PdfDictionary? Destinations()
    {
        if (_destinations.Count == 0)
        {
            return null;
        }

        var names = new PdfArray();
        foreach (var (name, page, top) in _destinations.OrderBy(destination => destination.Name, StringComparer.Ordinal))
        {
            names.Add(PdfString.FromText(name));
            names.Add(new PdfArray(page, new PdfName("XYZ"), PdfNull.Instance, new PdfReal(top), PdfNull.Instance));
        }

        return new PdfDictionary().Set(new PdfName("Names"), names);
    }

    /// <summary>What the RGB colours of the file mean: sRGB, by its ICC <paramref name="profile"/> (spec E-03).</summary>
    private static PdfDictionary OutputIntent(PdfReference profile) => new PdfDictionary()
        .Set(PdfName.Type, new PdfName("OutputIntent"))
        .Set(new PdfName("S"), new PdfName("GTS_PDFA1"))
        .Set(new PdfName("OutputConditionIdentifier"), PdfString.FromText("sRGB IEC61966-2.1"))
        .Set(new PdfName("Info"), PdfString.FromText("sRGB IEC61966-2.1"))
        .Set(new PdfName("DestOutputProfile"), profile);

    private PdfStream MetadataStream(PdfDocumentInfo info)
    {
        var dictionary = new PdfDictionary()
            .Set(PdfName.Type, new PdfName("Metadata"))
            .Set(PdfName.Subtype, new PdfName("XML"));
        return new PdfStream(dictionary, XmpPacket.Write(info, _options.Language, _options.Conformance, _options.FacturX)) { Compress = false };
    }

    /// <summary>The document information dictionary: each value that is set, as a text string, and always <c>/Producer</c> (L-12).</summary>
    private static PdfDictionary InfoDictionary(PdfDocumentInfo info)
    {
        var dictionary = new PdfDictionary();
        void Text(string key, string? value)
        {
            if (value is not null)
            {
                dictionary.Set(new PdfName(key), PdfString.FromText(value));
            }
        }

        Text("Title", info.Title);
        Text("Author", info.Author);
        Text("Subject", info.Subject);
        Text("Keywords", info.Keywords);
        Text("Creator", info.Creator);
        Text("Producer", PdfDocumentInfo.Producer);
        if (info.CreationDate is { } date)
        {
            dictionary.Set(new PdfName("CreationDate"), PdfString.FromText(PdfDate.Format(date)));
        }

        return dictionary;
    }

    /// <summary>Returns pooled buffers. Disposing without <see cref="Close"/> leaves an incomplete file.</summary>
    public void Dispose()
    {
        _openPage?.Content.Dispose();
        _file.Dispose();
    }

    private static void ThrowIfNotPositive(double value, string paramName)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "A page size must be a positive, finite number of points.");
        }
    }

    private void ThrowIfClosed()
    {
        if (_closed)
        {
            throw new InvalidOperationException("The document is closed.");
        }
    }
}
