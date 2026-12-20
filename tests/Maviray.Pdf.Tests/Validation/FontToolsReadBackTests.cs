using Maviray.Pdf.Fonts;
using Maviray.Pdf.Tests.Fonts;
using Xunit.Sdk;

namespace Maviray.Pdf.Tests.Validation;

// fontTools' side of the read-back (P3.28 plan, ruling 3): a text's source glyph, by the cmap or a liga rule; a subset's
// components, from its composites; and a face of a collection, checked against its own outlines.
public sealed class FontToolsReadBackTests
{
    [Fact]
    public void SourceGlyphsAreTheCmapsAndTheLigatures()
    {
        ushort[] expected = [82, 2146, 36];

        Assert.Equal(expected, FontTools.SourceGlyphs(TestFonts.NotoSerifPath("Regular"), 0, ["o", "ffi", "A"]));
    }

    [Fact]
    public void ATextWithoutAGlyphFails()
    {
        FontTools.Python();

        Assert.Throws<FailException>(() => FontTools.SourceGlyphs(TestFonts.NotoSerifPath("Regular"), 0, ["xq"]));
    }

    [Fact]
    public void WithComponentsAddsWhatTheCompositesName()
    {
        FontTools.Python();
        var subset = FontSubsetter.Build(TestFonts.NotoSans("Regular"), [0, 166]);
        ushort[] expected = [0, 166, 68, 106];
        Assert.Equal(expected, subset.OriginalGlyphIds);
        var data = subset.Data.ToArray();

        var glyphs = FontTools.WithComponents(TestFonts.NotoSansPath("Regular"), 0, data, [0, 166]);

        Assert.Equal(expected, glyphs);
        var path = GeneratedFiles.SaveAs(data, ".ttf");
        Assert.Equal(4, FontTools.CheckSubset(TestFonts.NotoSansPath("Regular"), path, glyphs));
    }

    [Fact]
    public void AGlyphNoCompositeNamesFails()
    {
        FontTools.Python();
        var data = FontSubsetter.Build(TestFonts.NotoSans("Regular"), [0, 166]).Data.ToArray();

        Assert.Throws<FailException>(() => FontTools.WithComponents(TestFonts.NotoSansPath("Regular"), 0, data, [0]));
    }

    [Fact]
    public void AFaceIsCheckedAgainstItsOwnOutlines()
    {
        FontTools.Python();
        var font = TestFonts.DejaVuSans("Bold");
        var subset = FontSubsetter.Build(font, [0, font.GetGlyphId('A'), font.GetGlyphId('g')]);
        var path = GeneratedFiles.SaveAs(subset.Data.ToArray(), ".ttf");
        var collection = TestFonts.DejaVuSansCollectionPath();

        Assert.Equal(3, FontTools.CheckSubset(collection, path, subset.OriginalGlyphIds, 1));
        Assert.Throws<FailException>(() => FontTools.CheckSubset(collection, path, subset.OriginalGlyphIds, 0));
    }
}
