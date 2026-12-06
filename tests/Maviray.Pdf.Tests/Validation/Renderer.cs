namespace Maviray.Pdf.Tests.Validation;

/// <summary>The renderers whose renders of the gate documents are approved (spec VR-02).</summary>
internal enum Renderer
{
    /// <summary>poppler's <c>pdftoppm</c>.</summary>
    Poppler,

    /// <summary>PDFium, through pypdfium2.</summary>
    Pdfium,
}
