namespace Maviray.Pdf.Writer;

/// <summary>
/// The values of the document information dictionary (spec L-12) and of the XMP metadata (E-02), each written when it is
/// set. The writer always adds <see cref="Producer"/>.
/// </summary>
internal sealed record PdfDocumentInfo(
    string? Title,
    string? Author,
    string? Subject,
    string? Keywords,
    string? Creator,
    DateTimeOffset? CreationDate)
{
    /// <summary>The software that writes the file, with its version.</summary>
    public const string Producer = "Maviray.Pdf " + PackageVersion.Value;

    /// <summary>Nothing set.</summary>
    public static PdfDocumentInfo None { get; } = new(null, null, null, null, null, null);

    /// <summary>The same values, without the characters XML can't hold, so both places can say the same (spec E-02).</summary>
    public PdfDocumentInfo Cleaned() => new(
        Clean(Title),
        Clean(Author),
        Clean(Subject),
        Clean(Keywords),
        Clean(Creator),
        CreationDate);

    private static string? Clean(string? text) => text is null ? null : XmlCharacters.Clean(text);
}
