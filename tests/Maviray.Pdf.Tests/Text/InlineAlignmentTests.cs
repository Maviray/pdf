using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// Where a box stands in its line, and how it counts toward the line's height (spec IE-01; P3.15 plan, ruling 4), at size
// 10 on the layout test font, whose line is 8 above its baseline and 2 below, and whose x-height is 5. Each text is "ab",
// a box 10 wide, and "cd", unless said. A box's top is measured from its line's top.
public sealed class InlineAlignmentTests
{
    [Theory]
    [InlineData(20, 22, 20, 0)]
    [InlineData(4, 10, 8, 4)]
    public void ABaselineBoxStandsOnTheBaseline(double height, double lineHeight, double baseline, double top)
    {
        var (line, box) = Line(InlineAlignment.Baseline, height);

        Assert.Equal((lineHeight, baseline, top), (line.Height, line.Baseline, box.TopIn(line)));
    }

    // A box 20 high reaches 12.5 above the baseline and 7.5 below it; one 4 high, 4.5 above and -0.5 below.
    [Theory]
    [InlineData(20, 20, 12.5, 0)]
    [InlineData(4, 10, 8, 3.5)]
    public void AMiddleBoxIsCentredHalfTheXHeightAboveTheBaseline(double height, double lineHeight, double baseline, double top)
    {
        var (line, box) = Line(InlineAlignment.Middle, height);

        Assert.Equal((lineHeight, baseline, top), (line.Height, line.Baseline, box.TopIn(line)));
    }

    // At size 20 the x-height is 10, so the box's middle is 5 above the baseline: its top is 8 - 5 - 2 = 1. A superscript's
    // smaller glyphs don't change it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheXHeightIsTheSpansAtItsSize(bool superscript)
    {
        var style = new SpanStyle(LayoutTestFont.Font, 20, script: superscript ? ScriptPosition.Superscript : ScriptPosition.None);
        var (line, box) = Line(InlineAlignment.Middle, 4, style);

        Assert.Equal(1, box.TopIn(line));
    }

    // An x-height of 300 units is 3 pt: the box's middle is 1.5 above the baseline, so its top is 8 - 1.5 - 2 = 4.5.
    [Fact]
    public void TheXHeightIsReadFromTheFont()
    {
        var font = LayoutTestFont.Create(builder => builder.XHeight(300));
        var (line, box) = Line(InlineAlignment.Middle, 4, LayoutTestFont.Style(font: font));

        Assert.Equal(4.5, box.TopIn(line));
    }

    // Half an em, 5 pt, as CSS's ex unit: an OS/2 table of version 1 has no x-height, and one of 0 isn't one.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutAnXHeightAFontTakesHalfAnEm(bool version1)
    {
        var font = LayoutTestFont.Create(builder =>
        {
            if (version1)
            {
                builder.XHeight(300).Os2(1, 400, 0x40);
            }
            else
            {
                builder.XHeight(0);
            }
        });
        var (line, box) = Line(InlineAlignment.Middle, 4, LayoutTestFont.Style(font: font));

        Assert.Equal(3.5, box.TopIn(line));
    }

    // A box 20 high reaches 12 below the baseline, under the line's 8 above it; one 6 high stays inside the line.
    [Theory]
    [InlineData(20, 20)]
    [InlineData(6, 10)]
    public void ATopBoxHangsFromTheLinesTop(double height, double lineHeight)
    {
        var (line, box) = Line(InlineAlignment.Top, height);

        Assert.Equal((lineHeight, 8.0, 0.0), (line.Height, line.Baseline, box.TopIn(line)));
    }

    // With nothing else on the line, nothing is above its baseline, so the box hangs from it.
    [Fact]
    public void ATopBoxAloneIsItsLine()
    {
        var box = Box(InlineAlignment.Top, 20);
        var line = Assert.Single(Prepare(box).Fill(100).Lines);

        Assert.Equal((20.0, 0.0, 0.0), (line.Height, line.Baseline, box.TopIn(line)));
    }

    // The box on the baseline makes the line 20 above it; the one at the top, 30 high, reaches 10 below; the one in the
    // middle, 4 high, is from 4.5 to 0.5 above the baseline.
    [Fact]
    public void BoxesOfEachAlignmentShareALine()
    {
        var onBaseline = Box(InlineAlignment.Baseline, 20);
        var atTop = Box(InlineAlignment.Top, 30);
        var inMiddle = Box(InlineAlignment.Middle, 4);
        var line = Assert.Single(Prepare(Text("ab"), onBaseline, atTop, inMiddle).Fill(100).Lines);

        Assert.Equal((30.0, 20.0), (line.Height, line.Baseline));
        Assert.Equal(new[] { 0.0, 0, 15.5 }, new[] { onBaseline.TopIn(line), atTop.TopIn(line), inMiddle.TopIn(line) });
    }

    private static TextSpan Text(string text) => new(text, LayoutTestFont.Style());

    private static InlineSpan Box(InlineAlignment alignment, double height, SpanStyle? style = null) =>
        new(style ?? LayoutTestFont.Style(), 0, alignment, 10, height);

    private static PreparedParagraph Prepare(params TextSpan[] spans) => PreparedParagraph.Prepare(new Paragraph(spans));

    private static (TextLine Line, InlineSpan Box) Line(InlineAlignment alignment, double height, SpanStyle? style = null)
    {
        var box = Box(alignment, height, style);
        return (Assert.Single(Prepare(Text("ab"), box, Text("cd")).Fill(100).Lines), box);
    }
}
