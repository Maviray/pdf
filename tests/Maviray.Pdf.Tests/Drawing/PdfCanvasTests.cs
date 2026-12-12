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

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [Blue]));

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
            canvas.DrawTextLine(layout, 0, 72, 100, [Blue]);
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

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [Blue, Red]));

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

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [Blue]));

        Assert.Equal(2, line.Runs.Count);
        var y = Number(PageHeight - (100 + line.Baseline - 5));
        Assert.Equal(2, Regex.Count(file, "/\\S+ 5 Tf\n1 0 0 1 \\S+ " + Regex.Escape(y) + " Tm\n"));
    }

    [Fact]
    public void ADecorationIsAFilledRectangleInItsSpansColour()
    {
        var layout = Layout(
            new TextSpan("Ab ", new SpanStyle(LayoutTestFont.Font, 10)),
            new TextSpan("cd", new SpanStyle(LayoutTestFont.Font, 10, underline: true)));
        var underline = Assert.Single(layout.Lines[0].Decorations);

        var file = Draw(canvas => canvas.DrawTextLine(layout, 0, 72, 100, [Blue, Red]));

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
                canvas.DrawTextLine(layout, 0, 72, 100, [Blue]);
                canvas.DrawTextLine(layout, 0, 72, 200, [Blue]);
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
