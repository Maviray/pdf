using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// Our glyph programs against fontTools, which we didn't write (spec F-13; P3.24 plan, ruling 18): for every glyph of
// each CFF test font, the same tokens as the source with its subroutines written in, the same outline, and the hmtx
// advance as the width; the same outline for accented glyphs; and the same standard encoding. And the programs we
// embed (P3.25 plan, ruling 14), read by fontTools as a CID-keyed font of their own.
public sealed class CffFontToolsAgreementTests
{
    [Theory]
    [MemberData(nameof(CffProgramTests.CffFonts), MemberType = typeof(CffProgramTests))]
    public void ProgramsAgreeWithFontTools(string name)
    {
        var font = CffProgramTests.Font(name);
        var programs = font.GetCffPrograms([.. Enumerable.Range(0, font.GlyphCount).Select(g => (ushort)g)]);

        var (glyphs, seac) = FontTools.CheckPrograms(CffProgramTests.FontPath(name), programs);

        Assert.Equal((font.GlyphCount, 0), (glyphs, seac));
    }

    [Fact]
    public void TheStandardEncodingAgreesWithFontTools() =>
        Assert.Equal(FontTools.StandardEncodingSids(), Enumerable.Range(0, 256).Select(code => (int)StandardEncoding.Sid(code)));

    [Fact]
    public void AccentedGlyphsAgreeWithFontTools()
    {
        var bytes = AccentedFont();
        var font = TrueTypeFont.Load(bytes);
        var programs = font.GetCffPrograms([.. Enumerable.Range(0, 53).Select(g => (ushort)g)]);

        Assert.Equal((53, 25), WithFontFile(bytes, path => FontTools.CheckPrograms(path, programs)));
    }

    public static TheoryData<string, bool, int, int> EmbeddedFonts => new()
    {
        { "Noto Serif Regular", false, 3830, 1 },
        { "Noto Serif Regular", true, 3830, 1 },
        { "Noto Serif Bold", false, 3830, 1 },
        { "Noto Serif Bold", true, 3830, 1 },
        { "Noto Sans CJK cut", false, 708, 8 },
        { "Noto Sans CJK cut", true, 708, 8 },
    };

    // The embedded program against fontTools (P3.25 plan, ruling 14): every glyph of each CFF test font, in glyph order
    // and with .notdef then the others from the last to the first.
    [Theory]
    [MemberData(nameof(EmbeddedFonts))]
    public void EmbeddedProgramsAgreeWithFontTools(string name, bool reversed, int glyphCount, int fontDicts)
    {
        var font = CffProgramTests.Font(name);
        var others = Enumerable.Range(1, font.GlyphCount - 1).Select(g => (ushort)g);
        ushort[] glyphs = [0, .. reversed ? others.Reverse() : others];

        var program = CffFontProgram.Build(font, glyphs, "ABCDEF+Test");

        Assert.Equal((glyphCount, fontDicts), FontTools.CheckCidProgram(CffProgramTests.FontPath(name), program, glyphs));
    }

    [Fact]
    public void AnAccentedFontsProgramAgreesWithFontTools()
    {
        var bytes = AccentedFont();
        ushort[] glyphs = [.. Enumerable.Range(0, 53).Select(g => (ushort)g)];

        var program = CffFontProgram.Build(TrueTypeFont.Load(bytes), glyphs, "ABCDEF+Cff-Test");

        Assert.Equal((53, 1), WithFontFile(bytes, path => FontTools.CheckCidProgram(path, program, glyphs)));
    }

    // A name-keyed source with a matrix in its Top DICT, and a CID-keyed source with one in a Font DICT.
    [Fact]
    public void ProgramsWithMatricesOfTheirOwnAgreeWithFontTools()
    {
        var halfScale = TestCffBuilder.Operands(0.0005, 0, 0, 0.0005, 0, 0);
        var nameKeyed = new TestCffBuilder().TopDict(0x0C07, halfScale);
        var cidKeyed = new TestCffBuilder().CidKeyed(2).CidCharset().ClearGlyphs()
            .Glyph(TestCharString.Of("0 0 rmoveto 500 0 rlineto 0 700 rlineto -500 0 rlineto endchar"), 0, 0)
            .Glyph(TestCharString.Of("endchar"), 1, 0)
            .Glyph(TestCharString.Of("0 0 rmoveto 600 0 rlineto -300 700 rlineto endchar"), 2, 1)
            .Glyph(TestCharString.Of("0 0 rmoveto 650 0 rlineto -325 700 rlineto endchar"), 3, 1)
            .Widths(1, 600, 20)
            .FontDictEntry(1, 0x0C07, halfScale);
        ushort[] glyphs = [0, 1, 2, 3];

        foreach (var (cff, expected) in new[] { (nameKeyed, (4, 1)), (cidKeyed, (4, 2)) })
        {
            var bytes = new TestFontBuilder().Names("Cff-Test", "Cff Test", "Regular").CffOutlines(cff.Build().Data).Build();
            var program = CffFontProgram.Build(TrueTypeFont.Load(bytes), glyphs, "ABCDEF+Cff-Test");

            Assert.Equal(expected, WithFontFile(bytes, path => FontTools.CheckCidProgram(path, program, glyphs)));
        }
    }

    // Sources of another em, without a matrix: each program's scale is 1/unitsPerEm, as fontTools reads it.
    [Theory]
    [InlineData(2048, false)]
    [InlineData(1200, false)]
    [InlineData(2048, true)]
    public void ProgramsOfAnotherEmAgreeWithFontTools(ushort unitsPerEm, bool cidKeyed)
    {
        var cff = cidKeyed ? new TestCffBuilder().CidKeyed(1).CidCharset() : new TestCffBuilder();
        var bytes = new TestFontBuilder().Names("Cff-Test", "Cff Test", "Regular").UnitsPerEm(unitsPerEm)
            .CffOutlines(cff.Build().Data).Build();
        ushort[] glyphs = [0, 1, 2, 3];

        var program = CffFontProgram.Build(TrueTypeFont.Load(bytes), glyphs, "ABCDEF+Cff-Test");

        Assert.Equal((4, 1), WithFontFile(bytes, path => FontTools.CheckCidProgram(path, program, glyphs)));
    }

    // A name-keyed font of 53 glyphs: .notdef; 25 bases, codes 65 to 89, each a moveto and one path operator in one of
    // its forms, three with 16.16 operands; the acute and the grave; and 25 accented glyphs, each at its own place.
    private static byte[] AccentedFont()
    {
        string[] paths =
        [
            "100 0.5 0 100 rlineto", "100 50 -100 hlineto", "100 50 -100 -50 hlineto", "100 50 -100 vlineto",
            "100 50 -100 -50 vlineto", "10 20 30 40 50 60.25 rrcurveto", "10 20 30 40 hhcurveto", "5 10 20 30 40 hhcurveto",
            "10 20 30 40 vvcurveto", "5 10 20 30 40 vvcurveto", "10 20 30 40 hvcurveto", "10 20 30 40 50 hvcurveto",
            "10 20 30 40 50 60 70 80 hvcurveto", "10 20 30 40 50 60 70 80 90 hvcurveto", "10 20 30 40 vhcurveto",
            "10 20 30 40 50 vhcurveto", "10 20 30 40 50 60 70 80 vhcurveto", "10 20 30 40 50 60 70 80 90 vhcurveto",
            "10 20 30 40 50 60 70 80 rcurveline", "10 20 30 40 50 60 70 80 rlinecurve",
            "10 20 30 40 50 60 70 80 90 100 110 120 50 flex", "10 20 30 40 50 60 70 hflex",
            "10 20 30 40 50 60 70 80 90 hflex1", "100 10 100 10 100 10 100 10 100 10.75 50 flex1",
            "10 100 10 100 10 100 10 100 10 100 50 flex1",
        ];
        var cff = new TestCffBuilder().ClearGlyphs().Glyph(TestCharString.Of("endchar"), 0);
        for (var i = 0; i < paths.Length; i++)
        {
            cff.Glyph(TestCharString.Of($"10 20 rmoveto {paths[i]} endchar"), (ushort)(34 + i));
        }

        cff.Glyph(TestCharString.Of("50 200 rmoveto 20 30 rlineto -10 0 rlineto endchar"), 125)
            .Glyph(TestCharString.Of("40 hmoveto 0 30 rlineto endchar"), 124);
        for (var i = 0; i < paths.Length; i++)
        {
            var accent = i % 2 == 0 ? 194 : 193;
            cff.Glyph(TestCharString.Of($"{(10 * i) - 120} {(5 * i) + 10} {65 + i} {accent} endchar"), (ushort)(300 + i));
        }

        var builder = new TestFontBuilder().ClearGlyphs().Names("Cff-Test", "Cff Test", "Regular");
        for (var glyph = 0; glyph < 53; glyph++)
        {
            builder.EmptyGlyph(500);
        }

        for (var i = 0; i < paths.Length; i++)
        {
            builder.Map(65 + i, (ushort)(1 + i));
        }

        return builder.CffOutlines(cff.Build().Data).Build();
    }

    // Runs check on the font's bytes written to a file of their own.
    private static T WithFontFile<T>(byte[] bytes, Func<string, T> check)
    {
        var directory = Directory.CreateTempSubdirectory("maviray-seac-");
        try
        {
            var path = Path.Combine(directory.FullName, "Test.otf");
            File.WriteAllBytes(path, bytes);
            return check(path);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
