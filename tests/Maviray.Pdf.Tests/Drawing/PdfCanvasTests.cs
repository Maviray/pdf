using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Text;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Drawing;

// The PDF canvas on uncompressed files, so the content stream can be read as text (spec L-10).
public sealed class PdfCanvasTests
{
    private const double PageWidth = 595;
    private const double PageHeight = 842;

    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly RgbColor Green = new(0, 1, 0);

    [Fact]
    public void ARectangleAtTheTopLeftLandsAtThePagesTopLeft()
    {
        var file = Draw(canvas => canvas.FillRectangle(0, 0, 100, 50, Red));

        Assert.Contains("1 0 0 rg\n0 792 100 50 re\nf\n", file, StringComparison.Ordinal);
    }

    [Fact]
    public void OffsetsAddUpAndPop()
    {
        var file = Draw(canvas =>
        {
            canvas.PushOffset(10, 20);
            canvas.PushOffset(5, 5);
            canvas.FillRectangle(1, 1, 2, 3, Red);
            canvas.PopOffset();
            canvas.FillRectangle(0, 0, 2, 3, Red);
            canvas.PopOffset();
        });

        Assert.Contains("16 813 2 3 re\nf\n10 819 2 3 re\nf\n", file, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFillColourIsWrittenOnceWhileItDoesntChange()
    {
        var file = Draw(canvas =>
        {
            canvas.FillRectangle(0, 0, 1, 1, Red);
            canvas.FillRectangle(2, 0, 1, 1, Red);
            canvas.FillRectangle(4, 0, 1, 1, Blue);
        });

        Assert.Equal(1, Count(file, "1 0 0 rg\n"));
        Assert.Equal(1, Count(file, "0 0 1 rg\n"));
    }

    [Fact]
    public void PoppingWithoutAPushThrows() => Draw(canvas => Assert.Throws<InvalidOperationException>(canvas.PopOffset));

    [Fact]
    public void EndingAPageWithAnOffsetThrows()
    {
        _ = PdfDocumentWriterTests.Write(document =>
        {
            var canvas = new PdfCanvas(document);
            canvas.BeginPage(PageWidth, PageHeight);
            canvas.PushOffset(1, 1);
            Assert.Throws<InvalidOperationException>(canvas.EndPage);
            canvas.PopOffset();
            canvas.EndPage();
        });
    }

    [Fact]
    public void ATextLineIsDrawnAtItsBaselineWithItsExtraAdvances()
    {
        var layout = Layout(new TextSpan("Ab", new SpanStyle(LayoutTestFont.Font, 10, letterSpacing: 1)));
        var line = layout.Lines[0];

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue)]));

        var tm = $"1 0 0 1 {Number(72 + line.Runs[0].X)} {Number(PageHeight - (100 + line.Baseline))} Tm\n";
        Assert.Matches(new Regex("0 0 1 rg\nBT\n/\\S+ 10 Tf\n" + Regex.Escape(tm) + @"\[<0001> -100 <0002>\] TJ" + "\nET\n"), file);
    }

    [Fact]
    public void ATextLineFollowsTheOffset()
    {
        var layout = Layout(new TextSpan("Ab", new SpanStyle(LayoutTestFont.Font, 10)));
        var line = layout.Lines[0];

        var file = Draw(canvas =>
        {
            canvas.PushOffset(10, 20);
            canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue)]);
            canvas.PopOffset();
        });

        Assert.Contains($"1 0 0 1 {Number(82 + line.Runs[0].X)} {Number(PageHeight - (120 + line.Baseline))} Tm\n", file, StringComparison.Ordinal);
    }

    // The scripts font sets a superscript at half the size, raised 5 pt; the line's baseline is 9 pt below its top
    // (P3.13 plan, ruling 2).
    [Fact]
    public void ARaisedRunIsDrawnAtItsSizeAboveTheBaseline()
    {
        var font = LayoutTestFont.Create(b => b.Scripts(500, 200, 500, 500));
        var layout = Layout(new TextSpan("x", new SpanStyle(font, 10)), new TextSpan("2", new SpanStyle(font, 10, script: ScriptPosition.Superscript)));
        Assert.Equal(9, layout.Lines[0].Baseline);

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue), new(Red)]));

        var plain = $"10 Tf\n1 0 0 1 {Number(72)} {Number(PageHeight - (100 + 9))} Tm\n";
        var raised = $"5 Tf\n1 0 0 1 {Number(77)} {Number(PageHeight - (100 + 9 - 5))} Tm\n";
        Assert.Contains(plain, file, StringComparison.Ordinal);
        Assert.Contains(raised, file, StringComparison.Ordinal);
    }

    // The span's every run is at its glyph size and shift, those of its fallback font too (Review Focus 1).
    [Fact]
    public void AFallbackRunOfARaisedSpanIsRaisedToo()
    {
        var font = LayoutTestFont.Create(b => b.Scripts(500, 200, 500, 500));
        var fallback = LayoutTestFont.Create(b => b.Map(0x00E4, LayoutTestFont.Letter));
        var text = "a" + (char)0x00E4;
        var layout = Layout(new TextSpan(text, new SpanStyle(font, 10, fallbacks: [fallback], script: ScriptPosition.Superscript)));
        var line = layout.Lines[0];

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue)]));

        Assert.Equal(2, line.Runs.Count);
        var y = Number(PageHeight - (100 + line.Baseline - 5));
        Assert.Equal(2, Regex.Count(file, "/\\S+ 5 Tf\n1 0 0 1 \\S+ " + Regex.Escape(y) + " Tm\n"));
    }

    // A line that holds a box is drawn in parts, its element between them: each part draws its own runs, and the part
    // that ends the line draws its decorations (P3.15, the final review, Important 1).
    [Fact]
    public void APartOfALineDrawsItsRunsAndTheLastPartTheDecorations()
    {
        var underlined = new SpanStyle(LayoutTestFont.Font, 10, underline: true);
        var box = new InlineSpan(new SpanStyle(LayoutTestFont.Font, 10), 0, InlineAlignment.Baseline, 10, 5);
        var layout = Layout(new TextSpan("ab", underlined), box, new TextSpan("cd", underlined));
        var line = layout.Lines[0];
        Assert.Equal(3, line.Runs.Count);
        Assert.Equal(2, line.Decorations.Count);
        string Start(int run) => $"1 0 0 1 {Number(72 + line.Runs[run].X)} ";

        var first = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue), new(Blue), new(Blue)], 0, 1));
        var last = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue), new(Blue), new(Blue)], 2, int.MaxValue));

        Assert.Contains(Start(0), first, StringComparison.Ordinal);
        Assert.DoesNotContain(Start(2), first, StringComparison.Ordinal);
        Assert.DoesNotContain(" re\nf\n", first, StringComparison.Ordinal);
        Assert.Contains(Start(2), last, StringComparison.Ordinal);
        Assert.DoesNotContain(Start(0), last, StringComparison.Ordinal);
        Assert.Contains(Rectangle(line.Decorations[0], 0), last, StringComparison.Ordinal);
        Assert.Contains(Rectangle(line.Decorations[1], 0), last, StringComparison.Ordinal);
    }

    // A line in a colour of its own is drawn in it (spec SP-03; P3.13 plan, ruling 7).
    [Fact]
    public void ALineInItsOwnColour()
    {
        var layout = Layout(new TextSpan("ab", new SpanStyle(LayoutTestFont.Font, 10, underline: true)));
        var underline = Assert.Single(layout.Lines[0].Decorations);

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new SpanPaint(Blue, Red, Blue)]));

        var rectangle = Rectangle(underline, 0);
        var at = file.IndexOf(rectangle, StringComparison.Ordinal);
        Assert.True(at >= 0, $"No rectangle {rectangle.TrimEnd()} in the content.");
        var colour = file.LastIndexOf(" rg\n", at, StringComparison.Ordinal);
        Assert.Equal("1 0 0", file[(file.LastIndexOf('\n', colour) + 1)..colour]);
    }

    // abcd is 20 pt wide, and each line 0.5 pt thick (P3.13 plan, ruling 6): a dotted line has 20 dots 1 pt apart, a
    // dashed one dashes of 1.5 pt and gaps of 1 pt, and a wave 14 half-waves of 1.5 pt, rising first, then falling.
    // An underline is drawn in red and a strikethrough in green (ruling 7).
    [Theory]
    [InlineData(TextLineStyle.Double, false)]
    [InlineData(TextLineStyle.Double, true)]
    [InlineData(TextLineStyle.Dotted, false)]
    [InlineData(TextLineStyle.Dotted, true)]
    [InlineData(TextLineStyle.Dashed, false)]
    [InlineData(TextLineStyle.Dashed, true)]
    [InlineData(TextLineStyle.Wavy, false)]
    [InlineData(TextLineStyle.Wavy, true)]
    public void EachLineStyleIsDrawnByItsGeometry(TextLineStyle style, bool strikethrough)
    {
        var layout = Layout(new TextSpan("abcd", Lined(style, strikethrough)));
        var decoration = Assert.Single(layout.Lines[0].Decorations);
        Assert.Equal((style, 20.0, 0.5), (decoration.Style, decoration.Width, decoration.Thickness));

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new SpanPaint(Blue, Red, Green)]));

        var centre = Centre(decoration);
        var colour = strikethrough ? "0 1 0" : "1 0 0";
        var expected = style switch
        {
            TextLineStyle.Double when strikethrough => $"{colour} rg\n" + Rectangle(decoration, -0.5) + Rectangle(decoration, 0.5),
            TextLineStyle.Double => $"{colour} rg\n" + Rectangle(decoration, 0) + Rectangle(decoration, 1),
            TextLineStyle.Dotted => $"q\n{colour} RG\n0.5 w\n1 J\n[0 1] 0 d\n{Number(72.25)} {Number(centre)} m\n{Number(91.75)} {Number(centre)} l\nS\nQ\n",
            TextLineStyle.Dashed => $"q\n{colour} RG\n0.5 w\n[1.5 1] 0 d\n{Number(72)} {Number(centre)} m\n{Number(92)} {Number(centre)} l\nS\nQ\n",
            _ => $"q\n{Number(72)} {Number(centre - 1)} {Number(20)} {Number(2)} re\nW n\n{colour} RG\n0.5 w\n{Number(72)} {Number(centre)} m\n",
        };
        var at = file.IndexOf(expected, StringComparison.Ordinal);
        Assert.True(at >= 0, $"No {style} line in the content:\n{file}");
        if (style == TextLineStyle.Wavy)
        {
            var wave = file[(at + expected.Length)..];
            var curves = wave[..wave.IndexOf("S\nQ\n", StringComparison.Ordinal)].Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(14, curves.Length);
            Assert.All(curves, curve => Assert.EndsWith(" c", curve, StringComparison.Ordinal));
            Assert.Equal($"{Number(72.5)} {Number(centre + 2.0 / 3)} {Number(73)} {Number(centre + 2.0 / 3)} {Number(73.5)} {Number(centre)} c", curves[0]);
            Assert.Equal($"{Number(74)} {Number(centre - 2.0 / 3)} {Number(74.5)} {Number(centre - 2.0 / 3)} {Number(75)} {Number(centre)} c", curves[1]);
        }
    }

    // A line drawn under an offset moves with it, as its text does (the final review).
    [Fact]
    public void AStrokedLineFollowsTheOffset()
    {
        var layout = Layout(new TextSpan("abcd", Lined(TextLineStyle.Dashed, strikethrough: false)));
        var centre = Number(Centre(Assert.Single(layout.Lines[0].Decorations)) - 20);

        var file = Draw(canvas =>
        {
            canvas.PushOffset(10, 20);
            canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue)]);
            canvas.PopOffset();
        });

        Assert.Contains($"{Number(82)} {centre} m\n{Number(102)} {centre} l\n", file, StringComparison.Ordinal);
    }

    // A font whose post table gives its underline a thickness of -50: the dotted line is stroked 0.5 pt wide, along the
    // middle of the rectangle a solid line fills, 1 pt to 0.5 pt below the baseline (the final review).
    [Fact]
    public void ANegativeThicknessIsStrokedAlongItsRectangle()
    {
        var font = LayoutTestFont.Create(b => b.Underline(-100, -50));
        var layout = Layout(new TextSpan("abcd", new SpanStyle(font, 10, underline: true, underlineStyle: TextLineStyle.Dotted)));
        var underline = Assert.Single(layout.Lines[0].Decorations);

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue)]));

        var centre = Number(PageHeight - (100 + underline.Top + underline.Thickness / 2));
        Assert.Contains($"0.5 w\n1 J\n[0 1] 0 d\n{Number(72.25)} {centre} m\n", file, StringComparison.Ordinal);
    }

    // A run of one letter, 5 pt wide: its dots, dashes and wave stay inside it (Review Focus 4).
    [Theory]
    [InlineData(TextLineStyle.Dotted)]
    [InlineData(TextLineStyle.Dashed)]
    [InlineData(TextLineStyle.Wavy)]
    public void AOneLetterRunsLineStaysInsideIt(TextLineStyle style)
    {
        var layout = Layout(new TextSpan("a", Lined(style, strikethrough: false)));
        var centre = Number(Centre(Assert.Single(layout.Lines[0].Decorations)));

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue)]));

        var expected = style switch
        {
            TextLineStyle.Dotted => $"{Number(76.75)} {centre} l\n",
            TextLineStyle.Dashed => $"{Number(77)} {centre} l\n",
            _ => $" {Number(5)} {Number(2)} re\nW n\n",
        };
        Assert.Contains(expected, file, StringComparison.Ordinal);
    }

    // The first line, "aa bb cc dd ee", is 60 pt in 62: its underline covers the stretched spaces (Review Focus 3).
    [Fact]
    public void AStretchedRunsLineCoversTheStretch()
    {
        var paragraph = new Paragraph([new TextSpan("aa bb cc dd ee ff gg", Lined(TextLineStyle.Dashed, strikethrough: false))], TextAlignment.Justify);
        var layout = PreparedParagraph.Prepare(paragraph).Fill(62);
        var underline = layout.Lines[0].Decorations[0];
        Assert.Equal(62, underline.Width, 9);

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue)]));

        var centre = Number(Centre(underline));
        Assert.Contains($"{Number(72)} {centre} m\n{Number(72 + underline.Width)} {centre} l\n", file, StringComparison.Ordinal);
    }

    [Fact]
    public void ADecorationIsAFilledRectangleInItsSpansColour()
    {
        var layout = Layout(
            new TextSpan("Ab ", new SpanStyle(LayoutTestFont.Font, 10)),
            new TextSpan("cd", new SpanStyle(LayoutTestFont.Font, 10, underline: true)));
        var underline = Assert.Single(layout.Lines[0].Decorations);

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue), new(Red)]));

        // The red run before it already set the colour, so the rectangle follows it with no colour of its own.
        var rectangle = $"{Number(72 + underline.X)} {Number(PageHeight - (100 + underline.Top + underline.Thickness))} " +
            $"{Number(underline.Width)} {Number(underline.Thickness)} re\nf\n";
        var at = file.IndexOf(rectangle, StringComparison.Ordinal);
        Assert.True(at >= 0, $"No rectangle {rectangle.TrimEnd()} in the content.");
        var colour = file.LastIndexOf(" rg\n", at, StringComparison.Ordinal);
        Assert.Equal("1 0 0", file[(file.LastIndexOf('\n', colour) + 1)..colour]);
    }

    [Fact]
    public void EachFontIsEmbeddedOnce()
    {
        var layout = Layout(new TextSpan("Ab", new SpanStyle(LayoutTestFont.Font, 10)));

        var file = Latin1(PdfDocumentWriterTests.Write(document =>
        {
            var canvas = new PdfCanvas(document);
            for (var page = 0; page < 2; page++)
            {
                canvas.BeginPage(PageWidth, PageHeight);
                canvas.DrawTextLine(layout, 0, 72, 100, [new(Blue)]);
                canvas.DrawTextLine(layout, 0, 72, 200, [new(Blue)]);
                canvas.EndPage();
            }
        }));

        Assert.Equal(1, Count(file, "/FontFile2"));
    }

    [Fact]
    public void ALineNeedsAColourForEverySpan()
    {
        var layout = Layout(new TextSpan("Ab", new SpanStyle(LayoutTestFont.Font, 10)));

        Draw(canvas => Assert.Throws<ArgumentException>(() => canvas.DrawTextLine(layout, 0, 0, 0, [])));
    }

    private static TextLayout Layout(params TextSpan[] spans) => PreparedParagraph.Prepare(new Paragraph(spans)).Fill(1000);

    // A decoration's rectangle drawn at (72, 100), moved down by shift, as the canvas fills it.
    private static string Rectangle(TextDecoration decoration, double shift) =>
        $"{Number(72 + decoration.X)} {Number(PageHeight - (100 + decoration.Top + shift) - decoration.Thickness)} " +
        $"{Number(decoration.Width)} {Number(decoration.Thickness)} re\nf\n";

    // A decoration's centre in PDF space, drawn at (72, 100).
    private static double Centre(TextDecoration decoration) => PageHeight - (100 + decoration.Top + decoration.Thickness / 2);

    private static SpanStyle Lined(TextLineStyle style, bool strikethrough) => strikethrough
        ? new SpanStyle(LayoutTestFont.Font, 10, strikethrough: true, strikethroughStyle: style)
        : new SpanStyle(LayoutTestFont.Font, 10, underline: true, underlineStyle: style);

    // A box at (36, 36) of 32 × 48 on an 842 pt page has its bottom left at (36, 758) in PDF space (P2.11 plan, Task 2).
    [Theory]
    [InlineData(1, "32 0 0 48 36 758")]
    [InlineData(2, "-32 0 0 48 68 758")]
    [InlineData(3, "-32 0 0 -48 68 806")]
    [InlineData(4, "32 0 0 -48 36 806")]
    [InlineData(5, "0 -48 -32 0 68 806")]
    [InlineData(6, "0 -48 32 0 36 806")]
    [InlineData(7, "0 48 32 0 36 758")]
    [InlineData(8, "0 48 -32 0 68 758")]
    public void EachOrientationIsItsMatrix(int orientation, string matrix)
    {
        var image = RasterImage.Read(new TestJpegBuilder().Exif((ushort)orientation).Tables().Frame(48, 32).Scan(1).End().Build());

        var file = Draw(canvas => canvas.DrawImage(image, 36, 36, 32, 48));

        Assert.Contains($"q\n{matrix} cm\n/Im1 Do\nQ\n", file, StringComparison.Ordinal);
    }

    [Fact]
    public void ADrawnImageIsInItsPagesResources()
    {
        var image = RasterImage.Read(new TestJpegBuilder().Jfif().Tables().Frame(48, 32).Scan(1, 2, 3).End().Build());
        var bytes = PdfDocumentWriterTests.Write(document =>
        {
            var canvas = new PdfCanvas(document);
            for (var page = 1; page <= 3; page++)
            {
                canvas.BeginPage(PageWidth, PageHeight);
                canvas.PushOffset(10, 10);
                if (page != 2)
                {
                    canvas.DrawImage(image, 0, 0, 48, 32);
                }

                canvas.PopOffset();
                canvas.EndPage();
            }
        });

        var pages = Regex.Matches(Latin1(bytes), "/Type /Page /Parent [^\n]*").Select(page => page.Value).ToList();
        Assert.Equal(3, pages.Count);
        var xobject = Regex.Match(pages[0], "/XObject <</Im1 (\\d+) 0 R>>");
        Assert.True(xobject.Success, pages[0]);
        Assert.Contains($"/XObject <</Im1 {xobject.Groups[1].Value} 0 R>>", pages[2], StringComparison.Ordinal);
        Assert.DoesNotContain("/XObject", pages[1], StringComparison.Ordinal);
        Assert.Equal(1, Count(Latin1(bytes), "/Subtype /Image"));
        Assert.Contains("q\n48 0 0 32 10 800 cm\n/Im1 Do\nQ\n", Latin1(bytes), StringComparison.Ordinal);

        // qpdf --check decodes JPEG data, and this one's scan isn't real, so qpdf parses the file without decoding it.
        Qpdf.CheckStructure(GeneratedFiles.Save(bytes));
    }

    [Fact]
    public void APageThatDrawsASoftMaskHasATransparencyGroup()
    {
        var withAlpha = RasterImage.Read(new TestPngBuilder(4, 4, 6, 8).Pixels([.. Enumerable.Range(0, 64).Select(i => (ushort)(i * 4))]).Build());
        var opaque = RasterImage.Read(new TestPngBuilder(4, 4, 0, 8).Pixels([.. Enumerable.Range(0, 16).Select(i => (ushort)(i * 16))]).Build());
        var bytes = PdfDocumentWriterTests.Write(document =>
        {
            var canvas = new PdfCanvas(document);
            foreach (var image in new[] { withAlpha, opaque, null })
            {
                canvas.BeginPage(PageWidth, PageHeight);
                if (image is not null)
                {
                    canvas.DrawImage(image, 10, 10, 40, 40);
                }

                canvas.EndPage();
            }
        });

        var pages = Regex.Matches(Latin1(bytes), "/Type /Page /Parent [^\n]*").Select(page => page.Value).ToList();
        Assert.Matches("/Resources <</XObject <</Im1 \\d+ 0 R>>>> /Group <</Type /Group /S /Transparency /CS /DeviceRGB>> /Contents ", pages[0]);
        Assert.DoesNotContain("/Group", pages[1], StringComparison.Ordinal);
        Assert.DoesNotContain("/Group", pages[2], StringComparison.Ordinal);
        Qpdf.Check(GeneratedFiles.Save(bytes));
    }

    // A fill under a translucent stroke is painted, then stroked, as two paints, so every viewer blends the stroke over
    // the fill (VG-03). B paints them as one knockout group, which poppler and PDFium draw differently (P2.21 review).
    // With an opaque stroke both give the same pixels, so B stays.
    [Fact]
    public void AFillUnderATranslucentStrokeIsPaintedFirst()
    {
        var path = new VectorPath([
            new PathCommand(PathCommandKind.MoveTo, 0, 0),
            new PathCommand(PathCommandKind.LineTo, 10, 0),
            new PathCommand(PathCommandKind.LineTo, 10, 10),
            new PathCommand(PathCommandKind.Close)]);
        VectorShape Shape(double strokeOpacity) => new(path, Blue, 1, Red, 2, strokeOpacity, [], LineCap.Butt, LineJoin.Miter);

        var translucent = Draw(canvas => canvas.DrawVector(new VectorDrawing(20, 20, 1, [Shape(0.5)]), 10, 10));
        var opaque = Draw(canvas => canvas.DrawVector(new VectorDrawing(20, 20, 1, [Shape(1)]), 10, 10));

        Assert.Contains("h\nf\n0 0 m\n10 0 l\n10 10 l\nh\nS\n", translucent, StringComparison.Ordinal);
        Assert.DoesNotContain("\nB\n", translucent, StringComparison.Ordinal);
        Assert.Contains("h\nB\n", opaque, StringComparison.Ordinal);
    }

    /// <summary>One A4-sized page drawn by <paramref name="draw"/>, as the file's text.</summary>
    private static string Draw(Action<PdfCanvas> draw) => Latin1(PdfDocumentWriterTests.Write(document =>
    {
        var canvas = new PdfCanvas(document);
        canvas.BeginPage(PageWidth, PageHeight);
        draw(canvas);
        canvas.EndPage();
    }));

    private static string Latin1(byte[] file) => Encoding.Latin1.GetString(file);

    private static int Count(string text, string part) => Regex.Count(text, Regex.Escape(part));

    /// <summary>A number as the content stream writes it (P0 D-03).</summary>
    private static string Number(double value)
    {
        Span<byte> buffer = stackalloc byte[32];
        return Encoding.ASCII.GetString(buffer[..PdfNumberFormat.Format(value, buffer)]);
    }
}
