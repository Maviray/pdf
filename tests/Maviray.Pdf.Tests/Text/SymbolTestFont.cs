using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts;

namespace Maviray.Pdf.Tests.Text;

/// <summary>
/// A fallback font for the fallback tests (P2.20 plan, Task 1): at 1000 units per em and size 10, U+2713 is
/// 7 pt wide (or as asked), <c>a</c> 6 pt, which a primary that has <c>a</c> must win over, and U+0301 0 pt. Its lines would be
/// twice as tall as the layout test font's, which no line may take.
/// </summary>
internal static class SymbolTestFont
{
    public const ushort Check = 1;
    public const ushort Letter = 2;
    public const ushort CombiningAcute = 3;

    private static readonly Lazy<TrueTypeFont> Default = new(() => Create());

    /// <summary>The font with a 700-unit check mark, built once and shared.</summary>
    public static TrueTypeFont Font => Default.Value;

    /// <summary>A new font whose check mark is <paramref name="checkAdvance"/> units wide.</summary>
    public static TrueTypeFont Create(ushort checkAdvance = 700) =>
        TrueTypeFont.Load(new TestFontBuilder()
            .ClearGlyphs()
            .SimpleGlyph(500, 50, 0, 450, 700) // 0 .notdef
            .SimpleGlyph(checkAdvance, 0, 0, 600, 700) // 1 check mark
            .SimpleGlyph(600, 0, 0, 600, 700) // 2 a
            .SimpleGlyph(0, -300, 700, -100, 800) // 3 combining acute
            .Map(0x2713, Check)
            .Map('a', Letter)
            .Map(0x0301, CombiningAcute)
            .LineMetrics(1500, -500, 0)
            .Names("SymbolTest", "Symbol Test", "Regular")
            .Build());
}
