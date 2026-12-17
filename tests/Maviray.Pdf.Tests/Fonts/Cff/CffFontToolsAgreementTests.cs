using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// Our glyph programs against fontTools, which we didn't write (spec F-13; P3.24 plan, ruling 18): for every glyph of
// each CFF test font, the same tokens as the source with its subroutines written in, the same outline, and the hmtx
// advance as the width.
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
}
