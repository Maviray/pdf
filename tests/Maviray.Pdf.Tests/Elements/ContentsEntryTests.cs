using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;

namespace Maviray.Pdf.Tests.Elements;

// An entry's geometry (spec TC-01; P3.8 plan, ruling 7): a contents element drawn at the origin, 495 × 742, from places
// given to it directly. The text is the built-in 12 pt Noto Sans, so the pitch is 6 pt, and a full stop is 0.268 em.
public sealed class ContentsEntryTests
{
    private const double Width = 495;

    private const double Pitch = 6;

    private const double Stop = 0.268 * 12;

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void DotsSitOnAPitchFromTheRightEdge()
    {
        var calls = Draw(Contents(), Known(new PlacedHeading("A", 1, null, 1, 700), new PlacedHeading("Bb", 1, null, 12, 600)));

        var titles = Lines(calls, text => text is "A" or "Bb");
        var numbers = Lines(calls, text => text.All(char.IsAsciiDigit));
        var leaders = Lines(calls, IsLeader);
        Assert.Equal(2, leaders.Count);
        var ks = new List<int[]>();
        for (var e = 0; e < 2; e++)
        {
            var dots = Glyphs(leaders[e]).ToList();
            var titleLine = Line(titles[e]);
            var titleEnd = titles[e].X + titleLine.Offset + titleLine.Width;
            var numberStart = Glyphs(numbers[e]).First();
            Assert.All(dots, x => Assert.Equal(Width - (Math.Round((Width - x) / Pitch) * Pitch), x, 0.001));
            Assert.True(dots[0] >= titleEnd + Pitch - 0.001, $"The first dot is at {dots[0]}, and the title ends at {titleEnd}.");
            Assert.True(dots[^1] + Stop <= numberStart - Pitch + 0.001, $"The last dot ends at {dots[^1] + Stop}, and the number starts at {numberStart}.");
            ks.Add([.. dots.Select(x => (int)Math.Round((Width - x) / Pitch))]);
        }

        var shared = ks[0].Intersect(ks[1]).ToList();
        Assert.NotEmpty(shared);
        Assert.All(Enumerable.Range(Math.Max(ks[0].Min(), ks[1].Min()), shared.Count), k => Assert.Contains(k, shared));
    }

    // The wrapped title is in an 18 pt level style, so its pitch is 9 pt, and the next entry, in the default style, starts
    // below its last line (Review Focus 1).
    [Fact]
    public void AWrappedTitleCarriesItsLeaderAndNumberOnItsLastLine()
    {
        var title = string.Join(' ', Enumerable.Repeat("word", 40));
        var contents = Contents(new TextStyle().FontSize(18));
        var page = Page(Known(new PlacedHeading(title, 1, null, 7, 700), new PlacedHeading("Next", 2, null, 8, 600)));
        var height = contents.Measure(new Size(Width, 742), page).Size.Height;

        var calls = Draw(contents, page);

        var titleLines = Lines(calls, text => text == title);
        Assert.True(titleLines.Count > 1, $"The title takes {titleLines.Count} line.");
        var last = titleLines[^1];
        var baseline = Baseline(last);
        var leader = Lines(calls, IsLeader)[0];
        Assert.Equal(baseline, Baseline(Assert.Single(Lines(calls, text => text == "7"))), 0.001);
        Assert.Equal(baseline, Baseline(leader), 0.001);
        Assert.All(Glyphs(leader), x => Assert.Equal(Width - (Math.Round((Width - x) / 9) * 9), x, 0.001));
        var next = Assert.Single(Lines(calls, text => text == "Next"));
        Assert.Equal(last.Y + Line(last).Height, next.Y, 0.001);
        Assert.Equal(next.Y + Line(next).Height - titleLines[0].Y, height, 0.001);
    }

    [Fact]
    public void EveryTitleLengthGetsADot()
    {
        for (var n = 1; n <= 120; n++)
        {
            var calls = Draw(Contents(), Known(new PlacedHeading(new string('x', n), 1, null, 1, 700)));

            var dots = Lines(calls, IsLeader).Sum(call => Glyphs(call).Count());
            Assert.True(dots >= 1, $"A title of {n} characters gets no dot.");
            if (n == 120)
            {
                Assert.True(Lines(calls, text => text.StartsWith('x')).Count > 1, "The longest title doesn't wrap.");
            }
        }
    }

    private static TableOfContentsElement Contents(TextStyle? levelOne = null) =>
        new(3, 12, 0, [levelOne ?? new TextStyle(), .. Enumerable.Repeat(new TextStyle(), 5)], new TextStyle(), Fonts);

    private static NavigationRecorder Known(params PlacedHeading[] headings)
    {
        var known = new NavigationRecorder();
        foreach (var heading in headings)
        {
            known.HeadingPlaced(heading);
        }

        return known;
    }

    private static PageContext Page(NavigationRecorder known) => new(1, 1, isRenderPass: false, known: known);

    private static List<CanvasCall> Draw(TableOfContentsElement contents, NavigationRecorder known) => Draw(contents, Page(known));

    private static List<CanvasCall> Draw(TableOfContentsElement contents, PageContext page)
    {
        var canvas = new RecordingCanvas();
        canvas.BeginPage(595, 842);
        _ = contents.Draw(new Size(Width, 742), canvas, page);
        canvas.EndPage();
        return canvas.Pages[0].Calls;
    }

    // The text lines whose paragraph's text passes the test, top to bottom.
    private static List<CanvasCall> Lines(List<CanvasCall> calls, Func<string, bool> text) =>
        [.. calls.Where(call => call.Kind == "TextLine" && text(call.Layout!.Source.Text)).OrderBy(call => call.Y)];

    private static bool IsLeader(string text) => text.Length > 0 && text.All(c => c == '.');

    private static Maviray.Pdf.Text.TextLine Line(CanvasCall call) => call.Layout!.Lines[call.LineIndex];

    private static double Baseline(CanvasCall call) => call.Y + Line(call).Baseline;

    // Each glyph's left edge on the page: the call's x, the line's offset and the glyph's x.
    private static IEnumerable<double> Glyphs(CanvasCall call) =>
        Line(call).Runs.SelectMany(run => run.Glyphs).Select(glyph => call.X + Line(call).Offset + glyph.X);
}
