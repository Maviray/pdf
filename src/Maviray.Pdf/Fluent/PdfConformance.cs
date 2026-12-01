namespace Maviray.Pdf;

/// <summary>The PDF/A standard a file conforms to, for archiving it.</summary>
public enum PdfConformance
{
    /// <summary>An ordinary PDF 1.7 file, unless the document has an e-invoice: that makes it PDF/A-3b.</summary>
    None,

    /// <summary>PDF/A-2b: ISO 19005-2, level B. The file looks the same in every conforming viewer, now and later. It
    /// can't have attachments.</summary>
    PdfA2b,

    /// <summary>PDF/A-3b: ISO 19005-3, level B. As PDF/A-2b, and the file may carry attachments of any kind.</summary>
    PdfA3b,
}
