using System.IO.Compression;

namespace Maviray.Pdf.Writer;

/// <summary>Settings for one file written by <see cref="PdfFileWriter"/>.</summary>
internal sealed class PdfWriterOptions
{
    /// <summary>
    /// How streams are compressed (spec D-08). <see cref="CompressionLevel.NoCompression"/> writes stream data as it is,
    /// with no filter, so a content stream can be read in the file. The XMP metadata is never compressed (E-02).
    /// </summary>
    public CompressionLevel CompressionLevel { get; init; } = CompressionLevel.Optimal;

    /// <summary>
    /// The 16 bytes of the trailer's <c>/ID</c>, or null for random bytes (spec D-07). Tests set it so the output is
    /// predictable.
    /// </summary>
    public byte[]? FileId { get; init; }

    /// <summary>
    /// Whether the <c>/ID</c> is the first 16 bytes of the SHA-256 of every byte written before the trailer, which
    /// deterministic mode uses (L-13). With <see cref="ObjectStreams"/>, it is of every byte written before the
    /// cross-reference stream, then the entries it holds (OS-02). It can't be combined with <see cref="FileId"/>.
    /// </summary>
    public bool HashedFileId { get; init; }

    /// <summary>
    /// Whether every object that isn't a stream goes into an object stream, and a cross-reference stream takes the place
    /// of the table and the trailer (spec OS-01, OS-02). Off, the file is written as D-05 has it.
    /// </summary>
    public bool ObjectStreams { get; init; }

    /// <summary>
    /// How images with more pixels than their draws need are scaled down (P4 image downsampling spec, DS-01 and DS-02), or
    /// null to write every image as it is, when it is first drawn.
    /// </summary>
    public ImageDownsampling? Downsampling { get; init; }

    /// <summary>Whether no image is decoded and compressed again as a JPEG (P4 image formats spec, IF-04).</summary>
    public bool ExactPixels { get; init; }

    /// <summary>The values of the document information dictionary (L-12) and the XMP metadata (E-02), or null for the
    /// producer alone.</summary>
    public PdfDocumentInfo? Info { get; init; }

    /// <summary>The language of the catalog's <c>/Lang</c> (L-12) and the XMP metadata (E-02), a BCP 47 tag the caller
    /// checked, or null for none.</summary>
    public string? Language { get; init; }

    /// <summary>The profile of the e-invoice among the attachments, which the XMP metadata names (E-06), or null.</summary>
    public FacturXProfile? FacturX { get; init; }

    /// <summary>The attached files, in the order of <c>/AF</c> (E-05).</summary>
    public IReadOnlyList<PdfAttachment> Attachments { get; init; } = [];

    /// <summary>The standard the file conforms to (E-03). It adds the PDF/A identification and the output intent, and
    /// limits the number of objects (E-04).</summary>
    public PdfConformance Conformance { get; init; }
}
