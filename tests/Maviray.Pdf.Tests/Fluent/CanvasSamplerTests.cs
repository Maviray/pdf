using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// The canvas sampler of GT-02: every shape, paint and clip of the canvas (VG-01 to VG-04). Page 1 holds caps, joins and
// dashes; rectangles with and without rounded corners, a clamped radius, ellipses and arcs, one with a negative sweep;
// a closed path and curves; fills and strokes with opacity; clips by an ellipse, nested, and at the canvas's edge; and a
// canvas sized in millimetres. The last canvas doesn't fit below them, and starts page 2 whole. What each row draws, and
// where, is in the P2.23 plan, ruling 6. Pages are A5 with margins of 36.
public sealed class CanvasSamplerTests
{
    private const string Blue = "#3366AA";
    private const string Red = "#CC3333";
    private const string Green = "#33AA66";
    private const string Yellow = "#F2B705";
    private const string Pale = "#EEF2F7";
    private const string White = "#FFFFFF";
    private const string Black = "#000000";

    private const string Group = "/Group <</Type /Group /S /Transparency /CS /DeviceRGB>>";
    private const string ExtGStates =
        "/ExtGState <</GS1 <</Type /ExtGState /ca 0.5 /CA 1>> /GS2 <</Type /ExtGState /ca 1 /CA 0.5>> /GS3 <</Type /ExtGState /ca 0.6 /CA 0.5>>>>";

    // Page 1's rows from here down are below its last item, so nothing may be drawn there.
    private const int BelowPageOne = 552;

    private static readonly Regex PageDictionary = new("/Type /Page /Parent [^\n]*", RegexOptions.CultureInvariant);

    // The points of ruling 7, in poppler's renders at 72 dpi, and the colour each should show, within 2 levels. Each lies
    // at least 2 pt inside its shape or gap. Where shapes with opacity overlap, the colour is computed from theirs.
    private static readonly (int Page, int X, int Y, (double R, double G, double B) Expected, string Where)[] Points =
    [
        (1, 66, 174, Rgb(Blue), "inside a fill"),
        (1, 50, 110, Rgb(Black), "on a dash"),
        (1, 56, 110, Rgb(White), "in a dash gap"),
        (1, 372, 452, Rgb(Green), "on the ellipse, inside the canvas's box"),
        (1, 380, 452, Rgb(White), "on the ellipse, outside the canvas's box"),
        (1, 271, 467, Rgb(Yellow), "on the rectangle, inside the canvas's box"),
        (1, 271, 477, Rgb(White), "on the rectangle, below the canvas's box"),
        (1, 81, 322, Over(Over(Rgb(White), "#FF0000", 0.5), "#00FF00", 0.5), "where two fills with opacity overlap"),
        (1, 81, 342, Over(Over(Over(Rgb(White), "#FF0000", 0.5), "#00FF00", 0.5), "#0000FF", 0.5), "where three fills with opacity overlap"),
        (1, 206, 347, Over(Rgb(Blue), Yellow, 0.5), "where a stroke with opacity crosses an opaque fill"),
        (1, 313, 347, Over(Rgb(White), Green, 0.6), "inside a fill with opacity"),
        (1, 288, 347, Over(Over(Rgb(White), Green, 0.6), Red, 0.5), "where its stroke with opacity lies over it"),
        (1, 191, 527, Rgb(Pale), "55 mm into the millimetre canvas"),
        (1, 210, 527, Rgb(White), "right of the millimetre canvas, past 60 mm"),
        (2, 40, 116, Rgb(Blue), "on the moved canvas's frame"),
        (2, 316, 116, Rgb(Red), "on the moved canvas's disc"),
    ];

    [Fact]
    public void TheCanvasSamplerPassesItsChecks()
    {
        var bytes = Sampler(null).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        Qpdf.Check(path);
        Assert.Equal("2", Poppler.Info(path)["Pages"]);
        Assert.Equal(bytes, Sampler(null).ToBytes());

        // Page 1 paints with opacity, so it lists its graphics states and has a transparency group. Page 2 does neither.
        var pages = PageDictionaries(bytes);
        Assert.Contains(ExtGStates, pages[0], StringComparison.Ordinal);
        Assert.Contains(Group, pages[0], StringComparison.Ordinal);
        Assert.DoesNotContain("/ExtGState", pages[1], StringComparison.Ordinal);
        Assert.DoesNotContain("/Group", pages[1], StringComparison.Ordinal);

        PpmImage[] renders = [Poppler.RenderPage(path, 1, 72), Poppler.RenderPage(path, 2, 72)];
        foreach (var (page, x, y, expected, where) in Points)
        {
            var (r, g, b) = renders[page - 1].GetPixel(x, y);
            Assert.True(
                Math.Abs(r - expected.R) <= 2 && Math.Abs(g - expected.G) <= 2 && Math.Abs(b - expected.B) <= 2,
                string.Create(CultureInfo.InvariantCulture, $"Page {page}, ({x}, {y}), {where}: the pixel is ({r}, {g}, {b}), not ({expected.R:F1}, {expected.G:F1}, {expected.B:F1})."));
        }

        // Nothing of the moved canvas is drawn on page 1.
        var first = renders[0];
        var inked = Enumerable.Range(BelowPageOne, first.Height - BelowPageOne)
            .SelectMany(y => Enumerable.Range(0, first.Width).Select(x => (X: x, Y: y)))
            .FirstOrDefault(point => first.GetPixel(point.X, point.Y) != (255, 255, 255), (X: -1, Y: -1));
        Assert.True(inked.X < 0, $"Page 1 has ink at {inked}, below its last item.");

        // Its renders against the approved ones (VR-01).
        Renders.Check(path, "canvas-sampler", Renderer.Poppler, Renderer.Pdfium);
    }

    [Fact]
    public void TheCanvasSamplerWithObjectStreamsPassesItsChecks()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler(null).ToBytes(), "-without.pdf");
        var packed = Sampler(null, objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium]);
        Assert.Equal(packed, Sampler(null, objectStreams: true).ToBytes());
    }

    // Apart from the other checks, so that a machine without veraPDF skips only this one.
    [Fact]
    public void ItsPdfA2bCopyPassesVeraPdf()
    {
        var bytes = Sampler(PdfConformance.PdfA2b).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        var pages = PageDictionaries(bytes);
        Assert.Contains(Group, pages[0], StringComparison.Ordinal);
        Assert.Equal(2, pages.Count);
        Assert.DoesNotContain("/Group", pages[1], StringComparison.Ordinal);
        VeraPdf.Check(path, "2b");
    }

    [Fact]
    public void ItsPdfA2bCopyWithObjectStreamsPassesVeraPdf()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler(PdfConformance.PdfA2b).ToBytes(), "-without.pdf");
        var packed = Sampler(PdfConformance.PdfA2b, objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium], "2b");
        Assert.Equal(packed, Sampler(PdfConformance.PdfA2b, objectStreams: true).ToBytes());
    }

    private static List<string> PageDictionaries(byte[] pdf) =>
        [.. PageDictionary.Matches(Encoding.Latin1.GetString(pdf)).Select(page => page.Value)];

    private static (double R, double G, double B) Rgb(string hex)
    {
        var value = int.Parse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return ((value >> 16) & 0xFF, (value >> 8) & 0xFF, value & 0xFF);
    }

    /// <summary><paramref name="hex"/> painted at <paramref name="opacity"/> over <paramref name="back"/>.</summary>
    private static (double R, double G, double B) Over((double R, double G, double B) back, string hex, double opacity)
    {
        var color = Rgb(hex);
        return (
            back.R + (opacity * (color.R - back.R)),
            back.G + (opacity * (color.G - back.G)),
            back.B + (opacity * (color.B - back.B)));
    }

    /// <summary>The sampler, in PDF/A when <paramref name="conformance"/> is given.</summary>
    private static Document Sampler(PdfConformance? conformance, bool objectStreams = false) => Document.Create(document =>
    {
        document.Settings(settings =>
        {
            settings.Fonts(new FontRegistry().RegisterNotoSans()).Deterministic().ObjectStreams(objectStreams);
            if (conformance is { } level)
            {
                settings.Conformance(level);
            }
        });
        document.Page(page =>
        {
            page.Size(PageSize.A5);
            page.Margin(36);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10).LineHeight(1.2));
            page.Content().Column(column =>
            {
                column.Spacing(4);
                column.Item().Text("Lines: caps, joins and dashes").Bold();
                column.Item().Canvas(340, 80, Lines);
                column.Item().Text("Shapes: rectangles, ellipses and arcs").Bold();
                column.Item().Canvas(340, 70, Shapes);
                column.Item().Text("Paths: closed, and with curves").Bold();
                column.Item().Canvas(340, 50, Paths);
                column.Item().Text("Opacity: overlapping fills and strokes").Bold();
                column.Item().Canvas(340, 70, Opacity);
                column.Item().Text("Clipping: by an ellipse, nested, and at the canvas's edge").Bold();
                column.Item().Canvas(340, 70, Clipping);
                column.Item().Text("A canvas of 60 × 15 mm").Bold();
                column.Item().Canvas(60, 15, Unit.Millimetre, Ruler);
                column.Item().Text("The next canvas is taller than the rest of this page, so it starts page 2.").Bold();
                column.Item().Canvas(340, 160, Frame);
            });
        });
    });

    // Caps against red guides at the lines' ends, joins on a polyline, and three dash patterns.
    private static void Lines(CanvasBuilder canvas)
    {
        canvas.Line(20, 10, 100, 10).Stroke(Color.Black, 8).Cap(LineCap.Butt);
        canvas.Line(20, 24, 100, 24).Stroke(Color.Black, 8).Cap(LineCap.Round);
        canvas.Line(20, 38, 100, 38).Stroke(Color.Black, 8).Cap(LineCap.Square);
        canvas.Line(20, 2, 20, 46).Stroke(Color.FromHex(Red), 0.5);
        canvas.Line(100, 2, 100, 46).Stroke(Color.FromHex(Red), 0.5);
        foreach (var (x, join) in new[] { (130.0, LineJoin.Miter), (200.0, LineJoin.Round), (270.0, LineJoin.Bevel) })
        {
            canvas.Path(path => path.MoveTo(x, 46).LineTo(x + 30, 6).LineTo(x + 60, 46)).Stroke(Color.FromHex(Blue), 8).Join(join);
        }

        canvas.Line(10, 58, 330, 58).Stroke(Color.Black, 2).Dash(8, 4);
        canvas.Line(10, 67, 330, 67).Stroke(Color.Black, 3).Dash(0, 6).Cap(LineCap.Round);
        canvas.Line(10, 76, 330, 76).Stroke(Color.FromHex(Blue), 2).Dash(12, 3, 3, 3);
    }

    // Rectangles, a radius clamped to half the shorter side, ellipses, and arcs of 90°, 180°, 270° and −135°.
    private static void Shapes(CanvasBuilder canvas)
    {
        canvas.Rectangle(0, 5, 60, 35).Fill(Color.FromHex(Blue));
        canvas.Rectangle(70, 5, 60, 35, cornerRadius: 10).Fill(Color.FromHex(Pale)).Stroke(Color.FromHex(Blue), 2);
        canvas.Rectangle(140, 5, 16, 60, cornerRadius: 30).Fill(Color.FromHex(Red));
        canvas.Ellipse(166, 5, 35, 35).Fill(Color.FromHex(Green));
        canvas.Ellipse(166, 45, 60, 22).Stroke(Color.Black, 1.5);
        canvas.Path(path => path.Arc(250, 22, 15, 15, 0, 90)).Stroke(Color.Black, 2);
        canvas.Path(path => path.Arc(295, 22, 15, 15, 180, 180)).Stroke(Color.Black, 2);
        canvas.Path(path => path.Arc(250, 52, 13, 13, 0, 270)).Stroke(Color.FromHex(Blue), 2);
        canvas.Path(path => path.MoveTo(300, 52).Arc(300, 52, 13, 13, 0, -135).Close()).Fill(Color.FromHex(Yellow)).Stroke(Color.Black, 1);
    }

    // A closed star of straight lines, an open curve, and a closed shape of curves.
    private static void Paths(CanvasBuilder canvas)
    {
        canvas.Path(path =>
        {
            for (var i = 0; i < 10; i++)
            {
                var angle = (-90 + (i * 36)) * Math.PI / 180;
                var radius = i % 2 == 0 ? 24 : 10;
                var (x, y) = (40 + (radius * Math.Cos(angle)), 26 + (radius * Math.Sin(angle)));
                if (i == 0)
                {
                    path.MoveTo(x, y);
                }
                else
                {
                    path.LineTo(x, y);
                }
            }

            path.Close();
        }).Fill(Color.FromHex(Yellow)).Stroke(Color.Black, 1).Join(LineJoin.Round);
        canvas.Path(path => path.MoveTo(100, 42).CurveTo(130, -5, 170, 55, 200, 8)).Stroke(Color.FromHex(Blue), 3).Cap(LineCap.Round);
        canvas.Path(path => path.MoveTo(270, 47).CurveTo(220, 26, 247, -3, 270, 14).CurveTo(293, -3, 320, 26, 270, 47).Close()).Fill(Color.FromHex(Red));
    }

    // Three fills at 0.5 that overlap, a stroke at 0.5 across an opaque fill, and a fill at 0.6 under its stroke at 0.5.
    private static void Opacity(CanvasBuilder canvas)
    {
        canvas.Ellipse(10, 0, 44, 44).Fill(Color.FromHex("#FF0000"), 0.5);
        canvas.Ellipse(36, 0, 44, 44).Fill(Color.FromHex("#00FF00"), 0.5);
        canvas.Ellipse(23, 24, 44, 44).Fill(Color.FromHex("#0000FF"), 0.5);
        canvas.Rectangle(130, 8, 80, 54).Fill(Color.FromHex(Blue));
        canvas.Line(120, 35, 220, 35).Stroke(Color.FromHex(Yellow), 14, 0.5);
        canvas.Rectangle(250, 8, 54, 54).Fill(Color.FromHex(Green), 0.6).Stroke(Color.FromHex(Red), 10, 0.5);
    }

    // Stripes clipped by an ellipse, a rectangle clipped by an ellipse and a narrower rectangle, and two shapes that run
    // past the canvas's bottom and right edges.
    private static void Clipping(CanvasBuilder canvas)
    {
        canvas.Clip(path => path.Ellipse(0, 5, 90, 60), inside =>
        {
            for (var x = 0; x < 90; x += 10)
            {
                inside.Rectangle(x, 0, 5, 70).Fill(Color.FromHex(Blue));
            }
        });
        canvas.Clip(
            path => path.Ellipse(110, 5, 60, 60),
            outer => outer.Clip(path => path.Rectangle(125, 0, 30, 70), inner => inner.Rectangle(100, 0, 100, 70).Fill(Color.FromHex(Red))));
        canvas.Rectangle(210, 45, 50, 40).Fill(Color.FromHex(Yellow));
        canvas.Ellipse(290, 15, 80, 70).Fill(Color.FromHex(Green));
    }

    // In millimetres: a pale band, a frame, and a tick every 10 mm.
    private static void Ruler(CanvasBuilder canvas)
    {
        canvas.Rectangle(0, 10, 60, 5).Fill(Color.FromHex(Pale));
        canvas.Rectangle(0.15, 0.15, 59.7, 14.7).Stroke(Color.Black, 0.3);
        for (var x = 10; x < 60; x += 10)
        {
            canvas.Line(x, 0, x, 5).Stroke(Color.Black, 0.3);
        }
    }

    // The canvas that moves to page 2: a frame, a dashed inner frame, and a disc.
    private static void Frame(CanvasBuilder canvas)
    {
        canvas.Rectangle(4, 4, 332, 152, cornerRadius: 8).Stroke(Color.FromHex(Blue), 3);
        canvas.Rectangle(12, 12, 316, 136, cornerRadius: 4).Stroke(Color.FromHex(Blue), 1).Dash(4, 2);
        canvas.Ellipse(240, 40, 80, 80).Fill(Color.FromHex(Red)).Stroke(Color.FromHex(Yellow), 4);
    }
}
