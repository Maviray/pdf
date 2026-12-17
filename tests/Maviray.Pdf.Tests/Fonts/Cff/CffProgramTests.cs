using Maviray.Pdf.Fonts;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// A CFF font's glyph programs, built through the font (P3 CFF fonts spec, CF-02; P3.24 plan, ruling 10).
public sealed class CffProgramTests
{
    public static TheoryData<string> CffFonts => new() { "Noto Serif Regular", "Noto Serif Bold", "Noto Sans CJK cut" };

    [Fact]
    public void ProgramsAreBuiltForEachGlyphAsked()
    {
        var font = TrueTypeFont.Load(CffFont(new TestCffBuilder()));

        var programs = font.GetCffPrograms([2, 0, 2]);

        Assert.Equal(3, programs.Count);
        Assert.Equal(programs[0], programs[2]);
        Assert.NotSame(programs[0], programs[2]);
        Assert.Empty(font.GetCffPrograms([]));
    }

    [Fact]
    public void AGlyphPastTheFontThrows()
    {
        var font = TrueTypeFont.Load(CffFont(new TestCffBuilder()));

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => font.GetCffPrograms([4]));

        Assert.Equal("glyphs", error.ParamName);
    }

    [Fact]
    public void ATrueTypeFontHasNoCffPrograms()
    {
        var error = Assert.Throws<InvalidOperationException>(() => TestFonts.NotoSans("Regular").GetCffPrograms([0]));

        Assert.Equal("The font has TrueType outlines, so it has no CFF programs.", error.Message);
    }

    [Fact]
    public void AProgramsErrorNamesTheFontAndTheGlyph()
    {
        var font = TrueTypeFont.Load(CffFont(Glyphs(TestCharString.Of("10 20 rmoveto"))));

        var error = Assert.Throws<InvalidDataException>(() => font.GetCffPrograms([2]));

        Assert.Equal("Cff-Test: The 'CFF ' table has glyph 2, whose program ends without endchar.", error.Message);
    }

    [Fact]
    public void ACallsGlyphsShareABudget()
    {
        // Glyph 2 reads 4 + 100 * 2,003 = 200,304 bytes: under one glyph's limit, and twice over a two-glyph call's budget.
        var builder = Glyphs(TestCharString.Of($"0 0 rmoveto {string.Join(' ', Enumerable.Repeat("-107 callsubr", 100))} endchar"))
            .LocalSubrs(0, TestCharString.Of($"{string.Join(' ', Enumerable.Repeat("dotsection", 1000))} return"));
        var length = builder.Build().Data.Length;
        var font = TrueTypeFont.Load(CffFont(builder));

        Assert.Single(font.GetCffPrograms([2]));
        var error = Assert.Throws<InvalidDataException>(() => font.GetCffPrograms([2, 2]));

        // The glyph that runs it out is named, as every program's error names its glyph (CF-01).
        var allowance = (16L * length) + 2048 + 262144;
        Assert.Equal(
            FormattableString.Invariant(
                $"Cff-Test: The 'CFF ' table has glyph 2, whose program reads past its call's budget of {allowance:N0} bytes, which it shares with the call's other glyphs."),
            error.Message);
    }

    [Fact]
    public void ProgramsBuildOnManyThreadsAtOnce()
    {
        var font = TestFonts.NotoSerif("Regular");
        var glyphs = Enumerable.Range(0, font.GlyphCount).Select(g => (ushort)g).ToArray();
        var expected = font.GetCffPrograms(glyphs);
        var actual = new byte[glyphs.Length][];

        Parallel.For(0, glyphs.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, g => actual[g] = font.GetCffPrograms([glyphs[g]])[0]);

        for (var g = 0; g < glyphs.Length; g++)
        {
            Assert.True(expected[g].AsSpan().SequenceEqual(actual[g]), $"Glyph {g}'s program differs.");
        }
    }

    [Theory]
    [MemberData(nameof(CffFonts))]
    public void EveryTestFontsGlyphBuilds(string name)
    {
        var font = Font(name);

        var programs = font.GetCffPrograms([.. Enumerable.Range(0, font.GlyphCount).Select(g => (ushort)g)]);

        Assert.Equal(font.GlyphCount, programs.Count);
    }

    /// <summary>A CFF test font by name, as <see cref="CffFonts"/> lists them.</summary>
    internal static TrueTypeFont Font(string name) => name switch
    {
        "Noto Serif Regular" => TestFonts.NotoSerif("Regular"),
        "Noto Serif Bold" => TestFonts.NotoSerif("Bold"),
        _ => TestFonts.NotoSansCjkCut(),
    };

    /// <summary>The path of a CFF test font by name.</summary>
    internal static string FontPath(string name) => name switch
    {
        "Noto Serif Regular" => TestFonts.NotoSerifPath("Regular"),
        "Noto Serif Bold" => TestFonts.NotoSerifPath("Bold"),
        _ => TestFonts.NotoSansCjkCutPath(),
    };

    // The default four glyphs, with glyph 2 replaced.
    private static TestCffBuilder Glyphs(byte[] glyph2) => new TestCffBuilder().ClearGlyphs()
        .Glyph(TestCharString.Of("endchar"), 0)
        .Glyph(TestCharString.Of("endchar"), 1)
        .Glyph(glyph2, 34)
        .Glyph(TestCharString.Of("endchar"), 35);

    private static byte[] CffFont(TestCffBuilder cff) =>
        new TestFontBuilder().Names("Cff-Test", "Cff Test", "Regular").CffOutlines(cff.Build().Data).Build();
}
