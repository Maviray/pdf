namespace Maviray.Pdf.Benchmarks;

using PdfSharp.Fonts;

/// <summary>
/// PDFsharp's fonts for the MigraDoc scenarios (P3.1 plan, ruling 6): Noto Sans's four faces, by bold and italic, for any
/// family, read from the build output, where the project copies them.
/// </summary>
internal sealed class NotoFontResolver : IFontResolver
{
    /// <inheritdoc/>
    public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic) =>
        new((bold, italic) switch
        {
            (true, true) => "NotoSans-BoldItalic",
            (true, false) => "NotoSans-Bold",
            (false, true) => "NotoSans-Italic",
            _ => "NotoSans-Regular",
        });

    /// <inheritdoc/>
    public byte[]? GetFont(string faceName) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fonts", faceName + ".ttf"));
}
