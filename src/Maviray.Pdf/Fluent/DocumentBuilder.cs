using Maviray.Pdf.Writer;

namespace Maviray.Pdf;

/// <summary>Builds a document: its settings, its metadata, its e-invoice, its attachments and its page sets, in order.</summary>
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

    /// <summary>The profile of the e-invoice, which is the first attachment, or null when there is none.</summary>
    internal FacturXProfile? InvoiceProfile { get; private set; }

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
    /// <exception cref="InvalidOperationException">The document has an e-invoice, and readers look for its XML by
    /// <paramref name="fileName"/>: see <see cref="EInvoice"/>.</exception>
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
    /// <exception cref="InvalidOperationException">The document has an e-invoice, and readers look for its XML by
    /// <paramref name="fileName"/>: see <see cref="EInvoice"/>.</exception>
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

    /// <summary>
    /// Makes the document an e-invoice in the Factur-X / ZUGFeRD format: it attaches <paramref name="xml"/> as
    /// <c>factur-x.xml</c>, names its profile in the metadata, and makes the file PDF/A-3b. The profile is read from the XML,
    /// and nothing else of it is checked: whether the invoice is correct, and whether the pages show the same, is the
    /// caller's. The bytes are copied and stored exactly as they are.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item><description>The profiles are MINIMUM, BASIC WL, BASIC, EN 16931 and EXTENDED. MINIMUM and BASIC WL don't count
    /// as e-invoices in Germany: the finance ministry's letter of 15 October 2024 excludes them.</description></item>
    /// <item><description>The file conforms to PDF/A-3b also when no conformance is set, so saving refuses what
    /// <see cref="SettingsBuilder.Conformance"/> lists. It throws when PDF/A-2b is set.</description></item>
    /// <item><description>A deterministic document needs a creation date in its metadata.</description></item>
    /// <item><description>The guideline (BT-24) names the profile, and must be exactly the profile's: one text, with no white
    /// space around it.</description></item>
    /// <item><description>Readers look for the XML by its name, so beside an e-invoice no attachment can be named
    /// <c>factur-x.xml</c>, <c>zugferd-invoice.xml</c>, <c>xrechnung.xml</c> or <c>order-x.xml</c>. Don't attach another
    /// invoice's XML under any other name either: some readers take the first one they find for the e-invoice.</description></item>
    /// </list>
    /// </remarks>
    /// <param name="xml">The invoice as a UN/CEFACT Cross Industry Invoice, well-formed, in UTF-8, US-ASCII or ISO-8859-1,
    /// and without a DTD.</param>
    /// <exception cref="ArgumentNullException"><paramref name="xml"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="xml"/> can't be read, or isn't an invoice in one of the
    /// profiles.</exception>
    /// <exception cref="InvalidOperationException">The document already has an e-invoice, or an attachment with a name that
    /// readers look for an e-invoice's XML by.</exception>
    public DocumentBuilder EInvoice(byte[] xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        if (InvoiceProfile is not null)
        {
            throw new InvalidOperationException("The document already has an e-invoice.");
        }

        if (Attachments.Find(attachment => FacturXProfile.IsInvoiceName(attachment.FileName)) is { } taken)
        {
            throw new InvalidOperationException(
                $"The document has an attachment named '{taken.FileName}', and readers look for an e-invoice's XML by that name.");
        }

        // The profile of the copy, so it can't be another one's, whatever happens to the array.
        byte[] copy = [.. xml];
        var profile = InvoiceXml.ReadProfile(copy);
        InvoiceProfile = profile;
        Attachments.Insert(0, new PdfAttachment(
            FacturXProfile.FileName, copy, "text/xml", "Factur-X invoice", profile.Relationship, ModificationDate: null));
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
        if (InvoiceProfile is not null && FacturXProfile.IsInvoiceName(fileName))
        {
            throw new InvalidOperationException(
                $"The document has an e-invoice, so no attachment can be named '{fileName}': readers look for an e-invoice's XML by that name.");
        }

        if (_attachmentNames.Contains(fileName))
        {
            throw new ArgumentException(
                $"The document already has an attachment named '{fileName}'. Names are compared without case.",
                nameof(fileName));
        }
    }
}
