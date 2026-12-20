namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// One embedded font as <see cref="Qpdf.EmbeddedFonts"/> reads it from the file alone (P3.28 plan, ruling 3). Names are
/// without their slash.
/// </summary>
/// <param name="BaseFont">The Type 0 font's <c>/BaseFont</c>, with its subset tag.</param>
/// <param name="CidFontSubtype">The descendant's <c>/Subtype</c>.</param>
/// <param name="CidToGidMap">The descendant's <c>/CIDToGIDMap</c>, or null when it has none.</param>
/// <param name="FontFileKey">The descriptor's key that holds the program.</param>
/// <param name="FontFileSubtype">The program stream's <c>/Subtype</c>, or null when it has none.</param>
/// <param name="Program">The program, decoded.</param>
/// <param name="DrawnCids">The CIDs the pages' text draws in the font, ascending and distinct.</param>
/// <param name="ToUnicode">The ToUnicode map's <c>bfchar</c> entries: each CID's text.</param>
internal sealed record PdfEmbeddedFont(
    string BaseFont,
    string CidFontSubtype,
    string? CidToGidMap,
    string FontFileKey,
    string? FontFileSubtype,
    byte[] Program,
    IReadOnlyList<int> DrawnCids,
    IReadOnlyDictionary<int, string> ToUnicode);
