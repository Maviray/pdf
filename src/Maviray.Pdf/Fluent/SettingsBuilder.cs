using System.IO.Compression;

namespace Maviray.Pdf;

/// <summary>How a document is generated: deterministic output, compression, its fonts, and where diagnostics go.</summary>
public sealed class SettingsBuilder
{
    internal SettingsBuilder()
    {
    }

    internal bool IsDeterministic { get; private set; }

    internal CompressionLevel CompressionLevel { get; private set; } = CompressionLevel.Optimal;

    internal PdfConformance ConformanceLevel { get; private set; }

    internal bool UsesObjectStreams { get; private set; }

    internal FontRegistry Registry { get; private set; } = FontRegistry.Default;

    internal HyphenationRegistry Hyphenations { get; private set; } = HyphenationRegistry.Default;

    internal Action<Diagnostic>? Handler { get; private set; }

    /// <summary>
    /// The hyphenation patterns the document's text uses, by language (HY-01, HY-02): <see cref="HyphenationRegistry.Default"/>
    /// unless set. Text in a language the registry has patterns for is hyphenated.
    /// </summary>
    /// <param name="registry">The registry.</param>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/> is null.</exception>
    public SettingsBuilder Hyphenation(HyphenationRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        Hyphenations = registry;
        return this;
    }

    /// <summary>
    /// Deterministic output: the same document and settings give identical bytes on every platform. The file's ID is
    /// a hash of its content, and a creation date is written only when the metadata sets one.
    /// </summary>
    /// <param name="value">True to turn it on, false to turn it off again.</param>
    public SettingsBuilder Deterministic(bool value = true)
    {
        IsDeterministic = value;
        return this;
    }

    /// <summary>How the content, the fonts and the attachments are compressed, and, with <see cref="ObjectStreams"/>,
    /// the object streams and the cross-reference stream; <see cref="CompressionLevel.Optimal"/> unless set. The XMP
    /// metadata is never compressed.</summary>
    /// <param name="level">The level.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> isn't a defined value.</exception>
    public SettingsBuilder Compression(CompressionLevel level)
    {
        if (!Enum.IsDefined(level))
        {
            throw new ArgumentOutOfRangeException(nameof(level), level, "The compression level isn't a defined value.");
        }

        CompressionLevel = level;
        return this;
    }

    /// <summary>
    /// Packs every object that isn't a stream into object streams, indexed by a cross-reference stream, which often
    /// makes the file smaller. Both are compressed as <see cref="Compression"/> sets. Readers older than PDF 1.5 can't
    /// open such a file. Off unless set.
    /// </summary>
    /// <param name="value">True to turn it on, false to turn it off again.</param>
    public SettingsBuilder ObjectStreams(bool value = true)
    {
        UsesObjectStreams = value;
        return this;
    }

    /// <summary>
    /// The PDF/A standard the file conforms to; <see cref="PdfConformance.None"/> unless set, and
    /// <see cref="PdfConformance.PdfA3b"/> for an e-invoice. A conforming file says which standard it conforms to, and carries
    /// an sRGB profile for its colours. Saving refuses what PDF/A forbids:
    /// <list type="bullet">
    /// <item><description>a character its font doesn't have, or a CMYK colour, with a <see cref="LayoutException"/> from the
    /// page that draws it;</description></item>
    /// <item><description>a page side under 3 or over 14,400 points, a text of the metadata, a language tag or an
    /// attachment's description longer than 32,767 bytes as a PDF string, a CMYK JPEG without a usable colour profile,
    /// in PDF/A-2b any attachment, and in PDF/A-3b an attachment without a date when the document has none either, with
    /// an <see cref="InvalidOperationException"/> before anything is written;</description></item>
    /// <item><description>a font that is damaged where the document uses it, with an
    /// <see cref="InvalidDataException"/>;</description></item>
    /// <item><description>graphics states nested more than 28 deep on a page, by transforms, rounded corners and clips, with
    /// an <see cref="InvalidOperationException"/> where the page draws them;</description></item>
    /// <item><description>more than 8,388,607 PDF objects, with an <see cref="InvalidOperationException"/>.</description></item>
    /// </list>
    /// </summary>
    /// <param name="conformance">The standard.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="conformance"/> isn't a defined value.</exception>
    public SettingsBuilder Conformance(PdfConformance conformance)
    {
        if (!Enum.IsDefined(conformance))
        {
            throw new ArgumentOutOfRangeException(nameof(conformance), conformance, "The conformance isn't a defined value.");
        }

        ConformanceLevel = conformance;
        return this;
    }

    /// <summary>The registry the document's font families come from; <see cref="FontRegistry.Default"/> unless set.</summary>
    /// <param name="registry">The registry.</param>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/> is null.</exception>
    public SettingsBuilder Fonts(FontRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        Registry = registry;
        return this;
    }

    /// <summary>Called on the generating thread for each diagnostic, such as a missing glyph. Without it, they are dropped.</summary>
    /// <param name="handler">The handler.</param>
    /// <exception cref="ArgumentNullException"><paramref name="handler"/> is null.</exception>
    public SettingsBuilder OnDiagnostic(Action<Diagnostic> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        Handler = handler;
        return this;
    }
}
