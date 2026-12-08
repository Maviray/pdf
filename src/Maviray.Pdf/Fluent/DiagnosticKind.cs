namespace Maviray.Pdf;

/// <summary>What a <see cref="Diagnostic"/> reports.</summary>
public enum DiagnosticKind
{
    /// <summary>A character the font has no glyph for, which draws as the font's empty box (<c>.notdef</c>). In a document
    /// that conforms to PDF/A it is a <see cref="LayoutException"/> instead.</summary>
    MissingGlyph,

    /// <summary>A requested weight or style the font family doesn't have, so its nearest face is used instead.</summary>
    FontFaceSubstituted,

    /// <summary>
    /// Content in a <c>KeepTogether</c> that no page can hold, or a <c>RequireSpace</c> that asks for more than a page has,
    /// so the content splits where it is instead. Reported once for each, on the page where its content starts.
    /// </summary>
    KeepTogetherBroken,

    /// <summary>
    /// A font's OpenType layout table (GDEF, GSUB, GPOS or <c>kern</c>) that can't be read, so text that asks for kerning
    /// or ligatures is drawn without what the table gives: unkerned, without ligatures, or kerned without skipping marks.
    /// The font still draws, in PDF/A too. Reported once for each font and table, the first time text that uses the table
    /// draws in the font.
    /// </summary>
    FontFeaturesIgnored,
}
