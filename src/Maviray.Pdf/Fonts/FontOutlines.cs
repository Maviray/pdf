namespace Maviray.Pdf.Fonts;

/// <summary>
/// Which table holds a font's glyph outlines. The sfnt version decides, as the OpenType specification has it: <c>OTTO</c>
/// means <c>CFF </c>, and any other version means <c>glyf</c>, even beside a <c>CFF </c> table (P3.24 plan, ruling 9).
/// </summary>
internal enum FontOutlines
{
    /// <summary>Quadratic outlines in <c>glyf</c>, found through <c>loca</c>.</summary>
    TrueType,

    /// <summary>Type 2 programs in <c>CFF </c>.</summary>
    Cff,
}
