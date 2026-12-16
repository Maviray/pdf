using System.IO.Compression;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Wrap in documents (spec FL-02, NA-01), read back from the files. On A4 with margins of 50 the wrap is 495.2756 wide
// and 741.8898 high. A tag is 115 x 20, and with spacings of 10 and 5 four go to a line, 490 wide, and 29 lines to a
// page. Positions are compared within 0.5 pt (RG-02), and differences between two words within 0.01 pt.
public sealed class WrapDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Grey = Color.FromRgb(230, 230, 230);

    [Fact]
    public void TagsFillTheLinesThenTheNextPage()
    {
        var path = Save(content => content.Wrap(wrap => Tags(wrap.HorizontalSpacing(10).VerticalSpacing(5), 150)));

        var first = Words(path, 1);
        var second = Words(path, 2);

        Assert.Equal(2, Poppler.MediaBoxes(path).Count);
        Assert.Equal(Names("Tag", 1, 116), Matches(Poppler.ExtractRawText(path, 1), @"Tag\d+"));
        Assert.Equal(Names("Tag", 117, 150), Matches(Poppler.ExtractRawText(path, 2), @"Tag\d+"));
        for (var n = 1; n <= 150; n++)
        {
            var word = n <= 116 ? first[$"Tag{n}"] : second[$"Tag{n}"];
            Assert.Equal(50 + (125 * ((n - 1) % 4)), word.XMin, 0.5);
        }

        Assert.Equal(25, first["Tag5"].YMin - first["Tag1"].YMin, 0.01);
        Assert.Equal(first["Tag1"].YMin, second["Tag117"].YMin, 0.01);
    }

    [Theory]
    [InlineData("Left", new[] { 50.0, 175, 300, 425, 50, 175 })]
    [InlineData("Center", new[] { 52.6378, 177.6378, 302.6378, 427.6378, 177.6378, 302.6378 })]
    [InlineData("Right", new[] { 55.2756, 180.2756, 305.2756, 430.2756, 305.2756, 430.2756 })]
    [InlineData("Justify", new[] { 50, 176.7585, 303.5171, 430.2756, 50, 175 })]
    public void EachAlignmentPlacesTheLines(string alignment, double[] lefts)
    {
        var path = Save(
            content => content.Wrap(wrap => Tags(Align(wrap.HorizontalSpacing(10).VerticalSpacing(5), alignment), 6)),
            name: $"Align-{alignment}");

        var words = Words(path, 1);

        for (var n = 1; n <= 6; n++)
        {
            Assert.Equal(lefts[n - 1], words[$"Tag{n}"].XMin, 0.5);
        }
    }

    [Theory]
    [InlineData("Top", new[] { 0.0, 0, 0 })]
    [InlineData("Middle", new[] { 10.0, 0, 5 })]
    [InlineData("Bottom", new[] { 20.0, 0, 10 })]
    public void EachItemIsPlacedInItsLinesHeight(string alignment, double[] tops)
    {
        var path = Save(
            content => content.Wrap(wrap =>
            {
                Align(wrap.HorizontalSpacing(10), alignment);
                wrap.Item().Width(100).Height(20).Text("Item1");
                wrap.Item().Width(100).Height(40).Text("Item2");
                wrap.Item().Width(100).Height(30).Text("Item3");
            }),
            name: $"Height-{alignment}");

        var words = Words(path, 1);

        for (var n = 1; n <= 3; n++)
        {
            Assert.Equal(tops[n - 1], words[$"Item{n}"].YMin - words["Item2"].YMin, 0.01);
        }
    }

    // A link covers what its content draws (LK-02), so each tag has a background, which draws its whole box.
    [Fact]
    public void ALinkOnAnItemCoversItsBox()
    {
        var path = Save(content => content.Wrap(wrap =>
        {
            wrap.HorizontalSpacing(10).VerticalSpacing(5).Justify();
            for (var n = 1; n <= 6; n++)
            {
                wrap.Item().Hyperlink($"https://example.com/{n}").Width(115).Height(20).Background(Grey).Text($"Tag{n}");
            }
        }));

        var links = PdfNavigation.Links(path).ToDictionary(link => link.Uri!);
        double[] lefts = [50, 176.7585, 303.5171, 430.2756, 50, 175];

        Assert.Equal(6, links.Count);
        for (var n = 1; n <= 6; n++)
        {
            var link = links[$"https://example.com/{n}"];
            var top = n <= 4 ? 791.8898 : 766.8898;
            Assert.Equal(lefts[n - 1], link.Left, 0.5);
            Assert.Equal(115, link.Right - link.Left, 0.01);
            Assert.Equal(top, link.Top, 0.5);
            Assert.Equal(top - 20, link.Bottom, 0.5);
        }
    }

    [Fact]
    public void ALongTextTakesTheWrapsWidth()
    {
        var path = Save(content => content.Wrap(wrap =>
        {
            wrap.HorizontalSpacing(10).VerticalSpacing(5);
            wrap.Item().Text("Kurz1");
            wrap.Item().Text(string.Join(" ", Names("Lang", 1, 60)));
            wrap.Item().Text("Kurz2");
        }));

        var words = Words(path, 1);

        Assert.All(["Kurz1", "Lang1", "Kurz2"], name => Assert.Equal(50, words[name].XMin, 0.5));
        Assert.True(words["Lang1"].YMin > words["Kurz1"].YMin, "Lang1 isn't below Kurz1.");
        Assert.True(words["Kurz2"].YMin > words["Lang60"].YMin, "Kurz2 isn't below Lang60.");
        Assert.All(words.Values, word => Assert.True(word.XMax <= 545.7756, $"{word.Text} ends at {word.XMax}."));
    }

    [Fact]
    public void InARowsAutoItemTheWrapKeepsOneLine()
    {
        var path = Save(content => content.Row(row =>
        {
            row.Auto().Wrap(wrap =>
            {
                wrap.HorizontalSpacing(10);
                for (var n = 1; n <= 3; n++)
                {
                    wrap.Item().Width(50).Height(20).Text($"W{n}");
                }
            });
            row.Flex().Text("Rest");
        }));

        var words = Words(path, 1);

        Assert.Equal(words["W1"].YMin, words["W3"].YMin, 0.01);
        Assert.Equal(50, words["W1"].XMin, 0.5);
        Assert.Equal(110, words["W2"].XMin, 0.5);
        Assert.Equal(170, words["W3"].XMin, 0.5);
        Assert.Equal(220, words["Rest"].XMin, 0.5);
    }

    // The hidden item's Width stands outside its ShowWhen, so it takes width but no height, and its line has none.
    [Fact]
    public void ALineOfHiddenItemsTakesNoSpacing()
    {
        var path = Save(content => content.Wrap(wrap =>
        {
            wrap.VerticalSpacing(10);
            wrap.Item().Width(300).Height(20).Text("Above");
            wrap.Item().Width(300).ShowWhen(_ => false).Text("Hidden");
            wrap.Item().Width(300).Height(20).Text("Below");
        }));

        var words = Words(path, 1);

        Assert.False(words.ContainsKey("Hidden"));
        Assert.Equal(30, words["Below"].YMin - words["Above"].YMin, 0.01);
    }

    [Fact]
    public void APageCountInAnItemCountsThePages()
    {
        var path = Save(content => content.Wrap(wrap =>
        {
            wrap.HorizontalSpacing(10).VerticalSpacing(5);
            wrap.Item().Text(text =>
            {
                text.Span("Seite ");
                text.PageNumber();
                text.Span(" von ");
                text.PageCount();
            });
            Tags(wrap, 150);
        }));

        Assert.Equal(2, Poppler.MediaBoxes(path).Count);
        Assert.Contains("Seite 1 von 2", Poppler.ExtractRawText(path, 1), StringComparison.Ordinal);
    }

    [Fact]
    public void AnItemThatSplitsThrows()
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => content.Wrap(wrap =>
        {
            Tags(wrap, 1);
            wrap.Item().PageBreak();
        })));

        Assert.Equal(
            "Page 1 > Content > Wrap > Item 2 > PageBreak: an item of a wrap must fit in full, because it is set in a line whole. The space is 495.28 \u00D7 \u221E pt.",
            error.Message);
    }

    [Fact]
    public void ColumnsInAnItemThrow()
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => content.Wrap(wrap => wrap.Item().Columns(2).Text("x"))));

        Assert.Equal(
            "Page 1 > Content > Wrap > Item 1 > Columns: columns need a bounded width, which a Row's Auto item, an element in a line of text and an item of a wrap don't give.",
            error.Message);
    }

    [Fact]
    public void ALineTooTallForAPageThrows()
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => content.Wrap(wrap => wrap.Item().Height(800))));

        Assert.Equal(
            "Page 1 > Content > Wrap: it can never fit. The space is 495.28 \u00D7 741.89 pt, and it needs 495.28 \u00D7 800 pt.",
            error.Message);
    }

    // Tags 115 x 20, numbered from 1.
    private static void Tags(WrapBuilder wrap, int count)
    {
        for (var n = 1; n <= count; n++)
        {
            wrap.Item().Width(115).Height(20).Text($"Tag{n}");
        }
    }

    private static WrapBuilder Align(WrapBuilder wrap, string alignment) => alignment switch
    {
        "Left" => wrap.AlignLeft(),
        "Center" => wrap.AlignCenter(),
        "Right" => wrap.AlignRight(),
        "Justify" => wrap.Justify(),
        "Top" => wrap.AlignTop(),
        "Middle" => wrap.AlignMiddle(),
        _ => wrap.AlignBottom(),
    };

    private static List<string> Names(string prefix, int first, int last) =>
        [.. Enumerable.Range(first, last - first + 1).Select(n => $"{prefix}{n}")];

    private static List<string> Matches(string text, string pattern) => [.. Regex.Matches(text, pattern).Select(match => match.Value)];

    // The page's words by their text, each of which the tests use once on a page.
    private static Dictionary<string, PdfWord> Words(string path, int page) =>
        Poppler.Words(path, page).ToDictionary(word => word.Text);

    private static string Save(Action<IContainer> content, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(
            Document.Create(document =>
            {
                document.Settings(builder => builder.Fonts(Fonts).Deterministic().Compression(CompressionLevel.NoCompression));
                document.Page(builder =>
                {
                    builder.Margin(50);
                    builder.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
                    content(builder.Content());
                });
            }).ToBytes(),
            name: name);
}
