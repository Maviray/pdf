namespace Maviray.Pdf.Writer;

/// <summary>A file attached to the document (spec E-05). Its caller has checked the name and the MIME type.</summary>
/// <param name="FileName">The name, which isn't a path.</param>
/// <param name="Content">The bytes, which nobody changes any more.</param>
/// <param name="MimeType">Such as <c>text/xml</c>.</param>
/// <param name="Description">What the file is, or null for none.</param>
/// <param name="Relationship">What the file is to the document.</param>
/// <param name="ModificationDate">When the file was last changed, or null for the document's creation date.</param>
internal sealed record PdfAttachment(
    string FileName,
    ReadOnlyMemory<byte> Content,
    string MimeType,
    string? Description,
    AttachmentRelationship Relationship,
    DateTimeOffset? ModificationDate);
