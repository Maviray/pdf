namespace Maviray.Pdf;

/// <summary>Describes one attached file: its type, what it is, and what it is to the document.</summary>
public sealed class AttachmentBuilder
{
    internal AttachmentBuilder()
    {
    }

    internal string Type { get; private set; } = "application/octet-stream";

    internal string? Text { get; private set; }

    internal AttachmentRelationship Relation { get; private set; }

    internal DateTimeOffset? Date { get; private set; }

    /// <summary>The file's MIME type; <c>application/octet-stream</c> unless set.</summary>
    /// <param name="mimeType">Two names joined by a slash, such as <c>text/xml</c>, of ASCII letters, digits and
    /// <c>. + - _</c>, with at most 127 characters in all.</param>
    /// <exception cref="ArgumentNullException"><paramref name="mimeType"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="mimeType"/> isn't a MIME type.</exception>
    public AttachmentBuilder MimeType(string mimeType)
    {
        ArgumentNullException.ThrowIfNull(mimeType);
        if (!AttachmentRules.IsMimeType(mimeType))
        {
            throw new ArgumentException(
                $"'{mimeType}' isn't a MIME type: write two names joined by a slash, such as text/xml, of letters, digits and . + - _, with at most 127 characters in all.",
                nameof(mimeType));
        }

        Type = mimeType;
        return this;
    }

    /// <summary>What the file is, which viewers show beside its name. None unless set.</summary>
    /// <param name="description">The description.</param>
    /// <exception cref="ArgumentNullException"><paramref name="description"/> is null.</exception>
    public AttachmentBuilder Description(string description)
    {
        ArgumentNullException.ThrowIfNull(description);
        Text = description;
        return this;
    }

    /// <summary>What the file is to the document; <see cref="AttachmentRelationship.Unspecified"/> unless set.</summary>
    /// <param name="relationship">The relationship.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="relationship"/> isn't a defined value.</exception>
    public AttachmentBuilder Relationship(AttachmentRelationship relationship)
    {
        if (!Enum.IsDefined(relationship))
        {
            throw new ArgumentOutOfRangeException(nameof(relationship), relationship, "The relationship isn't a defined value.");
        }

        Relation = relationship;
        return this;
    }

    /// <summary>
    /// When the file was last changed. Unless set, it is the document's creation date, if it has one. PDF/A-3b needs one of
    /// the two, and a deterministic document has a creation date only when its metadata sets one.
    /// </summary>
    /// <param name="date">The date and time, with its offset.</param>
    public AttachmentBuilder ModificationDate(DateTimeOffset date)
    {
        Date = date;
        return this;
    }
}
