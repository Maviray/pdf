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

    /// <summary>
    /// An image's colour profile that can't be used: its pieces are incomplete, it is damaged or larger than
    /// 16 MiB, or its version, class or colour space doesn't suit the image, or it lacks the tags that draw its colours.
    /// The image is drawn in its device colours, as if it had none. A PNG's second <c>iCCP</c> chunk is reported too, and
    /// its first one's profile used. Reported once for each image file, the first time it is drawn.
    /// </summary>
    ColorProfileIgnored,

    /// <summary>
    /// An image that <see cref="SettingsBuilder.DownsampleImages"/> should scale down, and that can't be: a JPEG's data
    /// can't be decoded, or the image would take more than 256 MiB to decode and scale. It is written as it is, with all
    /// its pixels, and drawn as without the setting. Reported once for each image file, after the last page, with the page
    /// and the place where it is first drawn.
    /// </summary>
    ImageNotDownsampled,

    /// <summary>
    /// A TIFF of several pages that <c>Image</c> drew: only its first page is drawn. <c>Tiff</c>, of the
    /// <c>Maviray.Pdf.Images</c> package, draws any page, and its <c>TiffFile.PageCount</c> says how many there are. Reported
    /// once for each image file, the first time it is drawn.
    /// </summary>
    ImagePagesLeftOut,
}
