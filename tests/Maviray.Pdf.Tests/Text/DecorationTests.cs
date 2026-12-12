using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// Underline and strikethrough (spec T-11), at size 10 on the layout test font: a letter is 5 pt, a space 2.5 pt, and
// the baseline is 8 pt below the line's top. Its underline is -100 and 50, its strikeout 50 at 300.
public sealed class DecorationTests
{
    [Fact]
    public void AnUnderlineSpansTheRunWithoutHangingSpaces()
    {
        var line = Fill(("ab cd ", LayoutTestFont.Style(underline: true)));

        Assert.Equal([new TextDecoration(DecorationKind.Underline, 0, 0, 22.5, 9, 0.5)], line.Decorations);
    }

    [Fact]
    public void LetterSpacingBetweenTheRunsClustersCounts()
    {
        var line = Fill(("ab cd ", LayoutTestFont.Style(letterSpacing: 1, underline: true)));

        Assert.Equal(26.5, Assert.Single(line.Decorations).Width, 9);
    }

    [Fact]
    public void AStrikethroughUsesTheFontsStrikeout()
    {
        var line = Fill(("ab", LayoutTestFont.Style(strikethrough: true)));

        Assert.Equal([new TextDecoration(DecorationKind.Strikethrough, 0, 0, 10, 5, 0.5)], line.Decorations);
    }

    [Fact]
    public void WithoutAStrikeoutTheStrikethroughSitsAtThreeTenthsOfAnEm()
    {
        var font = LayoutTestFont.Create(b => b.Strikeout(0, 0).Underline(-100, 80));
        var line = Fill(("ab", LayoutTestFont.Style(strikethrough: true, font: font)));

        Assert.Equal([new TextDecoration(DecorationKind.Strikethrough, 0, 0, 10, 5, 0.8)], line.Decorations);
    }

    [Fact]
    public void WithoutAnUnderlineThicknessTheUnderlineFallsBack()
    {
        var font = LayoutTestFont.Create(b => b.Underline(-300, 0));
        var line = Fill(("ab", LayoutTestFont.Style(underline: true, font: font)));

        Assert.Equal([new TextDecoration(DecorationKind.Underline, 0, 0, 10, 9, 0.5)], line.Decorations);
    }

    [Fact]
    public void EachDecoratedSpanIsItsOwnRectangle()
    {
        var line = Fill(("ab", LayoutTestFont.Style(underline: true)), ("cd", LayoutTestFont.Style(underline: true)), ("ef", LayoutTestFont.Style()));

        Assert.Equal(
            [new TextDecoration(DecorationKind.Underline, 0, 0, 10, 9, 0.5), new TextDecoration(DecorationKind.Underline, 1, 10, 10, 9, 0.5)],
            line.Decorations);
    }

    // A cluster that crosses spans belongs to its first code point's span, so its decoration follows that span.
    [Fact]
    public void AClusterAcrossSpansIsDecoratedByItsFirstSpan()
    {
        var mark = char.ConvertFromUtf32(0x0301) + "x";

        var first = Fill(("e", LayoutTestFont.Style(letterSpacing: 1, underline: true)), (mark, LayoutTestFont.Style(letterSpacing: 3)));
        Assert.Equal([new TextDecoration(DecorationKind.Underline, 0, 0, 5, 9, 0.5)], first.Decorations);

        var second = Fill(("e", LayoutTestFont.Style(letterSpacing: 1)), (mark, LayoutTestFont.Style(letterSpacing: 3, underline: true)));
        Assert.Equal([new TextDecoration(DecorationKind.Underline, 1, 6, 5, 9, 0.5)], second.Decorations);
    }

    // The values the spec quotes (T-11): at 10 pt the underline spans 1 to 1.5 pt below the baseline, and the
    // strikethrough 3.22 to 2.72 pt above it. Noto Sans's baseline is 10.69 pt below the line's top.
    [Fact]
    public void NotoSansRegularMatchesTheSpec()
    {
        var style = new SpanStyle(TestFonts.NotoSans("Regular"), 10, underline: true, strikethrough: true);
        var line = Fill(("Ab", style));
        var underline = line.Decorations.Single(d => d.Kind == DecorationKind.Underline);
        var strikethrough = line.Decorations.Single(d => d.Kind == DecorationKind.Strikethrough);

        Assert.Equal(line.Baseline + 1, underline.Top, 9);
        Assert.Equal(line.Baseline + 1.5, underline.Top + underline.Thickness, 9);
        Assert.Equal(line.Baseline - 3.22, strikethrough.Top, 9);
        Assert.Equal(line.Baseline - 2.72, strikethrough.Top + strikethrough.Thickness, 9);
        Assert.Equal(10.69, line.Baseline, 9);
    }

    // P3.13 plan, rulings 5 and 6: a styled line has a solid one's rectangle, and its style.
    [Fact]
    public void ADecorationCarriesItsStyle()
    {
        var style = new SpanStyle(LayoutTestFont.Font, 10, underline: true, strikethrough: true, underlineStyle: TextLineStyle.Dashed, strikethroughStyle: TextLineStyle.Wavy);

        var line = Fill(("ab", style));

        Assert.Equal(
            [
                new TextDecoration(DecorationKind.Underline, 0, 0, 10, 9, 0.5, TextLineStyle.Dashed),
                new TextDecoration(DecorationKind.Strikethrough, 0, 0, 10, 5, 0.5, TextLineStyle.Wavy),
            ],
            line.Decorations);
    }

    // The second line is 2t below the first, so a double underline reaches 2.5 pt below the baseline (ruling 5).
    [Fact]
    public void ADoubleUnderlineMakesRoomBelow()
    {
        var line = Fill(("ab", new SpanStyle(LayoutTestFont.Font, 10, underline: true, underlineStyle: TextLineStyle.Double)));

        Assert.Equal((10.5, 8.0), (line.Height, line.Baseline));
    }

    // A strikeout 8 pt above the baseline: a double strikethrough's upper line reaches 8.5 pt, a solid one 8 pt.
    [Fact]
    public void ADoubleStrikethroughAboveTheAscentRaisesTheLine()
    {
        var font = LayoutTestFont.Create(b => b.Strikeout(50, 800));

        var doubled = Fill(("ab", new SpanStyle(font, 10, strikethrough: true, strikethroughStyle: TextLineStyle.Double)));
        var solid = Fill(("ab", new SpanStyle(font, 10, strikethrough: true)));

        Assert.Equal((10.5, 8.5), (doubled.Height, doubled.Baseline));
        Assert.Equal((10.0, 8.0), (solid.Height, solid.Baseline));
    }

    // At a line height of 0.8 the line is 8 pt high, with its baseline 7 pt below its top: a wave reaches 2 pt below
    // the baseline, and a double underline 2.5 pt.
    [Fact]
    public void AWaveMakesRoomWhereItReaches()
    {
        var wavy = Fill(("ab", new SpanStyle(LayoutTestFont.Font, 10, 0.8, underline: true, underlineStyle: TextLineStyle.Wavy)));
        var doubled = Fill(("ab", new SpanStyle(LayoutTestFont.Font, 10, 0.8, underline: true, underlineStyle: TextLineStyle.Double)));

        Assert.Equal((9.0, 7.0), (wavy.Height, wavy.Baseline));
        Assert.Equal((9.5, 7.0), (doubled.Height, doubled.Baseline));
    }

    // RG-01: these lines change no line, as a solid one doesn't today.
    [Theory]
    [InlineData(TextLineStyle.Solid)]
    [InlineData(TextLineStyle.Dotted)]
    [InlineData(TextLineStyle.Dashed)]
    public void ASolidDottedOrDashedLineLeavesTheLine(TextLineStyle style)
    {
        var line = Fill(("ab", new SpanStyle(LayoutTestFont.Font, 10, 0.8, underline: true, strikethrough: true, underlineStyle: style, strikethroughStyle: style)));

        Assert.Equal((8.0, 7.0), (line.Height, line.Baseline));
    }

    // A font whose underline is 1 pt thick, though its post table says -1 pt, from 1.5 pt below the baseline: its
    // rectangle is 1.5 to 0.5 pt below, so its wave reaches 2.5 pt below the baseline (the final review).
    [Fact]
    public void ALineOfANegativeThicknessMakesRoomByItsRectangle()
    {
        var font = LayoutTestFont.Create(b => b.Underline(-150, -100));

        var line = Fill(("ab", new SpanStyle(font, 10, underline: true, underlineStyle: TextLineStyle.Wavy)));

        Assert.Equal((10.5, 8.0), (line.Height, line.Baseline));
    }

    private static TextLine Fill(params (string Text, SpanStyle Style)[] spans) =>
        PreparedParagraph.Prepare(new Paragraph(spans.Select(s => new TextSpan(s.Text, s.Style)))).Fill(1000).Lines[0];
}
