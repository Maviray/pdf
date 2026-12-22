using System.Text;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Tests.Elements;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Fluent;

// The text calls of L-02: .Text(string) with its span builder, and .Text(t => ...) with spans, page numbers and alignment.
public sealed class TextBuilderTests
{
    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")))
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Bold")));

    private static readonly Size Space = new(495, 742);

    [Fact]
    public void ASpanIsStyledByItsBuilder()
    {
        var root = new ContainerSlot();
        root.Text("fett").Bold().FontSize(14).FontColor(Color.FromHex("#CC0000"));

        var line = Assert.Single(ElementCanvas.Draw(Build(root), Space).Calls);

        var span = line.Layout!.Source.Source.Spans[0];
        Assert.Equal(("NotoSans-Bold", 14.0), (span.Style.Font.PostScriptName, span.Style.Size));
        Assert.Equal([new SpanPaint(Color.FromHex("#CC0000").ToDevice())], line.Paints);
    }

    [Fact]
    public void PageNumberAndPageCountSpans()
    {
        var footer = new ContainerSlot();
        footer.Text(text =>
        {
            text.Span("Seite ");
            text.PageNumber();
            text.Span(" von ");
            text.PageCount();
        });
        var canvas = new RecordingCanvas();
        var content = new Column([new FixedBlock("A", 10, 10, Color.Black.ToDevice())], 0);

        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, Build(footer))], canvas);

        Assert.Equal("Seite 1 von 1", LineText(canvas.Pages[0].Calls.Single(call => call.Kind == "TextLine")));
    }

    // KL-01, KL-02: Noto Sans Regular kerns AVATAR's pairs by -220 units of 1,000 in all, so at 10 pt the kerned span is
    // 2.2 pt narrower, and its style says it kerns.
    [Fact]
    public void AKernedSpanDrawsNarrower()
    {
        var kerned = new ContainerSlot();
        kerned.Text("AVATAR").FontSize(10).Kerning();
        var plain = new ContainerSlot();
        plain.Text("AVATAR").FontSize(10).Kerning(false);

        var (kernedSize, kernedCalls) = ElementCanvas.Draw(Build(kerned), Space);
        var (plainSize, plainCalls) = ElementCanvas.Draw(Build(plain), Space);

        Assert.Equal(-2.2, kernedSize.Size.Width - plainSize.Size.Width, 2);
        Assert.True(kernedCalls[0].Layout!.Source.Source.Spans[0].Style.Kerning);
        Assert.False(plainCalls[0].Layout!.Source.Source.Spans[0].Style.Kerning);
    }

    // KL-01: Noto Sans ligates office's ffi as glyph 1656, so it draws four glyphs, not six.
    [Fact]
    public void ALigatedSpanDrawsLigatures()
    {
        var ligated = new ContainerSlot();
        ligated.Text("office").FontSize(10).Ligatures();
        var plain = new ContainerSlot();
        plain.Text("office").FontSize(10).Ligatures(false);

        var (_, ligatedCalls) = ElementCanvas.Draw(Build(ligated), Space);
        var (_, plainCalls) = ElementCanvas.Draw(Build(plain), Space);

        var glyphs = ligatedCalls[0].Layout!.Lines[0].Runs.SelectMany(run => run.Glyphs).ToArray();
        Assert.Equal(4, glyphs.Length);
        Assert.Equal(1656, glyphs[1].GlyphId);
        Assert.Equal(6, plainCalls[0].Layout!.Lines[0].Runs.SelectMany(run => run.Glyphs).Count());
        Assert.True(ligatedCalls[0].Layout!.Source.Source.Spans[0].Style.Ligatures);
        Assert.False(plainCalls[0].Layout!.Source.Source.Spans[0].Style.Ligatures);
    }

    // KL-02: drawn by the document, the ligatures copy out as their letters, through the font's ToUnicode.
    [Fact]
    public void ALigatedSpanCopiesOut()
    {
        var path = GeneratedFiles.Save(Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic());
            document.Page(page => page.Content().Text("office waffle").Ligatures());
        }).ToBytes());

        Assert.Equal("office waffle", Poppler.ExtractText(path));
    }

    [Fact]
    public void AlignmentApplies()
    {
        var root = new ContainerSlot();
        root.Text(text => text.AlignCenter().Span("Mitte"));

        var (measurement, calls) = ElementCanvas.Draw(Build(root), Space);

        Assert.Equal((495 - measurement.Size.Width) / 2, calls[0].Layout!.Lines[0].Offset, 9);
    }

    [Fact]
    public void ADefaultTextStyleReachesTheTextInside()
    {
        var root = new ContainerSlot();
        root.DefaultTextStyle(style => style.FontSize(20).LineHeight(1)).Text("gross");

        Assert.Equal(20, Build(root).Measure(Space, new PageContext(1, 1, isRenderPass: true)).Size.Height, 6);
    }

    [Fact]
    public void ASpanWinsOverTheInheritedStyle()
    {
        var root = new ContainerSlot();
        root.DefaultTextStyle(style => style.FontSize(20).LineHeight(1)).Text("klein").FontSize(10);

        Assert.Equal(10, Build(root).Measure(Space, new PageContext(1, 1, isRenderPass: true)).Size.Height, 6);
    }

    [Fact]
    public void AStyleCallAfterBuildingThrows()
    {
        var root = new ContainerSlot();
        var span = root.Text("spaet");
        Build(root);

        Assert.Throws<InvalidOperationException>(() => span.Bold());
    }

    // A span's link is set like its style (LK-02; P3.6 review, minor 5).
    [Fact]
    public void ALinkCallAfterBuildingThrows()
    {
        var root = new ContainerSlot();
        var span = root.Text("spaet");
        Build(root);

        Assert.Throws<InvalidOperationException>(() => span.Link("a"));
        Assert.Throws<InvalidOperationException>(() => span.Hyperlink("https://example.com"));
    }

    [Fact]
    public void NullTextThrows()
    {
        Assert.Throws<ArgumentNullException>(() => new ContainerSlot().Text((string)null!));
        new ContainerSlot().Text(text => Assert.Throws<ArgumentNullException>(() => text.Span(null!)));
    }

    [Fact]
    public void ASpanBuildersArgumentsAreChecked()
    {
        var span = new ContainerSlot().Text("x");

        Assert.Throws<ArgumentOutOfRangeException>(() => span.FontSize(0));
        Assert.Throws<ArgumentException>(() => span.FontFamily(" "));
    }

    [Fact]
    public void JustifyOrphansAndWidowsReturnTheBuilder() =>
        new ContainerSlot().Text(text =>
        {
            Assert.Same(text, text.Justify());
            Assert.Same(text, text.Orphans(3));
            Assert.Same(text, text.Widows(3));
        });

    [Fact]
    public void JustifyReachesTheParagraph()
    {
        var root = new ContainerSlot();
        root.Text(text => text.Justify().Span("aa bb cc"));

        var (_, calls) = ElementCanvas.Draw(Build(root), Space);

        Assert.Equal(TextAlignment.Justify, calls[0].Layout!.Source.Source.Alignment);
    }

    [Fact]
    public void JustifyOrphansAndWidowsAfterBuildingThrow()
    {
        var root = new ContainerSlot();
        TextBuilder? builder = null;
        root.Text(text => builder = text);
        Build(root);

        Assert.Throws<InvalidOperationException>(() => builder!.Justify());
        Assert.Throws<InvalidOperationException>(() => builder!.Orphans(2));
        Assert.Throws<InvalidOperationException>(() => builder!.Widows(2));
    }

    [Fact]
    public void OrphansAndWidowsBelowOneThrow() =>
        new ContainerSlot().Text(text =>
        {
            foreach (var call in new Action[] { () => text.Orphans(0), () => text.Widows(0) })
            {
                var error = Assert.Throws<ArgumentOutOfRangeException>(call);
                Assert.Equal("lines", error.ParamName);
                Assert.StartsWith("A text keeps at least one line on each side of a page break.", error.Message, StringComparison.Ordinal);
            }
        });

    // PA-01: 1 cm is 72 / 2.54 pt, added between the two paragraphs' lines.
    [Fact]
    public void ParagraphSpacingTakesAUnit() =>
        Assert.Equal(72 / 2.54, Gap(text => text.ParagraphSpacing(1, Unit.Centimetre)) - Gap(_ => { }), 1e-9);

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ParagraphSpacingRefusesANegativeOrEndlessLength(double spacing) =>
        new ContainerSlot().Text(text =>
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => text.ParagraphSpacing(spacing));
            Assert.Equal("spacing", error.ParamName);
            Assert.StartsWith("A length must be zero or more, and finite.", error.Message, StringComparison.Ordinal);
        });

    [Fact]
    public void ParagraphSpacingReturnsTheBuilder() =>
        new ContainerSlot().Text(text => Assert.Same(text, text.ParagraphSpacing(6)));

    [Fact]
    public void ParagraphSpacingAfterBuildingThrows()
    {
        var root = new ContainerSlot();
        TextBuilder? builder = null;
        root.Text(text => builder = text);
        Build(root);

        Assert.Throws<InvalidOperationException>(() => builder!.ParagraphSpacing(6));
    }

    // PA-01: 1 cm is 72 / 2.54 pt.
    [Fact]
    public void FirstLineIndentTakesAUnit() =>
        Assert.Equal(72 / 2.54, FirstGlyph(text => text.FirstLineIndent(1, Unit.Centimetre)) - FirstGlyph(_ => { }), 1e-9);

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void FirstLineIndentRefusesANegativeOrEndlessLength(double indent) =>
        new ContainerSlot().Text(text =>
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => text.FirstLineIndent(indent));
            Assert.Equal("indent", error.ParamName);
            Assert.StartsWith("A length must be zero or more, and finite.", error.Message, StringComparison.Ordinal);
        });

    [Fact]
    public void FirstLineIndentReturnsTheBuilder() =>
        new ContainerSlot().Text(text => Assert.Same(text, text.FirstLineIndent(12)));

    [Fact]
    public void FirstLineIndentAfterBuildingThrows()
    {
        var root = new ContainerSlot();
        TextBuilder? builder = null;
        root.Text(text => builder = text);
        Build(root);

        Assert.Throws<InvalidOperationException>(() => builder!.FirstLineIndent(12));
    }

    /// <summary>Where the first glyph of <c>a</c> is drawn, from the page's left edge.</summary>
    private static double FirstGlyph(Action<TextBuilder> format)
    {
        var call = DrawText(format, "a")[0];
        return call.X + call.Layout!.Lines[call.LineIndex].Runs[0].Glyphs[0].X;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void MaxLinesRefusesFewerThanOne(int lines) =>
        new ContainerSlot().Text(text =>
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => text.MaxLines(lines));
            Assert.Equal("lines", error.ParamName);
            Assert.StartsWith("A text keeps at least one line.", error.Message, StringComparison.Ordinal);
        });

    [Fact]
    public void MaxLinesReturnsTheBuilder() =>
        new ContainerSlot().Text(text => Assert.Same(text, text.MaxLines(3)));

    [Fact]
    public void MaxLinesAfterBuildingThrows()
    {
        var root = new ContainerSlot();
        TextBuilder? builder = null;
        root.Text(text => builder = text);
        Build(root);

        Assert.Throws<InvalidOperationException>(() => builder!.MaxLines(3));
    }

    // IE-01: the element is set between the spans, as wide as its box.
    [Fact]
    public void InlineSetsAnElementBetweenTheSpans()
    {
        var root = new ContainerSlot();
        root.Text(text =>
        {
            text.Span("ab");
            text.Inline().Width(20).Height(10).Background(Color.FromHex("#CC0000"));
            text.Span("cd");
        });

        var calls = ElementCanvas.Draw(Build(root), Space).Calls;

        // The line is drawn in two parts, the element between them.
        var call = calls.First(c => c.Kind == "TextLine");
        var runs = call.Layout!.Lines[call.LineIndex].Runs;
        var box = runs.Single(run => run.Glyphs.Count == 0);
        var rectangle = calls.Single(c => c.Kind == "Rectangle");
        Assert.Equal(call.X + box.X, rectangle.X, 6);
        Assert.Equal((20.0, 10.0), (rectangle.Width, rectangle.Height));
        Assert.Equal(box.X + 20, runs[^1].X, 6);
    }

    [Fact]
    public void AnEmptyInlineIsAnEmptyBox()
    {
        var root = new ContainerSlot();
        root.Text(text =>
        {
            text.Span("ab");
            text.Inline();
            text.Span("cd");
        });

        // Nothing is drawn for the box: the line's two parts, before it and after it, are all.
        var calls = ElementCanvas.Draw(Build(root), Space).Calls;
        Assert.Equal(new[] { (0, 1), (2, int.MaxValue) }, calls.Select(c => (c.FirstRun, c.EndRun)));
        Assert.All(calls, c => Assert.Equal("TextLine", c.Kind));
        var call = calls[0];

        var runs = call.Layout!.Lines[call.LineIndex].Runs;
        Assert.Equal(3, runs.Count);
        Assert.Empty(runs[1].Glyphs);
        Assert.Equal(runs[1].X, runs[2].X);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void InlineRefusesAnUndefinedAlignment(int alignment) =>
        new ContainerSlot().Text(text =>
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => text.Inline((InlineAlignment)alignment));
            Assert.Equal("alignment", error.ParamName);
            Assert.StartsWith("An inline alignment must be Baseline, Middle or Top.", error.Message, StringComparison.Ordinal);
        });

    [Fact]
    public void InlineAfterBuildingThrows()
    {
        var root = new ContainerSlot();
        TextBuilder? builder = null;
        root.Text(text => builder = text);
        Build(root);

        Assert.Throws<InvalidOperationException>(() => builder!.Inline());
    }

    // L-05: an inline element's path runs through its text's.
    [Fact]
    public void AnInlineElementsErrorNamesItsPath()
    {
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts));
            document.Page(page => page.Content().Text(text =>
            {
                text.Span("a");
                text.Inline().Text("b").FontFamily("Missing");
            }));
        });

        var error = Assert.Throws<LayoutException>(() => document.ToBytes());

        Assert.Equal("Page 1 > Content > Text > Inline 1 > Text", error.ElementPath);
    }

    // Review Focus 2 and LK-03: the dropped span is never drawn, so no section is looked up for it.
    [Fact]
    public void ADroppedPageNumberOfIsntLookedUp()
    {
        Assert.NotEmpty(PageNumberOfMissing(text => text.MaxLines(1)).ToBytes());
        Assert.Throws<LayoutException>(() => PageNumberOfMissing(_ => { }).ToBytes());
    }

    /// <summary>A document of one text, <c>A</c>, line feed, <c>B </c>, and the page of a section no one has.</summary>
    private static Document PageNumberOfMissing(Action<TextBuilder> format) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts));
        document.Page(page => page.Content().Text(text =>
        {
            format(text);
            text.Span("A\nB ");
            text.PageNumberOf("missing");
        }));
    });

    /// <summary>How far below the first line of <c>a</c>, line feed, <c>b</c> its second line is drawn.</summary>
    private static double Gap(Action<TextBuilder> format)
    {
        var calls = DrawText(format, "a\nb");
        return calls[1].Y - calls[0].Y;
    }

    /// <summary>The lines a text of <paramref name="text"/>, set by <paramref name="format"/>, draws.</summary>
    private static List<CanvasCall> DrawText(Action<TextBuilder> format, string text)
    {
        var root = new ContainerSlot();
        root.Text(builder =>
        {
            format(builder);
            builder.Span(text);
        });

        return ElementCanvas.Draw(Build(root), Space).Calls;
    }

    private static Element Build(ContainerSlot root) => root.Build(new BuildContext(new TextStyle(), Fonts));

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
