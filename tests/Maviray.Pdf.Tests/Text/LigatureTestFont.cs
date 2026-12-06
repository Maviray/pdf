using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Fonts.Layout;

namespace Maviray.Pdf.Tests.Text;

/// <summary>
/// The layout test font with its own f, i and l, and their standard ligatures (P3.4 plan, ruling 10). At size 10: f is
/// 4 pt, i and l 2 pt, ff 7.5 pt, fi and fl 5.5 pt, ffi and ffl 9 pt; a letter is still 5 pt and W 9 pt.
/// </summary>
internal static class LigatureTestFont
{
    public const ushort F = 7;
    public const ushort I = 8;
    public const ushort L = 9;
    public const ushort FF = 10;
    public const ushort FI = 11;
    public const ushort FL = 12;
    public const ushort FFI = 13;
    public const ushort FFL = 14;

    private static readonly Lazy<TrueTypeFont> Default = new(() => Create(StandardGsub));

    /// <summary>The font with <see cref="StandardGsub"/>, built once and shared.</summary>
    public static TrueTypeFont Font => Default.Value;

    /// <summary>One <c>liga</c> lookup: ffi, ffl, ff, fi and fl, in that order.</summary>
    public static byte[] StandardGsub => Gsub(TestLayoutBytes.Ligatures(
        ([F, F, I], FFI),
        ([F, F, L], FFL),
        ([F, F], FF),
        ([F, I], FI),
        ([F, L], FL)));

    /// <summary>A GSUB whose <c>liga</c> feature, for <c>latn</c>, names one type-4 lookup, flags 0, per subtable given, in order.</summary>
    public static byte[] Gsub(params byte[][] lookups)
    {
        var table = new TestLayoutTable();
        foreach (var lookup in lookups)
        {
            table.Lookup(4, 0, lookup);
        }

        return table.Feature("liga", [.. Enumerable.Range(0, lookups.Length).Select(i => (ushort)i)], "latn").Build();
    }

    /// <summary>
    /// A new font with <paramref name="gsub"/>, or no GSUB when it is null, after <paramref name="change"/> has adjusted
    /// the builder. Glyphs <paramref name="change"/> adds start at 15.
    /// </summary>
    public static TrueTypeFont Create(byte[]? gsub, Action<TestFontBuilder>? change = null, bool mapHyphen = true) =>
        LayoutTestFont.Create(
            b =>
            {
                b.SimpleGlyph(400, 0, 0, 400, 700) // 7 f
                    .SimpleGlyph(200, 0, 0, 200, 700) // 8 i
                    .SimpleGlyph(200, 0, 0, 200, 700) // 9 l
                    .SimpleGlyph(750, 0, 0, 750, 700) // 10 ff
                    .SimpleGlyph(550, 0, 0, 550, 700) // 11 fi
                    .SimpleGlyph(550, 0, 0, 550, 700) // 12 fl
                    .SimpleGlyph(900, 0, 0, 900, 700) // 13 ffi
                    .SimpleGlyph(900, 0, 0, 900, 700) // 14 ffl
                    .Map('f', F)
                    .Map('i', I)
                    .Map('l', L);
                if (gsub is not null)
                {
                    b.Table("GSUB", gsub);
                }

                change?.Invoke(b);
            },
            mapHyphen);
}
