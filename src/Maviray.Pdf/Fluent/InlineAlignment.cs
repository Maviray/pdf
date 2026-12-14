namespace Maviray.Pdf;

/// <summary>Where an element set in a text's line stands in it (spec IE-01).</summary>
public enum InlineAlignment
{
    /// <summary>The element's bottom stands on the line's baseline. The default.</summary>
    Baseline = 0,

    /// <summary>
    /// The element's middle is above the line's baseline by half the x-height of the span before it, or of the text's
    /// first span when none is before it, or of the text's own style when it has no spans.
    /// </summary>
    Middle = 1,

    /// <summary>The element's top is at the line's top.</summary>
    Top = 2,
}
