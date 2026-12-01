using Maviray.Pdf.Writer;

namespace Maviray.Pdf;

/// <summary>Builds a document: its settings, its metadata, its attachments and its page sets, in order.</summary>
public sealed class DocumentBuilder
{
    private readonly HashSet<string> _attachmentNames = new(StringComparer.OrdinalIgnoreCase);

    internal DocumentBuilder()
    {
    }

    internal SettingsBuilder SettingsBuilder { get; } = new();

    internal MetadataBuilder MetadataBuilder { get; } = new();

    internal List<PageBuilder> Pages { get; } = [];

    internal List<PdfAttachment> Attachments { get; } = [];

    /// <summary>How the document is generated.</summary>
    /// <param name="configure">Sets the settings.</param>
    public DocumentBuilder Settings(Action<SettingsBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(SettingsBuilder);
        return this;
    }

    /// <summary>The document's information: its title, author, language and more.</summary>
    /// <param name="configure">Sets the metadata.</param>
    public DocumentBuilder Metadata(Action<MetadataBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(MetadataBuilder);
        return this;
    }

    /// <summary>
    /// Attaches a file to the document. Viewers list it among the document's attachments. The content is copied, so the
    /// array can be used again. A PDF/A-2b document can't have attachments, and a PDF/A-3b one can.
    /// </summary>
    /// <param name="fileName">The file's name, which isn't a path: 1 to 255 characters, without <c>/ \ : * ? " &lt; &gt; |</c>,
    /// control characters or half a surrogate pair, and neither <c>.</c> nor <c>..</c>. Two attachments of a document can't
    /// have the same name, compared without case.</param>
    /// <param name="content">The file's bytes, which are stored exactly as they are.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="fileName"/> isn't a file name, or an attachment has it.</exception>
    public DocumentBuilder Attachment(string fileName, byte[] content) => Attachment(fileName, content, _ => { });

    /// <summary>
    /// Attaches a file to the document, and describes it. Viewers list it among the document's attachments. The content is
    /// copied, so the array can be used again. A PDF/A-2b document can't have attachments, and a PDF/A-3b one can.
    /// </summary>
    /// <param name="fileName">The file's name, which isn't a path: 1 to 255 characters, without <c>/ \ : * ? " &lt; &gt; |</c>,
    /// control characters or half a surrogate pair, and neither <c>.</c> nor <c>..</c>. Two attachments of a document can't
    /// have the same name, compared without case.</param>
    /// <param name="content">The file's bytes, which are stored exactly as they are.</param>
    /// <param name="configure">Sets the file's type, description, relationship and date.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="fileName"/> isn't a file name, or an attachment has it.</exception>
    public DocumentBuilder Attachment(string fileName, byte[] content, Action<AttachmentBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(configure);
        if (!AttachmentRules.IsFileName(fileName))
        {
            throw new ArgumentException(
                $"'{fileName}' isn't a file name: an attachment's is 1 to 255 characters, without / \\ : * ? \" < > |, control characters or half a surrogate pair, and isn't '.' or '..'.",
                nameof(fileName));
        }

        ThrowIfAttached(fileName);
        byte[] copy = [.. content];
        var file = new AttachmentBuilder();
        configure(file);

        // Again, because the callback may have attached a file of that name.
        ThrowIfAttached(fileName);
        _attachmentNames.Add(fileName);
        Attachments.Add(new PdfAttachment(fileName, copy, file.Type, file.Text, file.Relation, file.Date));
        return this;
    }

    /// <summary>A page set: pages of one size and margins, whose content flows across as many pages as it needs. Each
    /// page set starts on a new page, and page numbers run through the whole document.</summary>
    /// <param name="compose">Builds the page set.</param>
    public DocumentBuilder Page(Action<PageBuilder> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        var page = new PageBuilder();
        compose(page);
        Pages.Add(page);
        return this;
    }

    private void ThrowIfAttached(string fileName)
    {
        if (_attachmentNames.Contains(fileName))
        {
            throw new ArgumentException(
                $"The document already has an attachment named '{fileName}'. Names are compared without case.",
                nameof(fileName));
        }
    }
}
