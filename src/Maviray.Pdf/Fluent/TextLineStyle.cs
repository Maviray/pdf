using System.Diagnostics.CodeAnalysis;

namespace Maviray.Pdf;

/// <summary>How an underline or a strikethrough is drawn (spec SP-03).</summary>
public enum TextLineStyle
{
    /// <summary>One solid line. The default.</summary>
    Solid = 0,

    /// <summary>Two solid lines. The text's line grows where they reach past it.</summary>
    [SuppressMessage("Naming", "CA1720:Identifier contains type name", Justification = "The spec's name (NA-01), as word processors call the style double.")]
    Double = 1,

    /// <summary>A row of round dots.</summary>
    Dotted = 2,

    /// <summary>Dashes.</summary>
    Dashed = 3,

    /// <summary>A wave. The text's line grows where it reaches past it.</summary>
    Wavy = 4,
}
