namespace Maviray.Pdf;

/// <summary>What an attached file is to the document it is attached to.</summary>
public enum AttachmentRelationship
{
    /// <summary>No relationship is known, or none of the others fits.</summary>
    Unspecified,

    /// <summary>The file the document was made from, such as a word processor's.</summary>
    Source,

    /// <summary>The data behind what the document shows, such as a table's figures.</summary>
    Data,

    /// <summary>Another form of what the document shows, such as an invoice's XML.</summary>
    Alternative,

    /// <summary>An addition to what the document shows, such as a time sheet to an invoice.</summary>
    Supplement,
}
