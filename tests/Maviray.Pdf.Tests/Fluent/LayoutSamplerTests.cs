using System.Globalization;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;
using Box = (double Left, double Bottom, double Right, double Top);

namespace Maviray.Pdf.Tests.Fluent;

// The 0.10.0 layout sampler (P3 transformations and layouts spec, RG-02; P3.23 plan, rulings 1 and 2): transformations,
// rounded corners and shadows, page layers, pages as tall as their content, columns and wraps, in PDF/A-2b. Each check
// reads the file twice: once for what the library wrote, such as a matrix, a quad or a page size, and once for an upright
// shape that marks the same box, such as a fill or a frame. Points are PDF's, y up, but in poppler's word boxes, which are
// from the page's top left.
public sealed class LayoutSamplerTests
{
    // The spec's tolerances: 0.001 for a matrix and 0.5 pt for a place.
    private const double MatrixTolerance = 0.001;
    private const double PlaceTolerance = 0.5;

    private const double Margin = 36;
    private const string TintFill = "#DCE9F5";
    private const string RoseFill = "#F6DADA";
    private const string GreyFill = "#9CA3AF";
    private const string AccentFill = "#1F4E79";
    private const string WhiteFill = "#FFFFFF";
    private const string BlackFill = "#000000";

    // A line of the default style, Noto Sans at 10 pt: 1.362 em, its ascent and descent, 1,069 and 293 units of 1,000.
    private const double LineHeight = 13.62;

    // The default style's full stop: 268 units of 1,000.
    private const double FullStop = 2.68;

    private const string ShrunkText =
        "This text is too long for its box, so it is drawn smaller, at the largest scale at which all of it fits. " +
        "The scale is found by bisection, in steps of 1/1024, so the same text gets the same scale on every platform. " +
        "Nothing is cut: every word of these three sentences is drawn inside the box.";

    private static readonly double PageWidth = PageSize.A5.Width;
    private static readonly double PageHeight = PageSize.A5.Height;
    private static readonly double ContentWidth = PageWidth - (2 * Margin);
    private static readonly double ContentTop = PageHeight - Margin;

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();
    private static readonly Color Ink = Color.FromHex("#1F2937");
    private static readonly Color Accent = Color.FromHex(AccentFill);
    private static readonly Color Tint = Color.FromHex(TintFill);
    private static readonly Color Rose = Color.FromHex(RoseFill);
    private static readonly Color Grey = Color.FromHex(GreyFill);
    private static readonly Color Mark = Color.FromHex("#F7EEEE");
    private static readonly Color Black = Color.FromHex(BlackFill);
    private static readonly Color White = Color.FromHex(WhiteFill);

    private static readonly Regex Footer = new(@"^Layout sampler, page \d+$", RegexOptions.CultureInvariant);
    private static readonly Regex WatermarkLetter = new("^[A-Z]$", RegexOptions.CultureInvariant);

    private static readonly string[] Tags =
    [
        "invoice", "receipt", "certificate", "label", "report", "catalogue", "A5", "PDF/A-2b", "columns", "wrap",
        "shadow", "rounded", "rotated", "scaled", "mirrored", "layers", "watermark", "auto height",
    ];

    [Fact]
    public void TheLayoutSamplerPassesItsChecks()
    {
        var diagnostics = new List<Diagnostic>();
        var bytes = Sampler(diagnostics).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        // 1. The file.
        Qpdf.Check(path);
        VeraPdf.Check(path, "2b");
        Assert.Equal(12, Poppler.MediaBoxes(path).Count);
        Assert.Empty(diagnostics);
        Assert.Equal(bytes, Sampler([]).ToBytes());

        var matrices = Enumerable.Range(1, 12).Select(page => PdfContent.Matrices(PdfContent.Page(path, page))).ToList();
        var page1 = Pdfium.Objects(path, 1);
        var frame = CheckMatrices(path, matrices, page1);
        CheckRotatedLink(path, page1, frame);
        CheckNavigation(path, page1);
        CheckLayers(path);
        CheckReceiptPages(path);
        CheckColumns(path);
        CheckWraps(path);
        CheckShadows(path, [.. matrices[3].Where(matrix => matrix.PaintsImage)]);

        // 10. The renders, last.
        Renders.Check(path, "layout-sampler", Renderer.Poppler, Renderer.Pdfium);
    }

    [Fact]
    public void TheLayoutSamplerWithObjectStreamsPassesItsChecks()
    {
        var plainPath = GeneratedFiles.SaveAs(Sampler([]).ToBytes(), "-without.pdf");
        var packed = Sampler([], objectStreams: true).ToBytes();

        ObjectStreamsCheck.Check(plainPath, packed, [Renderer.Poppler, Renderer.Pdfium], "2b");
        Assert.Equal(packed, Sampler([], objectStreams: true).ToBytes());
    }

    // 2. Each page's transforms, those that paint no image, in content order, each its formula's for a box read from
    // PDFium's upright fills, and the images placed on pages 2 and 4. Page 1's fills, in content order, are: of Tint, the
    // turned block's and the two flips'; of Rose, the turned heading's, the moved box's and the shrink's; and two grey
    // frames of four bands each, the block's and the moved box's. Returns the block's frame, for check 3.
    private static Box CheckMatrices(string path, List<IReadOnlyList<PdfMatrix>> matrices, IReadOnlyList<PdfPageObject> page1)
    {
        List<PdfMatrix> Transforms(int page) => [.. matrices[page - 1].Where(matrix => !matrix.PaintsImage)];
        var watermark = TurnedLeft(35, PageWidth / 2, PageHeight / 2);

        var tints = Fills(page1, TintFill);
        var roses = Fills(page1, RoseFill);
        var greys = Fills(page1, GreyFill);
        Assert.Equal(3, tints.Count);
        Assert.Equal(3, roses.Count);
        Assert.Equal(8, greys.Count);
        var frame = Union(greys.Take(4));
        var transforms = Transforms(1);
        Assert.Equal(6, transforms.Count);
        AssertMatrix(TurnedLeft(12, (frame.Left + frame.Right) / 2, (frame.Bottom + frame.Top) / 2), transforms[0]);
        AssertMatrix(new(-1, 0, 0, 1, tints[1].Left + tints[1].Right, 0, false), transforms[1]);
        AssertMatrix(new(1, 0, 0, -1, 0, tints[2].Bottom + tints[2].Top, false), transforms[2]);
        AssertMatrix(new(1, 0, 0, 1, 10, -8, false), transforms[3]);
        var moved = Union(greys.Skip(4));
        AssertBox((moved.Left + 0.5 + 10, moved.Bottom + 0.5 - 8, moved.Right - 0.5 + 10, moved.Top - 0.5 - 8), roses[1]);

        // The shrink: a scale of k/1024, for a whole k below 1024, about the top left of its box, 60 pt tall.
        var shrink = roses[2];
        Assert.Equal(60, shrink.Top - shrink.Bottom, PlaceTolerance);
        var steps = Math.Round(transforms[4].A * 1024);
        Assert.InRange(Math.Abs((transforms[4].A * 1024) - steps), 0.0, 0.06);
        Assert.InRange(steps, 1.0, 1023.0);
        var scale = steps / 1024;
        AssertMatrix(new(scale, 0, 0, scale, shrink.Left * (1 - scale), shrink.Top * (1 - scale), false), transforms[4]);
        AssertMatrix(watermark, transforms[5]);
        CheckShrunkText(path, shrink, steps);

        // Page 2: the three turned headings' cells, 64 tall and 30, 40 and 30 wide, and the scaled table's header, whose
        // first fill follows the first table's five.
        var tints2 = Fills(Pdfium.Objects(path, 2), TintFill);
        Assert.Equal(8, tints2.Count);
        var turned = tints2.Where(fill => Math.Abs(fill.Top - fill.Bottom - 64) <= PlaceTolerance && fill.Right - fill.Left < 50).ToList();
        Assert.Equal([30.0, 40.0, 30.0], turned.Select(fill => Math.Round(fill.Right - fill.Left)));
        transforms = Transforms(2);
        Assert.Equal(5, transforms.Count);
        for (var i = 0; i < 3; i++)
        {
            var (x0, top) = (turned[i].Left, turned[i].Top);
            AssertMatrix(new(0, 1, -1, 0, x0 + top, top - 64 - x0, false), transforms[i]);
        }

        AssertMatrix(Scaled(tints2[5]), transforms[3]);
        AssertMatrix(watermark, transforms[4]);

        // Page 3: the scaled table's header again, at the top of the page.
        transforms = Transforms(3);
        Assert.Equal(2, transforms.Count);
        AssertMatrix(Scaled(Fills(Pdfium.Objects(path, 3), TintFill)[0]), transforms[0]);
        AssertMatrix(watermark, transforms[1]);

        for (var page = 4; page <= 9; page++)
        {
            AssertMatrix(watermark, Assert.Single(Transforms(page)));
        }

        for (var page = 10; page <= 12; page++)
        {
            Assert.Empty(matrices[page - 1]);
        }

        // The images: on page 2, the aspect box, 120 wide and 1.5 times as wide as tall, at the top of the page; on page 4,
        // the photo and the four blurred shadows (check 9); none elsewhere.
        var height = 120 / 1.5;
        AssertMatrix(new(120, 0, 0, height, Margin, ContentTop - height, true), Assert.Single(matrices[1], matrix => matrix.PaintsImage));
        Assert.Equal(5, matrices[3].Count(matrix => matrix.PaintsImage));
        Assert.All(matrices.Where((_, i) => i != 1 && i != 3), page => Assert.DoesNotContain(page, matrix => matrix.PaintsImage));
        return frame;
    }

    // The shrunk text: page 1's raw text holds its words in order between the labels, and the poppler words that overlap
    // its box are its words, each inside. poppler reads the turned watermark as words of one letter; the text has none.
    // The scale is the largest that fits (TR-05): the text's lines and its padding of 4 above and below fit the box's
    // 60 pt at steps / 1024, and not at one step more. A larger scale leaves less width, so it never needs fewer lines.
    private static void CheckShrunkText(string path, PdfPageObject box, double steps)
    {
        var words = Words(ShrunkText);
        Assert.Equal(words, Between(Words(Poppler.ExtractRawText(path, 1)), "Shrunk to fit a box 60 pt high", "An image in a box of 3:2"));
        var inBox = Poppler.Words(path, 1).Where(word => word.Text.Length > 1 && Overlaps(word, (box.Left, box.Bottom, box.Right, box.Top))).ToList();
        Assert.Equal(words, inBox.Select(word => word.Text));
        Assert.All(inBox, word =>
        {
            Assert.InRange(word.XMin, box.Left - PlaceTolerance, box.Right + PlaceTolerance);
            Assert.InRange(word.XMax, box.Left - PlaceTolerance, box.Right + PlaceTolerance);
            Assert.InRange(PageHeight - word.YMin, box.Bottom - PlaceTolerance, box.Top + PlaceTolerance);
            Assert.InRange(PageHeight - word.YMax, box.Bottom - PlaceTolerance, box.Top + PlaceTolerance);
        });

        var baselines = inBox.Select(word => word.YMax).Order().ToList();
        var lines = 1 + baselines.Zip(baselines.Skip(1)).Count(pair => pair.Second - pair.First > PlaceTolerance);
        var content = (lines * LineHeight) + 8;
        Assert.InRange(content * steps / 1024, 0.0, 60 + MatrixTolerance);
        Assert.True(content * (steps + 1) / 1024 > 60, $"{lines} lines fit at {steps + 1}/1024 too.");
    }

    // 3. The rotated link: its /QuadPoints, turned back by the inverse of the block's rotation, are an upright rectangle
    // whose left is the frame's plus the frame's border, the block's and its padding, and whose height is a 10 pt line and
    // the link's padding of 4. Its /Rect is the quad's bounding box, and so are PDFium's bounds of its Accent fill.
    private static void CheckRotatedLink(string path, IReadOnlyList<PdfPageObject> page1, Box frame)
    {
        var link = Assert.Single(PdfNavigation.Links(path), link => link.Uri == "https://example.com/rotated");
        Assert.Equal(1, link.Page);
        var quad = link.QuadPoints;
        Assert.NotNull(quad);
        Assert.Equal(8, quad.Count);
        var back = TurnedLeft(-12, (frame.Left + frame.Right) / 2, (frame.Bottom + frame.Top) / 2);
        var corners = Enumerable.Range(0, 4).Select(i => Apply(back, quad[2 * i], quad[(2 * i) + 1])).ToList();
        var xs = corners.Select(corner => corner.X).Order().ToList();
        var ys = corners.Select(corner => corner.Y).Order().ToList();
        Assert.Equal(xs[0], xs[1], 0.01);
        Assert.Equal(xs[2], xs[3], 0.01);
        Assert.Equal(ys[0], ys[1], 0.01);
        Assert.Equal(ys[2], ys[3], 0.01);
        Assert.Equal(frame.Left + 0.5 + 1 + 10, xs[0], PlaceTolerance);
        Assert.Equal(LineHeight + 8, ys[3] - ys[0], PlaceTolerance);

        var quadXs = Enumerable.Range(0, 4).Select(i => quad[2 * i]).ToList();
        var quadYs = Enumerable.Range(0, 4).Select(i => quad[(2 * i) + 1]).ToList();
        Assert.Equal(quadXs.Min(), link.Left, MatrixTolerance);
        Assert.Equal(quadYs.Min(), link.Bottom, MatrixTolerance);
        Assert.Equal(quadXs.Max(), link.Right, MatrixTolerance);
        Assert.Equal(quadYs.Max(), link.Top, MatrixTolerance);
        Assert.Single(Fills(page1, AccentFill), fill =>
            Math.Abs(fill.Left - link.Left) <= PlaceTolerance && Math.Abs(fill.Bottom - link.Bottom) <= PlaceTolerance &&
            Math.Abs(fill.Right - link.Right) <= PlaceTolerance && Math.Abs(fill.Top - link.Top) <= PlaceTolerance);
    }

    // 4. The outline, and where its bookmarks and the section lead: each to the top of its Rose fill, the turned heading's
    // the highest of its corners. The link to the section, on page 6, covers its page number and not the full stop after it:
    // poppler reads the two as one word, which the link starts at and ends a full stop's width before the end of, and the
    // watermark as words of one capital letter, two of which cross the link.
    private static void CheckNavigation(string path, IReadOnlyList<PdfPageObject> page1)
    {
        var outline = PdfNavigation.Outline(path);
        Assert.Equal(
            new (string, int, int)[]
            {
                ("Transformations", 0, 1), ("A rotated block", 1, 1), ("Rounded corners and shadows", 0, 4),
                ("Columns and wraps", 0, 4), ("The heading in a column", 1, 5),
            },
            outline.Select(item => (item.Title, item.Depth, item.Page)));
        Assert.Equal(Fills(page1, RoseFill)[0].Top, outline[1].Top, PlaceTolerance);

        var roses = Fills(Pdfium.Objects(path, 5), RoseFill);
        Assert.Equal(2, roses.Count);
        Assert.Equal(roses[0].Top, outline[4].Top, PlaceTolerance);
        var section = Assert.Single(PdfNavigation.Destinations(path), destination => destination.Name == "in-columns");
        Assert.Equal(5, section.Page);
        Assert.Equal(roses[1].Top, section.Top, PlaceTolerance);

        var link = Assert.Single(PdfNavigation.Links(path), link => link.Dest == "in-columns");
        Assert.Equal(6, link.Page);
        var number = Assert.Single(Poppler.Words(path, 6), word =>
            !WatermarkLetter.IsMatch(word.Text) && Overlaps(word, (link.Left, link.Bottom, link.Right, link.Top)));
        Assert.Equal("5.", number.Text);
        Assert.Equal(link.Left, number.XMin, PlaceTolerance);
        Assert.Equal(number.XMax - FullStop, link.Right, PlaceTolerance);
    }

    // 5. The page layers, on the nine A5 pages: the background's top band first, in the margins, and the watermark's text
    // last, over the page's centre.
    private static void CheckLayers(string path)
    {
        for (var page = 1; page <= 9; page++)
        {
            var objects = Pdfium.Objects(path, page);
            Assert.Equal(("path", AccentFill), (objects[0].Kind, objects[0].Fill));
            AssertBox((14, PageHeight - 14 - 0.75, PageWidth - 14, PageHeight - 14), objects[0]);
            Assert.Equal("text", objects[^1].Kind);
            Assert.InRange(PageWidth / 2, objects[^1].Left, objects[^1].Right);
            Assert.InRange(PageHeight / 2, objects[^1].Bottom, objects[^1].Top);
        }
    }

    // 6. The receipt pages: 80 mm wide and as tall as their content, its title of 20, its lines of 16 and its total of 18,
    // with margins of 14, none above the maximum of 360; the lowest path on each rests on the bottom margin. pdfinfo gives
    // a page's size to 0.01.
    private static void CheckReceiptPages(string path)
    {
        const double SizeTolerance = 0.01;
        var sizes = Poppler.MediaBoxes(path);
        Assert.All(sizes.Take(9), size =>
        {
            Assert.Equal(PageWidth, size.Width, SizeTolerance);
            Assert.Equal(PageHeight, size.Height, SizeTolerance);
        });
        double[] heights = [14 + 20 + (16 * 6) + 18 + 14, 14 + 20 + (16 * 19) + 14, 14 + (16 * 11) + 18 + 14];
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(226.7717, sizes[9 + i].Width, SizeTolerance);
            Assert.Equal(heights[i], sizes[9 + i].Height, SizeTolerance);
            Assert.InRange(sizes[9 + i].Height, 0.0, 360.0);
            Assert.Equal(14, Pdfium.Objects(path, 10 + i).Where(item => item.Kind == "path").Min(item => item.Bottom), PlaceTolerance);
        }
    }

    // 7. The columns: their text copies out in order, from poppler's raw text and from PDFium's, without each page's
    // footer and the watermark; and each line starts at its column's left edge, every column holding starts. The label
    // after the three columns starts page 8.
    private static void CheckColumns(string path)
    {
        List<string> CopyOut(Func<int, string> text, params string[] watermark) => [.. Enumerable.Range(4, 5)
            .SelectMany(page => text(page).Split('\n'))
            .Select(line => line.Trim('\r', '\f', ' '))
            .Where(line => !watermark.Contains(line) && !Footer.IsMatch(line))
            .SelectMany(Words)];

        foreach (var words in new[] { CopyOut(page => Poppler.ExtractRawText(path, page), "SAM", "PLE"), CopyOut(page => Pdfium.Text(path, page), "SAMPLE") })
        {
            Assert.Equal(TwoColumnWords(), Between(words, "Two columns, over a page break", "The section in the two columns is on page"));
            Assert.Equal(ThreeColumnWords(), Between(words, "Three columns, over a page break", "Tags in a wrap"));
        }

        double[] two = [Margin, Margin + ((ContentWidth - 14) / 2) + 14];
        double[] three = [Margin, Margin + ((ContentWidth - 20) / 3) + 10, Margin + (2 * (((ContentWidth - 20) / 3) + 10))];
        var page4 = Body(path, 4);
        var page6 = Body(path, 6);
        var label4 = Line(page4, "Two columns, over a page break");
        var link6 = Line(page6, "The section in the two columns is on page");
        var label6 = Line(page6, "Three columns, over a page break");
        AssertLineStarts(page4.Where(word => word.YMin >= label4.YMax - PlaceTolerance), two, [0, 1]);
        AssertLineStarts(Body(path, 5), two, [0, 1]);
        AssertLineStarts(page6.Where(word => word.YMax <= link6.YMin + PlaceTolerance), two, [0]);
        AssertLineStarts(page6.Where(word => word.YMin >= label6.YMax - PlaceTolerance), three, [0, 1, 2]);
        AssertLineStarts(Body(path, 7), three, [0, 1]);
    }

    // A word starts a line when no word on its baseline ends less than 6 pt to its left; each start is a column's left,
    // and the columns that hold starts are those given.
    private static void AssertLineStarts(IEnumerable<PdfWord> stretch, double[] lefts, int[] columns)
    {
        var words = stretch.ToList();
        var starts = words.Where(word => !words.Any(other =>
            !ReferenceEquals(other, word) && Math.Abs(other.YMax - word.YMax) <= PlaceTolerance &&
            other.XMin < word.XMin && word.XMin - other.XMax < 6)).ToList();
        var found = starts.Select(start =>
        {
            var column = Array.FindIndex(lefts, left => Math.Abs(left - start.XMin) <= PlaceTolerance);
            Assert.True(column >= 0, $"The line starting \"{start.Text}\" at {start.XMin.ToString(CultureInfo.InvariantCulture)} doesn't start at a column's left.");
            return column;
        }).Distinct().Order();
        Assert.Equal(columns, found);
    }

    // The words of a page above its footer's line, without the watermark's letters.
    private static List<PdfWord> Body(string path, int page)
    {
        var words = Poppler.Words(path, page).Where(word => !WatermarkLetter.IsMatch(word.Text)).ToList();
        var footer = Line(words, "Layout sampler, page");
        return [.. words.Where(word => word.YMax <= footer.YMin + PlaceTolerance)];
    }

    // The first word of the last run of words that reads the phrase.
    private static PdfWord Line(List<PdfWord> words, string phrase)
    {
        var texts = words.Select(word => word.Text).ToList();
        var index = -1;
        for (var found = IndexOf(texts, phrase, 0); found >= 0; found = IndexOf(texts, phrase, found + 1))
        {
            index = found;
        }

        Assert.True(index >= 0, $"The page's words don't read \"{phrase}\".");
        return words[index];
    }

    // 8. The wrapped tags: PDFium's Tint fills on pages 8 and 9, in content order, 18 for each alignment and the 54 of the
    // sized wrap, each where FL-02 puts it from the items' widths and heights.
    private static void CheckWraps(string path)
    {
        var items = new[] { 8, 9 }.SelectMany(page => Fills(Pdfium.Objects(path, page), TintFill).Select(fill => (Page: page, Fill: fill))).ToList();
        Assert.Equal(126, items.Count);
        var lines = new List<(int Page, int Items)>();
        for (var wrap = 0; wrap < 4; wrap++)
        {
            lines.AddRange(PlaceWrap(items.GetRange(18 * wrap, 18), wrap, 5, middle: false));
        }

        lines.AddRange(PlaceWrap(items.GetRange(72, 54), 0, 6, middle: true));
        (int, int)[] aligned = [(8, 7), (8, 7), (8, 4)];
        (int, int)[] sized = [(8, 6), (8, 6), (8, 5), (9, 6), (9, 6), (9, 6), (9, 6), (9, 6), (9, 6), (9, 1)];
        Assert.Equal([.. aligned, .. aligned, .. aligned, .. aligned, .. sized], lines);
    }

    // Places a wrap's items by FL-02: a line takes items while their widths and the spacings of 6 between them fit the
    // content width; it starts at the left, the centre or the right of its spare width, by its alignment (0 to 2), or,
    // justified (3), spreads its spare width over its spacings but on the wrap's last line. The first line's top is its
    // tallest item's; each later line's is the spacing below the line above, or the top of the content on a new page. An
    // item stands at its line's top, or centred in its line's height. Returns each line's page and number of items.
    private static List<(int Page, int Items)> PlaceWrap(List<(int Page, PdfPageObject Fill)> items, int alignment, double vertical, bool middle)
    {
        static double Width(PdfPageObject fill) => fill.Right - fill.Left;
        static double Height(PdfPageObject fill) => fill.Top - fill.Bottom;
        var lines = new List<(int Page, int Items)>();
        var below = 0.0;
        for (var start = 0; start < items.Count;)
        {
            var count = 1;
            var width = Width(items[start].Fill);
            while (start + count < items.Count && width + 6 + Width(items[start + count].Fill) <= ContentWidth + 0.001)
            {
                width += 6 + Width(items[start + count].Fill);
                count++;
            }

            var line = items.GetRange(start, count);
            var page = line[0].Page;
            Assert.All(line, item => Assert.Equal(page, item.Page));
            var height = line.Max(item => Height(item.Fill));
            var top = lines.Count == 0 ? line.Max(item => item.Fill.Top) : page != lines[^1].Page ? ContentTop : below - vertical;
            below = top - height;
            var spare = ContentWidth - width;
            var x = Margin + alignment switch { 1 => spare / 2, 2 => spare, _ => 0 };
            var extra = alignment == 3 && start + count < items.Count && count > 1 ? spare / (count - 1) : 0;
            foreach (var (_, fill) in line)
            {
                Assert.Equal(x, fill.Left, PlaceTolerance);
                Assert.Equal(middle ? top - (height / 2) : top, middle ? (fill.Top + fill.Bottom) / 2 : fill.Top, PlaceTolerance);
                x += Width(fill) + 6 + extra;
            }

            lines.Add((page, count));
            start += count;
        }

        return lines;
    }

    // 9. The shadows, on page 4. A card is a third of the row less its spacings of 18 by 60, its box its White fill grown
    // by its border of 0.75, but the third's, which has none. Blur 0 draws a path, no image; a blurred shadow draws its
    // mask, at 288 ppi, sized by its blur and spread and placed by its offsets; masks with the same pixels are written once.
    // The photo in its rounded corners is page 2's image.
    private static void CheckShadows(string path, List<PdfMatrix> placements)
    {
        var objects = Pdfium.Objects(path, 4);
        var whites = Fills(objects, WhiteFill);
        Assert.Equal(5, whites.Count);
        var border = whites.Select((_, i) => i == 2 ? 0 : 0.75).ToList();
        List<Box> cards = [.. whites.Select((fill, i) => (fill.Left - border[i], fill.Bottom - border[i], fill.Right + border[i], fill.Top + border[i]))];
        var cardWidth = (ContentWidth - (2 * 18)) / 3;
        Assert.All(cards, card =>
        {
            Assert.Equal(cardWidth, card.Right - card.Left, PlaceTolerance);
            Assert.Equal(60, card.Top - card.Bottom, PlaceTolerance);
        });

        var hard = Assert.Single(objects, item => item.Kind == "path" && item.Fill == BlackFill);
        Assert.Equal(77, hard.FillAlpha);
        AssertBox((cards[0].Left + 4, cards[0].Bottom - 4, cards[0].Right + 4, cards[0].Top - 4), hard);

        (Box Card, double Blur, double OffsetX, double OffsetY, double Spread)[] shadows =
        [
            (cards[1], 8, 0, 3, 0), (cards[2], 10, 0, 0, 3), (cards[3], 14, 2, 6, 0), (cards[4], 8, 0, 3, 0),
        ];
        var masks = Poppler.ListImages(path).Where(image => image.Page == 4 && image.Type == "smask").ToList();
        Assert.Equal(4, masks.Count);
        Assert.Equal(5, placements.Count);
        for (var i = 0; i < 4; i++)
        {
            var (card, blur, offsetX, offsetY, spread) = shadows[i];
            var pixelWidth = (int)Math.Ceiling((cardWidth + (2 * spread) + (3 * blur)) * 4);
            var pixelHeight = (int)Math.Ceiling((60 + (2 * spread) + (3 * blur)) * 4);
            Assert.Equal((pixelWidth, pixelHeight, 288, 288), (masks[i].Width, masks[i].Height, masks[i].XPpi, masks[i].YPpi));
            var left = card.Left + offsetX - spread - (1.5 * blur);
            var bottom = card.Top - offsetY + spread + (1.5 * blur) - (pixelHeight / 4.0);
            AssertMatrix(new(pixelWidth / 4.0, 0, 0, pixelHeight / 4.0, left, bottom, true), placements[i + 1]);
        }

        Assert.Equal(3, masks.Select(mask => mask.Object).Distinct().Count());
        Assert.Equal(masks[0].Object, masks[3].Object);

        // The photo: the third of the rounded row, 90 tall, whose top is the first card's Tint fill's and its border of 1.5.
        var photoWidth = (ContentWidth - (2 * 12)) / 3;
        var rowTop = Fills(objects, TintFill)[0].Top + 1.5;
        AssertMatrix(new(photoWidth, 0, 0, 90, Margin + (2 * (photoWidth + 12)), rowTop - 90, true), placements[0]);
        var images = Poppler.ListImages(path).Where(image => image.Type == "image").ToList();
        Assert.Equal(images.First(image => image.Page == 2).Object, images.First(image => image.Page == 4).Object);
    }

    private static List<string> TwoColumnWords()
    {
        var text = new List<string>();
        for (var n = 1; n <= 24; n++)
        {
            if (n == 6)
            {
                text.Add("The heading in a column");
            }

            text.Add(n == 11
                ? "This paragraph is a section, which a link after the columns names."
                : $"Paragraph {n}. Its lines are short, as a column's are, and it goes on in the next column, then on the next page.");
        }

        return Words(string.Join(' ', text));
    }

    private static List<string> ThreeColumnWords() =>
        Words(string.Join(' ', Enumerable.Range(1, 40).Select(n => $"Item {n}. Three narrow columns fill in turn.")));

    private static List<string> Words(string text) => [.. text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)];

    // The words after the first run that reads start and before the next that reads end.
    private static List<string> Between(List<string> words, string start, string end)
    {
        var from = IndexOf(words, start, 0);
        Assert.True(from >= 0, $"The words don't read \"{start}\".");
        from += start.Split(' ').Length;
        var to = IndexOf(words, end, from);
        Assert.True(to >= 0, $"The words don't read \"{end}\" after \"{start}\".");
        return words.GetRange(from, to - from);
    }

    private static int IndexOf(List<string> words, string phrase, int from)
    {
        var target = phrase.Split(' ');
        for (var i = from; i + target.Length <= words.Count; i++)
        {
            if (target.Select((word, j) => words[i + j] == word).All(same => same))
            {
                return i;
            }
        }

        return -1;
    }

    private static List<PdfPageObject> Fills(IReadOnlyList<PdfPageObject> objects, string fill) =>
        [.. objects.Where(item => item.Kind == "path" && item.Fill == fill)];

    private static Box Union(IEnumerable<PdfPageObject> parts)
    {
        var list = parts.ToList();
        return (list.Min(part => part.Left), list.Min(part => part.Bottom), list.Max(part => part.Right), list.Max(part => part.Top));
    }

    private static bool Overlaps(PdfWord word, Box box) =>
        word.XMax > box.Left && word.XMin < box.Right && PageHeight - word.YMin > box.Bottom && PageHeight - word.YMax < box.Top;

    // A turn of the given degrees to the left, counter-clockwise, about (cx, cy).
    private static PdfMatrix TurnedLeft(double degrees, double cx, double cy)
    {
        var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
        return new(cos, sin, -sin, cos, cx - ((cos * cx) - (sin * cy)), cy - ((sin * cx) + (cos * cy)), false);
    }

    // The scale of 0.8 about the top left of the box whose first fill is given.
    private static PdfMatrix Scaled(PdfPageObject first) => new(0.8, 0, 0, 0.8, 0.2 * first.Left, 0.2 * first.Top, false);

    private static (double X, double Y) Apply(PdfMatrix matrix, double x, double y) =>
        ((matrix.A * x) + (matrix.C * y) + matrix.E, (matrix.B * x) + (matrix.D * y) + matrix.F);

    private static void AssertMatrix(PdfMatrix expected, PdfMatrix actual)
    {
        Assert.Equal(expected.PaintsImage, actual.PaintsImage);
        Assert.Equal(expected.A, actual.A, MatrixTolerance);
        Assert.Equal(expected.B, actual.B, MatrixTolerance);
        Assert.Equal(expected.C, actual.C, MatrixTolerance);
        Assert.Equal(expected.D, actual.D, MatrixTolerance);
        Assert.Equal(expected.E, actual.E, MatrixTolerance);
        Assert.Equal(expected.F, actual.F, MatrixTolerance);
    }

    private static void AssertBox(Box expected, PdfPageObject actual)
    {
        Assert.Equal(expected.Left, actual.Left, PlaceTolerance);
        Assert.Equal(expected.Bottom, actual.Bottom, PlaceTolerance);
        Assert.Equal(expected.Right, actual.Right, PlaceTolerance);
        Assert.Equal(expected.Top, actual.Top, PlaceTolerance);
    }

    private static Document Sampler(List<Diagnostic> diagnostics, bool objectStreams = false) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic().ObjectStreams(objectStreams).Conformance(PdfConformance.PdfA2b).OnDiagnostic(diagnostics.Add));
        document.Metadata(metadata => metadata.Language("en-GB").Title("Layout sampler"));
        document.Page(page =>
        {
            page.Size(PageSize.A5).Margin(36);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10).FontColor(Ink));
            page.Background().Padding(14).Border(0.75, Accent);
            page.Foreground().AlignCenter().AlignMiddle().Rotate(-35).Text("SAMPLE").FontSize(72).Bold().FontColor(Mark);
            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Layout sampler, page ");
                text.PageNumber();
            });
            page.Content().Column(column =>
            {
                column.Spacing(10);
                column.Item().Text("Layout sampler").FontSize(20).Bold();
                column.Item().Text("Transformations, rounded corners and shadows, page layers, pages as tall as their content, columns and wraps.");
                Transformations(column);
                Decorations(column);
                Flows(column);
            });
        });
        document.Page(page =>
        {
            page.Size(226.7717, 360).Margin(14).AutoHeight();
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(9).FontColor(Ink));
            page.Content().Column(Receipts);
        });
    });

    private static void Transformations(ColumnBuilder column)
    {
        Heading(column, "Transformations", 1);
        column.Item().Height(150).AlignCenter().AlignMiddle().Width(230).Border(0.5, Grey).Rotate(-12).Border(1, Accent).Background(Tint).Padding(10).Column(inner =>
        {
            inner.Spacing(6);
            inner.Item().Heading("A rotated block", 2).Background(Rose).PaddingHorizontal(4).Text("A rotated block").Bold();
            inner.Item().Text("Turned 12 degrees to the left. Its heading's bookmark and its link follow it.");
            inner.Item().AlignLeft().Hyperlink("https://example.com/rotated").Background(Accent).Padding(4).Text("example.com/rotated").FontColor(White);
        });
        Label(column, "Mirrored and moved");
        column.Item().Height(56).Row(row =>
        {
            row.Spacing(12);
            row.Flex().FlipHorizontal().Background(Tint).Padding(6).Text("Mirrored left to right");
            row.Flex().FlipVertical().Background(Tint).Padding(6).Text("Mirrored top to bottom");
            row.Flex().Border(0.5, Grey).Translate(10, 8).Background(Rose).Padding(6).Text("Moved 10 right and 8 down");
        });
        Label(column, "Shrunk to fit a box 60 pt high");
        column.Item().Height(60).Background(Rose).ShrinkToFit().Padding(4).Text(ShrunkText);
        Label(column, "An image in a box of 3:2");
        column.Item().AlignLeft().Width(120).AspectRatio(1.5).Image(TestImages.Bytes("rgb.jpg"), ImageFit.Stretch);
        Label(column, "A table with turned headings");
        column.Item().Table(table =>
        {
            table.Columns(columns => columns.Flex().Fixed(30).Fixed(40).Fixed(30).Fixed(64));
            table.Header(header =>
            {
                header.Cell().Background(Tint).AlignBottom().Padding(4).Text("Article").Bold();
                foreach (var heading in new[] { "Quantity", "Unit", "VAT" })
                {
                    header.Cell().Height(64).Background(Tint).TurnLeft().Padding(4).Text(heading).Bold();
                }

                header.Cell().Background(Tint).AlignBottom().AlignRight().Padding(4).Text("Amount").Bold();
            });
            foreach (var (article, quantity, unit, vat, amount) in new[]
            {
                ("Notebook, A5, lined", "3", "pc", "19", "11.85"),
                ("Fountain pen", "1", "pc", "19", "24.90"),
                ("Ink cartridges", "2", "box", "19", "7.80"),
                ("Printing paper", "5", "ream", "7", "21.25"),
            })
            {
                table.Cell().BorderBottom(0.5, Grey).Padding(4).Text(article);
                table.Cell().BorderBottom(0.5, Grey).Padding(4).AlignRight().Text(quantity);
                table.Cell().BorderBottom(0.5, Grey).Padding(4).Text(unit);
                table.Cell().BorderBottom(0.5, Grey).Padding(4).AlignRight().Text(vat);
                table.Cell().BorderBottom(0.5, Grey).Padding(4).AlignRight().Text(amount);
            }
        });
        Label(column, "A table scaled to 80 %, over a page break");
        column.Item().Scale(0.8).Table(table =>
        {
            table.Columns(columns => columns.Fixed(48).Flex().Fixed(90));
            table.Header(header =>
            {
                header.Cell().Background(Tint).Padding(4).Text("Line").Bold();
                header.Cell().Background(Tint).Padding(4).Text("Description").Bold();
                header.Cell().Background(Tint).Padding(4).AlignRight().Text("Amount").Bold();
            });
            for (var line = 1; line <= 36; line++)
            {
                table.Cell().BorderBottom(0.5, Grey).Padding(4).Text(line.ToString(CultureInfo.InvariantCulture));
                table.Cell().BorderBottom(0.5, Grey).Padding(4).Text($"Scaled row {line}");
                table.Cell().BorderBottom(0.5, Grey).Padding(4).AlignRight().Text((line * 3.25m).ToString("0.00", CultureInfo.InvariantCulture));
            }
        });
    }

    private static void Decorations(ColumnBuilder column)
    {
        Heading(column, "Rounded corners and shadows", 1);
        Label(column, "Rounded borders and backgrounds, and a photo in rounded corners");
        column.Item().Height(90).Row(row =>
        {
            row.Spacing(12);
            row.Flex().CornerRadius(12).Border(1.5, Accent).Background(Tint).Padding(8).Text("A border and a background, rounded by 12 pt");
            row.Flex().CornerRadius(12).BorderLeft(8, Accent).BorderTop(2, Accent).Background(Tint).Padding(8).Text("Borders of 8 and 2 pt, whose inner corners follow");
            row.Flex().CornerRadius(16).Image(TestImages.Bytes("rgb.jpg"), ImageFit.Stretch);
        });
        Label(column, "Shadows");
        column.Item().PaddingBottom(14).Row(row =>
        {
            row.Spacing(18);
            row.Flex().Height(60).Shadow(Black, 0, 4, 4, opacity: 0.3).Border(0.75, Grey).Background(White).Padding(6).Text("Blur 0, offset 4 and 4, opacity 0.3");
            row.Flex().Height(60).Shadow(Black, 8, 0, 3, opacity: 0.35).Border(0.75, Grey).Background(White).Padding(6).Text("Blur 8, offset 0 and 3, opacity 0.35");
            row.Flex().Height(60).Shadow(Accent, 10, spread: 3, opacity: 0.5).Background(White).Padding(6).Text("Blur 10, spread 3, opacity 0.5");
        });
        column.Item().PaddingBottom(14).Row(row =>
        {
            row.Spacing(18);
            row.Flex().Height(60).Shadow(Black, 14, 2, 6, opacity: 0.3).CornerRadius(12).Border(0.75, Grey).Background(White).Padding(8).Text("A rounded card casts a rounded shadow");
            row.Flex().Height(60).Shadow(Black, 8, 0, 3, opacity: 0.35).Border(0.75, Grey).Background(White).Padding(6).Text("Blur 8 again, so it shares a mask");
            row.Flex();
        });
    }

    private static void Flows(ColumnBuilder column)
    {
        Heading(column, "Columns and wraps", 1);
        Label(column, "Two columns, over a page break");
        column.Item().Columns(2, 14).Column(inner =>
        {
            inner.Spacing(4);
            for (var n = 1; n <= 24; n++)
            {
                if (n == 6)
                {
                    inner.Item().Heading("The heading in a column", 2).Background(Rose).Text("The heading in a column").Bold();
                }

                if (n == 11)
                {
                    inner.Item().Section("in-columns").Background(Rose).Text("This paragraph is a section, which a link after the columns names.");
                    continue;
                }

                inner.Item().Text($"Paragraph {n}. Its lines are short, as a column's are, and it goes on in the next column, then on the next page.");
            }
        });
        column.Item().Text(text =>
        {
            text.Span("The section in the two columns is on page ");
            text.PageNumberOf("in-columns").Link("in-columns");
            text.Span(".");
        });
        Label(column, "Three columns, over a page break");
        column.Item().Columns(3, 10).Column(inner =>
        {
            inner.Spacing(4);
            for (var n = 1; n <= 40; n++)
            {
                inner.Item().Text($"Item {n}. Three narrow columns fill in turn.");
            }
        });
        Label(column, "Tags in a wrap");
        foreach (var (name, align) in new (string, Func<WrapBuilder, WrapBuilder>)[]
        {
            ("Aligned left", wrap => wrap.AlignLeft()),
            ("Centred", wrap => wrap.AlignCenter()),
            ("Aligned right", wrap => wrap.AlignRight()),
            ("Justified", wrap => wrap.Justify()),
        })
        {
            column.Item().Text(name).Italic();
            column.Item().Wrap(wrap =>
            {
                align(wrap.HorizontalSpacing(6).VerticalSpacing(5));
                foreach (var tag in Tags)
                {
                    Tag(wrap.Item(), tag, 9);
                }
            });
        }

        column.Item().Text("Tags of three sizes, in the middle of their lines").Italic();
        column.Item().Wrap(wrap =>
        {
            wrap.Spacing(6).AlignMiddle();
            for (var n = 0; n < Tags.Length * 3; n++)
            {
                Tag(wrap.Item(), Tags[n % Tags.Length], 8 + (3 * (n % 3)));
            }
        });
    }

    private static void Receipts(ColumnBuilder column)
    {
        Receipt(column, "Receipt 1, shorter than its page's maximum", 6);
        column.Item().PageBreak();
        Receipt(column, "Receipt 2, longer than its page's maximum", 30);
    }

    private static void Receipt(ColumnBuilder column, string title, int lines)
    {
        column.Item().Height(20).Text(title).Bold();
        for (var line = 1; line <= lines; line++)
        {
            column.Item().Height(16).BorderBottom(0.5, Grey).Row(row =>
            {
                row.Flex().Text($"Item {line}");
                row.Auto().Text((line * 1.5m).ToString("0.00", CultureInfo.InvariantCulture));
            });
        }

        column.Item().Height(18).BorderTop(1, Ink).BorderBottom(1, Ink).AlignRight().AlignBottom().Text("Total " + (lines * (lines + 1) * 0.75m).ToString("0.00", CultureInfo.InvariantCulture)).Bold();
    }

    private static void Tag(IContainer container, string text, double size) =>
        container.CornerRadius(4).Background(Tint).PaddingHorizontal(5).PaddingVertical(2).Text(text).FontSize(size);

    private static void Heading(ColumnBuilder column, string title, int level) =>
        column.Item().PaddingTop(4).Heading(title, level).Text(title).FontSize(level == 1 ? 15 : 12).Bold();

    private static void Label(ColumnBuilder column, string text) => column.Item().Text(text).Bold().FontColor(Accent);
}
