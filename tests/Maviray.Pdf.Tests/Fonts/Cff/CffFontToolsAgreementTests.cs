using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// Our glyph programs against fontTools, which we didn't write (spec F-13; P3.24 plan, ruling 18): for every glyph of
// each CFF test font, the same tokens as the source with its subroutines written in, the same outline, and the hmtx
// advance as the width; the same outline for accented glyphs; and the same standard encoding.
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

    // A name-keyed font of 53 glyphs: .notdef; 25 bases, codes 65 to 89, each a moveto and one path operator in one of
    // its forms, three with 16.16 operands; the acute and the grave; and 25 accented glyphs, each at its own place.
    [Fact]
    public void AccentedGlyphsAgreeWithFontTools()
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

        var bytes = builder.CffOutlines(cff.Build().Data).Build();
        var font = TrueTypeFont.Load(bytes);
        var programs = font.GetCffPrograms([.. Enumerable.Range(0, 53).Select(g => (ushort)g)]);
        var directory = Directory.CreateTempSubdirectory("maviray-seac-");
        try
        {
            var path = Path.Combine(directory.FullName, "Seac.otf");
            File.WriteAllBytes(path, bytes);

            Assert.Equal((53, 25), FontTools.CheckPrograms(path, programs));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
