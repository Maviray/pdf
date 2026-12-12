using Maviray.Pdf.Fonts;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// Superscript and subscript (spec SP-01; P3.13 plan, rulings 1 to 4), at size 10 on the layout test font: a letter is
// 5 pt wide, and a line is 10 pt high with its baseline 8 pt below its top. The scripts font sets both scripts at half
// the size, a subscript lowered 2 pt and a superscript raised 5 pt. Without values, a script is 0.65 em, raised 0.35 em
// or lowered 0.15 em.
public sealed class ScriptTests
{
    private static readonly string SoftHyphen = ((char)0x00AD).ToString();

    private static readonly TrueTypeFont ScriptsFont = LayoutTestFont.Create(b => b.Scripts(500, 200, 500, 500));

    [Fact]
    public void ASuperscriptIsSmallerAndRaised()
    {
        var superscript = Style(ScriptsFont, ScriptPosition.Superscript);
        var subscript = Style(ScriptsFont, ScriptPosition.Subscript);

        Assert.Equal((5.0, 5.0), (superscript.GlyphSize, superscript.Shift));
        Assert.Equal((5.0, -2.0), (subscript.GlyphSize, subscript.Shift));
    }

    // The layout test font's sizes are 0 (ruling 4).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutValuesTheFallbackApplies(bool os2)
    {
        var font = os2 ? LayoutTestFont.Font : LayoutTestFont.Create(b => b.Without("OS/2"));
        var superscript = Style(font, ScriptPosition.Superscript);
        var subscript = Style(font, ScriptPosition.Subscript);

        Assert.Equal(6.5, superscript.GlyphSize, 1e-9);
        Assert.Equal(3.5, superscript.Shift, 1e-9);
        Assert.Equal(6.5, subscript.GlyphSize, 1e-9);
        Assert.Equal(-1.5, subscript.Shift, 1e-9);
    }

    [Fact]
    public void ANegativeOffsetCountsByItsSize()
    {
        var font = LayoutTestFont.Create(b => b.Scripts(500, -200, 500, -500));

        Assert.Equal(5, Style(font, ScriptPosition.Superscript).Shift);
        Assert.Equal(-2, Style(font, ScriptPosition.Subscript).Shift);
    }

    [Fact]
    public void NeitherIsTheSpanAsBefore()
    {
        var style = Style(ScriptsFont, ScriptPosition.None);
        var line = Line(("ab", style));

        Assert.Equal(style.Size, style.GlyphSize);
        Assert.Equal(0, style.Shift);
        Assert.Equal((10.0, 8.0), (line.Height, line.Baseline));
    }

    [Fact]
    public void ARaisedSpansGlyphsAreItsSize()
    {
        var line = Line(("x", Style(ScriptsFont, ScriptPosition.None)), ("ab", Style(ScriptsFont, ScriptPosition.Superscript)));

        Assert.Equal(5, line.Runs[1].X);
        Assert.Equal(10, line.Width);
    }

    // The scripts font's superscript reaches 9 pt above the baseline, and its subscript 3 pt below; the fallback's reach
    // 8.7 pt above and 2.8 pt below.
    [Fact]
    public void TheLineMakesRoomAboveAndBelow()
    {
        var plain = Style(ScriptsFont, ScriptPosition.None);
        var raised = Line(("x", plain), ("2", Style(ScriptsFont, ScriptPosition.Superscript)));
        var lowered = Line(("x", plain), ("2", Style(ScriptsFont, ScriptPosition.Subscript)));
        var fallbackRaised = Line(("x", LayoutTestFont.Style()), ("2", Style(LayoutTestFont.Font, ScriptPosition.Superscript)));
        var fallbackLowered = Line(("x", LayoutTestFont.Style()), ("2", Style(LayoutTestFont.Font, ScriptPosition.Subscript)));

        Assert.Equal((11.0, 9.0), (raised.Height, raised.Baseline));
        Assert.Equal((11.0, 8.0), (lowered.Height, lowered.Baseline));
        Assert.Equal(8.7, fallbackRaised.Baseline, 9);
        Assert.Equal(10.7, fallbackRaised.Height, 9);
        Assert.Equal(8, fallbackLowered.Baseline, 9);
        Assert.Equal(10.8, fallbackLowered.Height, 9);
    }

    // A character no font of the span has is drawn as its first font's .notdef, of 500 units: at 5 pt, as the letter
    // before it (Review Focus 1).
    [Fact]
    public void AMissingCharacterOfARaisedSpanIsItsSize()
    {
        var fallback = LayoutTestFont.Create(b => b.Map(0x00E4, LayoutTestFont.Letter));
        var style = new SpanStyle(ScriptsFont, 10, fallbacks: [fallback], script: ScriptPosition.Superscript);

        var line = Line(("a" + (char)0x4E00, style));

        Assert.Equal(5, line.Width);
    }

    // Two letters of 2.5 pt and the hyphen's 320 units at 5 pt (Review Focus 5).
    [Fact]
    public void ARaisedSpansHyphenIsItsSize()
    {
        var paragraph = PreparedParagraph.Prepare(new Paragraph([new TextSpan("ab" + SoftHyphen + "cd", Style(ScriptsFont, ScriptPosition.Superscript))]));

        var layout = paragraph.Fill(8);

        Assert.Equal(2, layout.Lines.Count);
        Assert.Equal(6.6, layout.Lines[0].Width, 9);
    }

    // A raised span's underline is the one its size would have, on the line's baseline (ruling 3).
    [Fact]
    public void ADecorationOfARaisedSpanStaysAtItsSize()
    {
        var line = Line(("x", Style(ScriptsFont, ScriptPosition.None)), ("2", new SpanStyle(ScriptsFont, 10, underline: true, script: ScriptPosition.Superscript)));

        var underline = Assert.Single(line.Decorations);
        Assert.Equal((10.0, 0.5), (underline.Top, underline.Thickness));
    }

    [Fact]
    public void ARaisedSpanCanBeALink()
    {
        var line = Line(("x", Style(ScriptsFont, ScriptPosition.None)), ("2", new SpanStyle(ScriptsFont, 10, linked: true, script: ScriptPosition.Superscript)));

        Assert.Equal([new LinkArea(1, 5, 2.5)], line.LinkAreas);
    }

    // A line of nothing but a raised or lowered span holds its solid, dotted or dashed line, which stays at the span's
    // size on the baseline (rulings 3 and 5; the final review): a superscript's underline, 1 pt below the baseline, is
    // under its raised text, and a subscript's strikethrough, 3 pt above it, is over its lowered text.
    [Theory]
    [InlineData(true, false, TextLineStyle.Solid)]
    [InlineData(true, false, TextLineStyle.Dotted)]
    [InlineData(true, false, TextLineStyle.Dashed)]
    [InlineData(false, true, TextLineStyle.Solid)]
    public void ALoneMovedSpansLineStaysInItsLine(bool raised, bool strikethrough, TextLineStyle style)
    {
        var script = raised ? ScriptPosition.Superscript : ScriptPosition.Subscript;
        var lined = strikethrough
            ? new SpanStyle(ScriptsFont, 10, strikethrough: true, strikethroughStyle: style, script: script)
            : new SpanStyle(ScriptsFont, 10, underline: true, underlineStyle: style, script: script);

        var line = Line(("2", lined));

        var decoration = Assert.Single(line.Decorations);
        Assert.InRange(decoration.Top, 0, line.Height - decoration.Thickness);
    }

    private static SpanStyle Style(TrueTypeFont font, ScriptPosition script) => new(font, 10, script: script);

    private static TextLine Line(params (string Text, SpanStyle Style)[] spans) =>
        Assert.Single(PreparedParagraph.Prepare(new Paragraph(spans.Select(span => new TextSpan(span.Text, span.Style)))).Fill(1000).Lines);
}
