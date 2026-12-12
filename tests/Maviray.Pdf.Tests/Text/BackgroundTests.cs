using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// A span's background (spec SP-02; P3.13 plan, rulings 3 and 8), at size 10 on the layout test font: a letter is 5 pt
// wide and a space 2.5 pt, and a span's ascent is 8 pt and its descent 2 pt. A background covers each run of its span
// on a line, from the span's ascent above the line's baseline to its descent below it, inside the line.
public sealed class BackgroundTests
{
    [Fact]
    public void ABackgroundCoversItsRunFromAscentToDescent()
    {
        var line = Assert.Single(Fill(1000, ("ab cd", Shaded())).Lines);

        Assert.Equal([new TextBackground(0, 0, 22.5, 0, 10)], line.Backgrounds);
    }

    // Review Focus 2: the space the line breaks at is in neither line's background.
    [Fact]
    public void EachLineHasItsOwnWithoutTheBreakingSpace()
    {
        var layout = Fill(15, ("ab cd", Shaded()));

        Assert.Equal(2, layout.Lines.Count);
        Assert.All(layout.Lines, line => Assert.Equal([new TextBackground(0, 0, 10, 0, 10)], line.Backgrounds));
    }

    // Review Focus 3: the first line, "ab cd ef", is 35 pt in 40.
    [Fact]
    public void AJustifiedLinesBackgroundCoversItsStretch()
    {
        var layout = Fill(40, TextAlignment.Justify, ("ab cd ef gh", Shaded()));

        Assert.Equal(40, Assert.Single(layout.Lines[0].Backgrounds).Width, 9);
    }

    // AB at 20 pt makes the line 20 pt high, with its baseline 16 pt below its top.
    [Fact]
    public void ATallerSpanMovesTheBackgroundDown()
    {
        var line = Assert.Single(Fill(1000, ("AB", new SpanStyle(LayoutTestFont.Font, 20)), ("cd", Shaded())).Lines);

        Assert.Equal([new TextBackground(1, 20, 10, 8, 10)], line.Backgrounds);
    }

    // At a line height of 0.8 the line is 8 pt high, with its baseline 7 pt below its top.
    [Fact]
    public void ABackgroundStaysInsideItsLine()
    {
        var line = Assert.Single(Fill(1000, ("ab", Shaded(0.8))).Lines);

        Assert.Equal([new TextBackground(0, 0, 10, 0, 8)], line.Backgrounds);
    }

    // The scripts font's superscript makes the line 11 pt high, with its baseline 9 pt below its top; the superscript's
    // background is the one its size would have, on the line's baseline (ruling 3).
    [Fact]
    public void ARaisedSpansBackgroundIsAtItsSize()
    {
        var font = LayoutTestFont.Create(b => b.Scripts(500, 200, 500, 500));
        var raised = new SpanStyle(font, 10, background: true, script: ScriptPosition.Superscript);

        var line = Assert.Single(Fill(1000, ("x", new SpanStyle(font, 10)), ("2", raised)).Lines);

        Assert.Equal((11.0, 9.0), (line.Height, line.Baseline));
        Assert.Equal([new TextBackground(1, 5, 2.5, 1, 10)], line.Backgrounds);
    }

    // A superscript raised 20 pt, at a line height of 0.01, makes a line 0.05 pt high with its baseline 21.525 pt below
    // its top: its background, from 13.525 pt down, is cut to nothing, so it is left out.
    [Fact]
    public void ABackgroundCutToNothingIsLeftOut()
    {
        var font = LayoutTestFont.Create(b => b.Scripts(500, 200, 500, 2000));
        var raised = new SpanStyle(font, 10, 0.01, background: true, script: ScriptPosition.Superscript);

        var line = Assert.Single(Fill(1000, ("2", raised)).Lines);

        Assert.Equal(0.05, line.Height, 9);
        Assert.Empty(line.Backgrounds);
    }

    [Fact]
    public void ASpanWithoutABackgroundHasNone()
    {
        var layout = Fill(15, ("ab cd", LayoutTestFont.Style()));

        Assert.Empty(layout.Lines[0].Backgrounds);
        Assert.Same(layout.Lines[0].Backgrounds, layout.Lines[1].Backgrounds);
    }

    private static SpanStyle Shaded(double? lineHeight = null) => new(LayoutTestFont.Font, 10, lineHeight, background: true);

    private static TextLayout Fill(double width, params (string Text, SpanStyle Style)[] spans) => Fill(width, TextAlignment.Left, spans);

    private static TextLayout Fill(double width, TextAlignment alignment, params (string Text, SpanStyle Style)[] spans) =>
        PreparedParagraph.Prepare(new Paragraph(spans.Select(span => new TextSpan(span.Text, span.Style)), alignment)).Fill(width);
}
