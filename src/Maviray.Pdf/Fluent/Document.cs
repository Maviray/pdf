using Maviray.Pdf.Drawing;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf;

/// <summary>
/// A PDF document, described by a compose callback. Each save runs the callback again and generates the document, so a
/// document can be saved many times, and from many threads.
/// </summary>
public sealed class Document
{
    private readonly Action<DocumentBuilder> _compose;

    private Document(Action<DocumentBuilder> compose) => _compose = compose;

    /// <summary>A document described by <paramref name="compose"/>, which adds its settings, metadata and page sets.</summary>
    /// <param name="compose">Builds the document; it runs again on every save.</param>
    /// <exception cref="ArgumentNullException"><paramref name="compose"/> is null.</exception>
    public static Document Create(Action<DocumentBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        return new Document(compose);
    }

    /// <summary>Writes the document to <paramref name="output"/>, which stays open.</summary>
    /// <param name="output">A writable stream; it needn't seek.</param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The document has no page sets, a builder was misused, a font is drawn
    /// for more than 65,534 pairs of glyph and text, a CFF font that may not be subset would embed more than 65,535 glyphs
    /// (all its glyphs, and a glyph drawn for two texts twice), or the document holds what the standard it conforms to
    /// forbids: see <see cref="SettingsBuilder.Conformance"/>.</exception>
    /// <exception cref="ArgumentException">Two sections have one name.</exception>
    /// <exception cref="LayoutException">Content can't be laid out, a character isn't in its font and the document
    /// conforms to PDF/A, a link is drawn to a name no drawn section has, or a page component's section takes a name another
    /// section has. Whatever was written before stays in the stream.</exception>
    /// <exception cref="InvalidDataException">A font is damaged, or an image the compose callback reads. Whatever was
    /// written before stays in the stream.</exception>
    /// <exception cref="NotSupportedException">The compose callback reads an image the library can't draw, or a CFF font has
    /// a glyph that computes values.</exception>
    public void Save(Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);
        Generate(output);
    }

    /// <summary>
    /// Writes the document to the file at <paramref name="path"/>: first to a temporary file beside it, which is moved
    /// into place when generation succeeds. A failure leaves any existing file unchanged and deletes the temporary file,
    /// unless another program holds it.
    /// </summary>
    /// <param name="path">The file's path.</param>
    /// <exception cref="ArgumentException"><paramref name="path"/> is null or empty, or two sections have one name.</exception>
    /// <exception cref="InvalidOperationException">The document has no page sets, a builder was misused, a font is drawn
    /// for more than 65,534 pairs of glyph and text, a CFF font that may not be subset would embed more than 65,535 glyphs
    /// (all its glyphs, and a glyph drawn for two texts twice), or the document holds what the standard it conforms to
    /// forbids: see <see cref="SettingsBuilder.Conformance"/>.</exception>
    /// <exception cref="LayoutException">Content can't be laid out, a character isn't in its font and the document
    /// conforms to PDF/A, a link is drawn to a name no drawn section has, or a page component's section takes a name another
    /// section has.</exception>
    /// <exception cref="InvalidDataException">A font is damaged, or an image the compose callback reads.</exception>
    /// <exception cref="NotSupportedException">The compose callback reads an image the library can't draw, or a CFF font has
    /// a glyph that computes values.</exception>
    /// <exception cref="IOException">The file can't be written or moved.</exception>
    public void Save(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var target = Path.GetFullPath(path);
        var temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                Generate(stream);
            }

            File.Move(temporary, target, overwrite: true);
        }
        catch
        {
            DeleteQuietly(temporary);
            throw;
        }
    }

    /// <summary>The document as the bytes of a PDF file.</summary>
    /// <exception cref="InvalidOperationException">The document has no page sets, a builder was misused, a font is drawn
    /// for more than 65,534 pairs of glyph and text, a CFF font that may not be subset would embed more than 65,535 glyphs
    /// (all its glyphs, and a glyph drawn for two texts twice), or the document holds what the standard it conforms to
    /// forbids: see <see cref="SettingsBuilder.Conformance"/>.</exception>
    /// <exception cref="ArgumentException">Two sections have one name.</exception>
    /// <exception cref="LayoutException">Content can't be laid out, a character isn't in its font and the document
    /// conforms to PDF/A, a link is drawn to a name no drawn section has, or a page component's section takes a name another
    /// section has.</exception>
    /// <exception cref="InvalidDataException">A font is damaged, or an image the compose callback reads.</exception>
    /// <exception cref="NotSupportedException">The compose callback reads an image the library can't draw, or a CFF font has
    /// a glyph that computes values.</exception>
    public byte[] ToBytes()
    {
        using var stream = new MemoryStream();
        Generate(stream);
        return stream.ToArray();
    }

    // The cleanup after a failed save. Its own failure, such as another program holding the file, must not hide the
    // error that made the save fail.
    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void Generate(Stream output)
    {
        var started = DateTimeOffset.Now;
        var builder = new DocumentBuilder();
        _compose(builder);
        if (builder.Pages.Count == 0)
        {
            throw new InvalidOperationException("A document needs at least one page set: call Page in the compose callback.");
        }

        var settings = builder.SettingsBuilder;
        var metadata = builder.MetadataBuilder;
        var images = new PlacedImages();
        var sections = new SectionNames();
        var sets = builder.Pages.Select(page => page.Build(settings.Registry, images, sections, settings.Hyphenations, metadata.LanguageTag)).ToList();
        var info = new PdfDocumentInfo(
            metadata.TitleText,
            metadata.AuthorText,
            metadata.SubjectText,
            metadata.KeywordsText,
            metadata.CreatorText,
            metadata.Date ?? (settings.IsDeterministic ? null : started));

        // As they are now: a diagnostic's handler could attach another file, or make the document an e-invoice, while it is
        // written, unchecked.
        PdfAttachment[] attachments = [.. builder.Attachments];
        var invoice = builder.InvoiceProfile;

        // Everything that can be refused without laying out is, before the writer touches the output (spec E-08).
        var conformance = ConformanceRules.Resolve(settings.ConformanceLevel, invoice);
        ConformanceRules.Check(conformance, sets, info, metadata.LanguageTag, attachments, invoice, images.Images);

        // Made before the options: when the writer closes, it reports to it the images that it couldn't scale down (DS-07).
        var downsampling = settings.Downsampling;
        var diagnostics = new DiagnosticSink(
            settings.Handler,
            refusesMissingGlyphs: conformance != PdfConformance.None,
            refusesCmykColors: conformance != PdfConformance.None,
            keepsImagePlaces: downsampling is not null);
        var options = new PdfWriterOptions
        {
            CompressionLevel = settings.CompressionLevel,
            HashedFileId = settings.IsDeterministic,
            ObjectStreams = settings.UsesObjectStreams,
            Language = metadata.LanguageTag,
            Info = info,
            Conformance = conformance,
            Attachments = attachments,
            FacturX = invoice,
            Downsampling = downsampling is { } asked
                ? new ImageDownsampling(asked.Resolution, asked.Quality, diagnostics.ImageNotDownsampled)
                : null,
            ExactPixels = settings.UsesExactPixels,
        };

        // The writer opens after the layout passes, so a document that can't be laid out writes nothing (P2.15 plan,
        // ruling 2).
        PdfDocumentWriter? writer = null;
        try
        {
            LayoutEngine.Generate(
                sets,
                () =>
                {
                    // A page component's images exist only once it is laid out: they joined the list in the layout
                    // passes, and are checked before the writer touches the output (P2.15 plan, ruling 8).
                    if (sets.Any(set => set.UsesPageInfo))
                    {
                        ConformanceRules.Check(conformance, sets, info, metadata.LanguageTag, attachments, invoice, images.Images);
                    }

                    writer = new PdfDocumentWriter(output, options);
                    return new PdfCanvas(writer);
                },
                diagnostics);
            writer!.Close();
        }
        finally
        {
            writer?.Dispose();
        }
    }
}
