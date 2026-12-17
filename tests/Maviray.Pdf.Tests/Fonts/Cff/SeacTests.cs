using Maviray.Pdf.Fonts.Cff;

namespace Maviray.Pdf.Tests.Fonts.Cff;

// Accented glyphs, endchar with four operands (P3 CFF fonts spec, CF-02; P3.24 plan, ruling 15). The font is name-keyed,
// with five glyphs: .notdef, A (SID 34), acute (SID 125), Aacute (SID 300), accented at (20, 30), and B (SID 35). Its
// widths are 0 and 0, and the advances 0.
public sealed class SeacTests
{
    private const string A = "0 0 rmoveto 100 0 rlineto 0 100 rlineto endchar";
    private const string Acute = "50 200 rmoveto 10 0 rlineto endchar";
    private const string Aacute = "20 30 65 194 endchar";

    // The base at (0, 0), then the accent: its first point (70, 230) is (-30, 130) from the base's last, (100, 100).
    private const string BothOutlines = "0 0 rmoveto 100 0 rlineto 0 100 rlineto -30 130 rmoveto 10 0 rlineto endchar";

    // The glyph's own path, a line to (5, 0), then both outlines, the base's first move made from (5, 0).
    private const string OwnPathThenBoth =
        "0 0 rmoveto 5 0 rlineto -5 0 rmoveto 100 0 rlineto 0 100 rlineto -30 130 rmoveto 10 0 rlineto endchar";

    public static TheoryData<string> BrokenAccents => new()
    {
        "CID-keyed", "code 300", "code 0", "code 66 without B", "code 65.5", "A accented", "A draws first",
        "A's rlineto", "Expert charset", "its own rlineto", "A placed too far",
    };

    [Fact]
    public void AnAccentedGlyphHoldsBothOutlines() => AssertProgram(BothOutlines, Flatten(Font()));

    [Theory]
    [InlineData("200 hmoveto 10 0 rlineto endchar", "120 -70 rmoveto")]
    [InlineData("200 vmoveto 10 0 rlineto endchar", "-80 130 rmoveto")]
    public void TheAccentsFirstMoveBecomesAnRmoveto(string acute, string move) =>
        AssertProgram($"0 0 rmoveto 100 0 rlineto 0 100 rlineto {move} 10 0 rlineto endchar", Flatten(Font(acute: acute)));

    [Fact]
    public void TheComponentsHintsAndWidthsGo()
    {
        var font = Font(
            a: "40 0 10 hstem hintmask 0x80 0 0 rmoveto 100 0 rlineto 0 100 rlineto endchar",
            acute: "0 5 vstem 50 200 rmoveto 10 0 rlineto endchar");

        AssertProgram("700 " + BothOutlines, Flatten(font, advance: 700));
    }

    [Fact]
    public void AComponentsSubroutinesAreWrittenIn()
    {
        var font = Font(a: "0 0 rmoveto -107 callsubr endchar").LocalSubrs(0, TestCharString.Of("100 0 rlineto 0 100 rlineto return"));

        AssertProgram(BothOutlines, Flatten(font));
    }

    [Fact]
    public void TheSeacGlyphsOwnPathComesFirst() =>
        AssertProgram(OwnPathThenBoth, Flatten(Font(aacute: "0 0 rmoveto 5 0 rlineto 20 30 65 194 endchar")));

    // The accented glyph's own hints are written before it is known to be accented, then removed: each stem form, a mask
    // before its path, and a mask in the middle of it.
    [Theory]
    [InlineData("0 10 hstem 0 5 vstem 20 30 65 194 endchar", BothOutlines)]
    [InlineData("0 10 hstemhm 0 5 vstemhm hintmask 0xC0 20 30 65 194 endchar", BothOutlines)]
    [InlineData("0 10 hstemhm 0 5 cntrmask 0xC0 0 0 rmoveto 5 0 rlineto 20 30 65 194 endchar", OwnPathThenBoth)]
    [InlineData("0 10 hstemhm 0 5 hintmask 0xC0 0 0 rmoveto hintmask 0x40 5 0 rlineto 20 30 65 194 endchar", OwnPathThenBoth)]
    public void TheSeacGlyphsOwnHintsGo(string aacute, string expected) => AssertProgram(expected, Flatten(Font(aacute: aacute)));

    // A width before the four operands makes five; it goes, and the advance is written in its place.
    [Fact]
    public void TheSeacGlyphsOwnWidthGoes() => AssertProgram("700 " + BothOutlines, Flatten(Font(aacute: "300 20 30 65 194 endchar"), advance: 700));

    [Fact]
    public void FixedOperandsKeepTheirPlace()
    {
        var font = Font(a: "0 0 rmoveto 10.5 -3.25 rlineto endchar", acute: "0 0 rmoveto 1 1 rlineto endchar", aacute: "0 0 65 194 endchar");

        AssertProgram(
            "0 0 rmoveto 10.5 -3.25 rlineto 0xFF 0xFF 0xF5 0x80 0x00 0xFF 0x00 0x03 0x40 0x00 rmoveto 1 1 rlineto endchar",
            Flatten(font));
    }

    [Fact]
    public void AnIsoAdobeCharsetFindsTheComponents()
    {
        var builder = new TestCffBuilder().ClearGlyphs().PredefinedCharset(0);
        for (var glyph = 0; glyph < 229; glyph++)
        {
            builder.Glyph(TestCharString.Of(glyph switch { 34 => A, 125 => Acute, 200 => Aacute, _ => "endchar" }), (ushort)glyph);
        }

        AssertProgram(BothOutlines, Flatten(builder, glyphs: 229, glyph: 200));
    }

    [Theory]
    [MemberData(nameof(BrokenAccents))]
    public void EachBrokenAccentThrows(string broken)
    {
        var (font, glyphs, problem) = broken switch
        {
            "CID-keyed" => (Font(cid: true), 5, "builds an accented glyph, which a CID-keyed font can't have"),
            "code 300" => (Font(aacute: "20 30 65 300 endchar"), 5, "builds an accented glyph from code 300, which the standard encoding doesn't map"),
            "code 0" => (Font(aacute: "20 30 0 194 endchar"), 5, "builds an accented glyph from code 0, which the standard encoding doesn't map"),
            "code 66 without B" => (Font(aacute: "20 30 66 194 endchar", withB: false), 4, "builds an accented glyph from code 66, whose glyph isn't in the font"),
            "code 65.5" => (Font(aacute: "20 30 65.5 194 endchar"), 5, "builds an accented glyph from a code that isn't a whole number"),
            "A accented" => (Font(a: "0 0 65 194 endchar"), 5, "builds an accented glyph from glyph 1, which is accented itself"),
            "A draws first" => (Font(a: "10 10 rlineto endchar"), 5, "builds an accented glyph from glyph 1, which draws before its first moveto"),
            "A's rlineto" => (Font(a: "0 0 rmoveto 1 2 3 rlineto endchar"), 5, "builds an accented glyph from glyph 1, whose rlineto has 3 operands, which isn't its form"),
            "its own rlineto" => (Font(aacute: "0 0 rmoveto 1 2 3 rlineto 20 30 65 194 endchar"), 5, "builds an accented glyph, and its own rlineto has 3 operands, which isn't its form"),

            // The base's first point, (32000, 0), is 64,000 units from the glyph's own last point, more than a 16.16 operand holds.
            "A placed too far" => (
                Font(a: "32000 0 rmoveto 1 1 rlineto endchar", aacute: "-32000 0 rmoveto 20 30 65 194 endchar"), 5,
                "builds an accented glyph from glyph 1, whose first move is outside a Type 2 operand's range"),
            _ => (Font().PredefinedCharset(1), 5, "builds an accented glyph from code 65, whose glyph isn't in the font"),
        };

        var error = Assert.Throws<InvalidDataException>(() => Flatten(font, glyphs));

        Assert.Equal($"The 'CFF ' table has glyph 3, whose program {problem}.", error.Message);
    }

    private static TestCffBuilder Font(string a = A, string acute = Acute, string aacute = Aacute, bool withB = true, bool cid = false)
    {
        var builder = new TestCffBuilder();
        if (cid)
        {
            builder.CidKeyed(1);
        }

        builder.ClearGlyphs()
            .Glyph(TestCharString.Of("endchar"), 0)
            .Glyph(TestCharString.Of(a), 34)
            .Glyph(TestCharString.Of(acute), 125)
            .Glyph(TestCharString.Of(aacute), 300);
        return withB ? builder.Glyph(TestCharString.Of("0 0 rmoveto 50 0 rlineto endchar"), 35) : builder;
    }

    private static byte[] Flatten(TestCffBuilder builder, int glyphs = 5, ushort glyph = 3, int advance = 0)
    {
        var cff = CffTable.Read(builder.Build().Data, glyphs);
        return CharStringFlattener.Flatten(cff, glyph, advance, CharStringFlattener.BudgetFor(cff, 1));
    }

    private static void AssertProgram(string expected, byte[] actual) =>
        Assert.Equal(Convert.ToHexString(TestCharString.Of(expected)), Convert.ToHexString(actual));
}
