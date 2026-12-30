using System.IO.Compression;

namespace Maviray.Pdf;

/// <summary>How a document is generated: deterministic output, compression, its images' resolution, its fonts, and where
/// diagnostics go.</summary>
public sealed class SettingsBuilder
{
    internal SettingsBuilder()
    {
    }

    internal bool IsDeterministic { get; private set; }

    internal CompressionLevel CompressionLevel { get; private set; } = CompressionLevel.Optimal;

    internal PdfConformance ConformanceLevel { get; private set; }

    internal bool UsesObjectStreams { get; private set; }

    internal (double Resolution, int Quality)? Downsampling { get; private set; }

    /// <summary>Whether no image is compressed again as a JPEG, which the <c>Maviray.Pdf.Images</c> package sets.</summary>
    internal bool UsesExactPixels { get; set; }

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
    /// Scales down the images that have more pixels than their size on the page needs, which makes a document of photos much
    /// smaller. An image drawn at more than 1.5 times <paramref name="resolution"/> gets the pixels that
    /// <paramref name="resolution"/> asks for: a JPEG, a lossy WebP or a TIFF of JPEG data is written as a JPEG of
    /// <paramref name="quality"/>, and any other image losslessly. An image that is smaller as it is stays as it is. An image
    /// file is still written once, at the largest size that its draws need. One that can't be scaled is written as it is, with
    /// a <see cref="DiagnosticKind.ImageNotDownsampled"/> diagnostic. Off unless set, and the last call counts.
    /// </summary>
    /// <remarks>
    /// The images are decoded and scaled one at a time while the document is saved, so saving takes longer: for a JPEG of 12
    /// megapixels, a few tenths of a second. One image can take up to 256 MiB of memory meanwhile, and one that would take more
    /// is written as it is. Leave this off where there is less memory to spare. A lossy WebP can take more, some 400 MiB at 89
    /// megapixels, which is the most that is read, and nearly as much without this setting: it is made into a JPEG at its full
    /// size either way, and with the setting the shorter of the two JPEGs is kept.
    /// </remarks>
    /// <param name="resolution">The pixels per inch to scale down to, for example 150, or 300 for print.</param>
    /// <param name="quality">The quality of a JPEG, a lossy WebP or a TIFF of JPEG data that is scaled down, from 1, the smallest
    /// file, to 100, which quantizes least.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="resolution"/> isn't a finite number above 0, or
    /// <paramref name="quality"/> isn't from 1 to 100.</exception>
    public SettingsBuilder DownsampleImages(double resolution, int quality = 85)
    {
        if (!(double.IsFinite(resolution) && resolution > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(resolution), resolution, "A resolution is a finite number of pixels per inch above 0.");
        }

        if (quality is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(quality), quality, "A JPEG's quality runs from 1 to 100.");
        }

        Downsampling = (resolution, quality);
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
    /// attachment's description longer than 32,767 bytes as a PDF string, a CMYK JPEG or TIFF without a usable colour profile,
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
