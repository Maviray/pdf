using System.Diagnostics.CodeAnalysis;

namespace Maviray.Pdf;

/// <summary>
/// How a page set writes its page numbers, set by <see cref="PageBuilder.PageNumbers"/> (spec PN-01, PN-04), and a list
/// its items' numbers, set by <see cref="ListBuilder.Numbered"/> (LS-01).
/// </summary>
public enum NumberFormat
{
    /// <summary>1, 2, 3, in ASCII digits, with no grouping.</summary>
    [SuppressMessage("Naming", "CA1720:Identifier contains type name", Justification = "The spec's name (NV-01), as PDF's page labels call the style decimal.")]
    Decimal,

    /// <summary>i, ii, iii, iv, in lowercase Roman numerals, up to 3,999.</summary>
    LowerRoman,

    /// <summary>I, II, III, IV, in uppercase Roman numerals, up to 3,999.</summary>
    UpperRoman,

    /// <summary>a to z, then aa to zz, then aaa, and on, as PDF's page labels count, up to 3,999.</summary>
    LowerLetters,

    /// <summary>A to Z, then AA to ZZ, then AAA, and on, as PDF's page labels count, up to 3,999.</summary>
    UpperLetters,
}
