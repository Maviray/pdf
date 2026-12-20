using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fuzz;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// Loading OpenType fonts with CFF outlines (spec CF-01; P3.24 plan, ruling 9).
public sealed class CffFontTests
{
    private const string Prefix = "Cff-Test: ";

    [Fact]
    public void LoadsANameKeyedCffFont()
    {
        var font = TrueTypeFont.Load(CffFont().Build());

        Assert.Equal(FontOutlines.Cff, font.Outlines);
        Assert.NotNull(font.Cff);
        Assert.False(font.Cff.IsCidKeyed);
        Assert.Equal(4, font.GlyphCount);
        Assert.Equal([500, 250, 600, 650], Enumerable.Range(0, 4).Select(g => font.GetAdvanceWidth((ushort)g)));
        Assert.Equal(2, font.GetGlyphId('A'));
    }

    [Fact]
    public void LoadsACidKeyedCffFont()
    {
        var font = TrueTypeFont.Load(CffFont(new TestCffBuilder().CidKeyed(2)).Build());

        Assert.True(font.Cff!.IsCidKeyed);
    }

    [Fact]
    public void LoadsWithMaxpHalfAndNoOs2()
    {
        var font = TrueTypeFont.Load(CffFont().Table("maxp", [0x00, 0x00, 0x50, 0x00, 0x00, 0x04]).Without("OS/2").Build());

        Assert.Equal(4, font.GlyphCount);
        Assert.Equal(400, font.WeightClass);
        Assert.Equal(FontEmbedding.Subset, font.Embedding);
    }

    [Theory]
    [InlineData("Regular", "NotoSerif-Regular", 400)]
    [InlineData("Bold", "NotoSerif-Bold", 700)]
    public void NotoSerifLoads(string style, string postScriptName, int weight)
    {
        var font = TestFonts.NotoSerif(style);

        Assert.Equal(FontOutlines.Cff, font.Outlines);
        Assert.False(font.Cff!.IsCidKeyed);
        Assert.Equal(3830, font.GlyphCount);
        Assert.Equal(postScriptName, font.PostScriptName);
        Assert.Equal("Noto Serif", font.FamilyName);
        Assert.Equal(weight, font.WeightClass);
        Assert.Equal(FontEmbedding.Subset, font.Embedding);
    }

    [Fact]
    public void TheCutCjkFontLoads()
    {
        var font = TestFonts.NotoSansCjkCut();

        Assert.Equal(FontOutlines.Cff, font.Outlines);
        Assert.True(font.Cff!.IsCidKeyed);
        Assert.Equal(708, font.GlyphCount);
        Assert.Equal(8, font.Cff.FontDicts.Count);
        Assert.Equal("NotoSansCJKsc-Regular", font.PostScriptName);
        Assert.Equal("Noto Sans CJK SC", font.FamilyName);
        Assert.Equal(400, font.WeightClass);
    }

    [Fact]
    public void ACffFontLaysOutAsATrueTypeFontDoes()
    {
        var font = TestFonts.NotoSerif("Regular");

        var layout = FuzzTargets.ExerciseLayout(font);

        Assert.Empty(font.Layout.IgnoredTables);
        Assert.True(layout.Ligatures > 0, "No ligature was formed.");
        Assert.True(layout.KernedPairs > 0, "No pair was kerned.");
    }

    [Fact]
    public void AGlyfMemberThrowsOnACffFont()
    {
        var font = TrueTypeFont.Load(CffFont().Build());

        var data = Assert.Throws<InvalidOperationException>(() => font.GetGlyphData(1).Length);
        var header = Assert.Throws<InvalidOperationException>(() => font.GetGlyphHeader(1));

        Assert.Equal("The font has CFF outlines, so it has no 'glyf' table.", data.Message);
        Assert.Equal("The font has CFF outlines, so it has no 'glyf' table.", header.Message);
    }

    [Fact]
    public void TheEmbeddingRulesHoldForCffFonts()
    {
        var bitmapOnly = Assert.Throws<NotSupportedException>(() => TrueTypeFont.Load(CffFont().FsType(0x0200).Build()));
        var noSubsetting = TrueTypeFont.Load(CffFont().FsType(0x0100).Build());

        Assert.Equal(
            Prefix + "The font's embedding permissions (OS/2 fsType 0x0200) allow Bitmap embedding only, and the library embeds outlines.",
            bitmapOnly.Message);
        Assert.Equal(FontEmbedding.Whole, noSubsetting.Embedding);
    }

    [Theory]
    [InlineData("CFF2", typeof(NotSupportedException),
        "The font has CFF2 outlines, which aren't supported. Use a version of the font with CFF or TrueType outlines.")]
    [InlineData("no CFF", typeof(InvalidDataException), "The font has no 'CFF ' table, which every CFF font needs.")]
    [InlineData("no hmtx", typeof(InvalidDataException), "The font has no 'hmtx' table, which every CFF font needs.")]
    [InlineData("no head", typeof(InvalidDataException), "The font has no 'head' table, which every CFF font needs.")]
    [InlineData("no hhea", typeof(InvalidDataException), "The font has no 'hhea' table, which every CFF font needs.")]
    [InlineData("no maxp", typeof(InvalidDataException), "The font has no 'maxp' table, which every CFF font needs.")]
    [InlineData("no cmap", typeof(InvalidDataException), "The font has no 'cmap' table, which every CFF font needs.")]
    [InlineData("fvar", typeof(NotSupportedException), "The font is a variable font, which isn't supported. Use a static instance of it.")]
    [InlineData("COLR", typeof(NotSupportedException), "The font is a colour font (it has a 'COLR' table), which isn't supported.")]
    [InlineData("no Unicode cmap", typeof(NotSupportedException),
        "The font has no Unicode 'cmap' subtable in format 4 or 12, so its characters can't be mapped to glyphs.")]
    [InlineData("CharstringType 1", typeof(NotSupportedException), "The 'CFF ' table has CharstringType 1; only Type 2 programs are supported.")]
    [InlineData("SyntheticBase", typeof(NotSupportedException), "The 'CFF ' table has a SyntheticBase, which isn't supported.")]
    [InlineData("major version 2", typeof(InvalidDataException), "The 'CFF ' table has major version 2, not 1.")]
    public void EachRefusalNamesTheFont(string refusal, Type exception, string message)
    {
        var error = Assert.Throws(exception, () => TrueTypeFont.Load(Refused(refusal)));

        Assert.Equal(Prefix + message, error.Message);
    }

    [Fact]
    public void ATrueTypeFontWithACffTableReadsItsGlyf()
    {
        var font = TrueTypeFont.Load(new TestFontBuilder().Table("CFF ", new TestCffBuilder().Build().Data).Build());

        Assert.Equal(FontOutlines.TrueType, font.Outlines);
        Assert.Null(font.Cff);
        Assert.NotNull(font.GetGlyphHeader(2));
    }

    private static TestFontBuilder CffFont(TestCffBuilder? cff = null) =>
        new TestFontBuilder().Names("Cff-Test", "Cff Test", "Regular").CffOutlines((cff ?? new TestCffBuilder()).Build().Data);

    private static byte[] Refused(string refusal) => refusal switch
    {
        "CFF2" => CffFont().Without("CFF ").Table("CFF2", new byte[16]).Build(),
        "no CFF" => CffFont().Without("CFF ").Build(),
        "no hmtx" => CffFont().Without("hmtx").Build(),
        "no head" or "no hhea" or "no maxp" or "no cmap" => CffFont().Without(refusal[3..]).Build(),
        "fvar" => CffFont().Table("fvar", new byte[16]).Build(),
        "COLR" => CffFont().Table("COLR", new byte[16]).Build(),
        "no Unicode cmap" => CffFont().Cmap(TestCmap.Table((1, 0, TestCmap.Format(6)))).Build(),
        "CharstringType 1" => CffFont(new TestCffBuilder().TopDict(0x0C06, TestCffBuilder.Operands(1))).Build(),
        "SyntheticBase" => CffFont(new TestCffBuilder().TopDict(0x0C14, TestCffBuilder.Operands(0))).Build(),
        "major version 2" => CffFont(new TestCffBuilder().Header(2, 4)).Build(),
        _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "No such refusal."),
    };
}
