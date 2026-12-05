using System.Text;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Elements;

// Widow and orphan control (spec TX-03; P2.19 plan, rulings 5 and 6). Each line is 12 pt (10 pt at a line height of
// 1.2), and a page's content holds four lines unless a test says otherwise. Paragraphs are built from required breaks,
// so each has exactly the lines it is given.
public sealed class WidowsAndOrphansTests
{
    private const double FourLines = 48;

    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")));

    private static readonly TextStyle Base = new TextStyle().FontSize(10).LineHeight(1.2);

    [Fact]
    public void TheDefaultsCarryTwoLinesToTheNextPage() => Assert.Equal([3, 2], Counts(Paragraph("A", 5), FourLines));

    [Fact]
    public void TheDefaultsMoveALoneFirstLineOn() =>
        Assert.Equal(
            [["A1", "A2", "A3"], ["B1", "B2", "B3"], ["B4", "B5"]],
            Pages(new Column([Paragraph("A", 3), Paragraph("B", 5)], 0), FourLines));

    [Fact]
    public void AThreeLineParagraphMovesWhole() =>
        Assert.Equal(
            [["A1", "A2"], ["B1", "B2", "B3"]],
            Pages(new Column([Paragraph("A", 2), Paragraph("B", 3)], 0), FourLines));

    [Fact]
    public void OneAndOneSplitAsBefore()
    {
        Assert.Equal([4, 1], Counts(Paragraph("A", 5, orphans: 1, widows: 1), FourLines));
        Assert.False(Paragraph("A", 5, orphans: 1, widows: 1).KeepsTogether);
        Assert.True(Paragraph("A", 5).KeepsTogether);
    }

    [Fact]
    public void ThreeOrphansMoveTheParagraph() =>
        Assert.Equal(
            [["A1", "A2"], ["B1", "B2", "B3"], ["B4", "B5"]],
            Pages(new Column([Paragraph("A", 2), Paragraph("B", 5, orphans: 3)], 0), FourLines));

    [Fact]
    public void ThreeWidowsCarryThreeLines() => Assert.Equal([2, 3], Counts(Paragraph("A", 5, widows: 3), FourLines));

    [Fact]
    public void TheRuleHoldsAtEveryBreak()
    {
        Assert.Equal([4, 4, 2], Counts(Paragraph("A", 10), FourLines));
        Assert.Equal([4, 3, 2], Counts(Paragraph("A", 9), FourLines));
    }

    [Fact]
    public void APageThatCanPlaceNothingRelaxesIt()
    {
        var diagnostics = new List<Diagnostic>();

        Assert.Equal([1, 1, 1], Counts(Paragraph("A", 3), 12, diagnostics));
        Assert.Empty(diagnostics);
    }

    [Fact]
    public void ARowWithATextCellUnderTheRuleMovesWhole()
    {
        var row = new Row([new RowItem(RowItemKind.Flex, 1, Paragraph("B", 3)), new RowItem(RowItemKind.Flex, 1, Paragraph("C", 1))], 0);

        Assert.Equal(
            [["A1", "A2"], ["B1", "B2", "B3", "C1"]],
            Pages(new Column([Paragraph("A", 2), row], 0), FourLines));
    }

    [Fact]
    public void AnAlignedTextKeepsTheRule() =>
        Assert.Equal([3, 2], Counts(new Align(HorizontalAlignment.Center, null, Paragraph("A", 5)), FourLines));

    [Fact]
    public void ItSatisfiesTheElementContract() =>
        ElementContract.Check(() => Paragraph("A", 5), new Size(495, 48), new Size(495, 36), new Size(495, 24), new Size(495, 12));

    [Fact]
    public void ItRefusesCountsBelowOne()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Paragraph("A", 2, orphans: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Paragraph("A", 2, widows: 0));
    }

    private static TextElement Paragraph(string name, int lines, int orphans = 2, int widows = 2) =>
        new(
            [new TextRun(TextRunKind.Text, string.Join("\n", Enumerable.Range(1, lines).Select(i => name + i)), new TextStyle())],
            Base,
            new TextStyle(),
            TextAlignment.Left,
            Fonts,
            orphans,
            widows);

    private static List<int> Counts(Element content, double contentHeight, List<Diagnostic>? diagnostics = null) =>
        [.. Pages(content, contentHeight, diagnostics).Select(page => page.Count)];

    /// <summary>The text lines drawn on each page, with each page's content <paramref name="contentHeight"/> high.</summary>
    private static List<List<string>> Pages(Element content, double contentHeight, List<Diagnostic>? diagnostics = null)
    {
        var canvas = new RecordingCanvas();
        var sink = new DiagnosticSink(diagnostic => diagnostics?.Add(diagnostic));
        LayoutEngine.Generate([new PageSet(595, contentHeight + 100, new Margins(50, 50, 50, 50), null, null, content, null)], canvas, sink);
        return [.. canvas.Pages.Select(page => page.Calls.Where(call => call.Kind == "TextLine").Select(LineText).ToList())];
    }

    private static string LineText(CanvasCall call)
    {
        var text = new StringBuilder();
        foreach (var run in call.Layout!.Lines[call.LineIndex].Runs)
        {
            foreach (var glyph in run.Glyphs)
            {
                text.Append(char.ConvertFromUtf32(glyph.CodePoint));
            }
        }

        return text.ToString();
    }
}
