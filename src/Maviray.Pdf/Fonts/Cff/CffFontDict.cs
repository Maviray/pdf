namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// What a glyph's program needs of its Font DICT (P3.24 plan, ruling 6): the Private DICT, its local Subrs, and the
/// widths that a program's width counts from. A name-keyed font has one, from its Top DICT, whose <see cref="Dict"/> is
/// null; a CID-keyed font has one per entry of its FDArray.
/// </summary>
/// <param name="Dict">The Font DICT, or null for a name-keyed font's.</param>
/// <param name="Private">The Private DICT.</param>
/// <param name="LocalSubrs">The local Subrs, or null when the Private DICT gives none.</param>
/// <param name="DefaultWidth">The Private DICT's defaultWidthX, 0 when absent.</param>
/// <param name="NominalWidth">The Private DICT's nominalWidthX, 0 when absent.</param>
internal sealed record CffFontDict(CffDict? Dict, CffDict Private, CffIndex? LocalSubrs, double DefaultWidth, double NominalWidth);
