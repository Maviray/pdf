using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Invoice;

/// <summary>
/// What L-17 checks on the driving invoice's file, with TB-10's checks of the table's headings and IM-11's of its logo.
/// The plain invoice's gate and the e-invoice's (E-10) both do, with CO-11's checks of the subtotal rows. Keep it in step
/// with <c>docs/qa/checklists/viewer-check.md</c>: it pins the items on each page, the subtotals and the totals the
/// checklist states.
/// </summary>
internal static class InvoiceChecks
{
    private const int Pages = 10;

    // The logo as drawn: its 192 × 64 pixels in Contain in a 120 × 32 box, so 96 × 32 pt (P2.14 plan, ruling 1).
    private const double LogoWidth = 96;
    private const double LogoHeight = 32;

    // At 144 dpi, one logo pixel is one device pixel (P2.14 plan, ruling 3).
    private const int LogoResolution = 144;

    // The device pixels page 1's check compares: those that map to a logo pixel inside a uniform 5 × 5 neighbourhood.
    private const int LogoPixelsCompared = 7356;

    // Less than the pitch of the items, 2 pt above each line of 9 pt Noto Sans: a hidden subtotal row that left a gap would
    // leave at least this much (P2.18 plan, ruling 3).
    private const double ItemRow = 14;

    // Each page's first and last item, as the checklist states them.
    private static readonly (int First, int Last)[] PageItems =
        [(1, 37), (38, 78), (79, 119), (120, 160), (161, 201), (202, 242), (243, 283), (284, 324), (325, 365), (366, 385)];

    // Each page's Zwischensumme, but the last's, as the checklist states them. Page n + 1 carries page n's as Übertrag.
    private static readonly string[] Subtotals =
        ["12.111,00 €", "24.679,20 €", "37.616,00 €", "50.167,20 €", "62.902,00 €", "75.608,50 €", "90.861,30 €", "103.438,60 €", "116.019,40 €"];

    // A subtotal row as pdftotext's physical layout writes it, which may drop the space before the euro sign.
    private static readonly Regex SubtotalLine = new(@"^ *(Zwischensumme|Übertrag) +([\d.]+,\d\d) *€ *\r?$", RegexOptions.CultureInvariant | RegexOptions.Multiline);

    // The totals on page 10, as the checklist states them.
    private static readonly string[] Totals =
        ["Nettobetrag", "122.279,80 €", "Umsatzsteuer 19 %", "22.291,39 €", "Umsatzsteuer 7 %", "346,97 €", "Gesamtbetrag", "144.918,16 €"];

    private static readonly Regex Lot = new(@", Los (\d{3})", RegexOptions.CultureInvariant);

    // The column headings on one line, in order, as pdftotext's physical layout writes them.
    private static readonly Regex HeadingLine = new(
        string.Join(@"\s+", InvoiceDocument.Headings.Select(Regex.Escape)),
        RegexOptions.CultureInvariant);

    /// <summary>Fails the test unless the file is the driving invoice, and returns the text of its pages.</summary>
    public static IReadOnlyList<string> Check(string path, InvoiceData invoice)
    {
        // 1. Ten pages.
        Assert.Equal(Pages.ToString(CultureInfo.InvariantCulture), Poppler.Info(path)["Pages"]);

        // 2. Every page has the header, the column headings and its footer.
        var pages = Poppler.ExtractText(path, physicalLayout: true).Split('\f');
        Assert.Equal(Pages, pages.Length);
        for (var n = 1; n <= Pages; n++)
        {
            var page = pages[n - 1];
            Assert.Contains(invoice.Seller.Name, page, StringComparison.Ordinal);
            Assert.Contains($"Rechnung {invoice.Number}", page, StringComparison.Ordinal);
            Assert.Contains($"Rechnungsdatum: {invoice.Date}", page, StringComparison.Ordinal);
            // The headings once, as the table's header row: before the page's first item, and on page 1 after the
            // addresses (TB-10).
            var headings = HeadingLine.Matches(page);
            Assert.True(headings.Count == 1, $"Page {n} shows the headings {headings.Count} times.");
            Assert.True(headings[0].Index < page.IndexOf(", Los ", StringComparison.Ordinal), $"Page {n} shows the headings after its first item.");
            Assert.True(
                n > 1 || headings[0].Index > page.IndexOf(invoice.Buyer.Contact, StringComparison.Ordinal),
                "Page 1 shows the headings before the addresses.");
            Assert.Contains($"Seite {n} von {Pages}", page, StringComparison.Ordinal);
            Assert.Contains(invoice.Bank, page, StringComparison.Ordinal);
            Assert.Contains(invoice.Registration, page, StringComparison.Ordinal);
        }

        // 3. Every item's description once, in order, across the page breaks; the totals on the last page only.
        var all = string.Join("\n", pages);
        var from = 0;
        foreach (var item in invoice.Items)
        {
            var at = all.IndexOf(item.Description, from, StringComparison.Ordinal);
            Assert.True(at >= 0, $"Item {item.Position}, '{item.Description}', is missing or out of order.");
            Assert.True(
                at == all.IndexOf(item.Description, StringComparison.Ordinal) && at == all.LastIndexOf(item.Description, StringComparison.Ordinal),
                $"Item {item.Position} appears twice.");
            from = at + item.Description.Length;
        }

        var lots = pages.Select(page => Lot.Matches(page).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToList()).ToList();
        Assert.Equal(PageItems, lots.Select(page => (page[0], page[^1])));
        Assert.All(Totals, total => Assert.Contains(total, pages[^1], StringComparison.Ordinal));
        Assert.Contains(InvoiceAmounts.Format(invoice.Gross), pages[^1], StringComparison.Ordinal);
        Assert.All(pages[..^1], page => Assert.DoesNotContain("Nettobetrag", page, StringComparison.Ordinal));
        Assert.All(PageOneStrings(invoice), value => Assert.Contains(value, pages[0], StringComparison.Ordinal));

        // 4. Every Turkish and Cyrillic string copies out exactly.
        Assert.All(InvoiceSample.TurkishAndCyrillic, value => Assert.Contains(value, all, StringComparison.Ordinal));

        // 5. qpdf accepts the file, and every font is embedded, subset and mapped to Unicode.
        Qpdf.Check(path);
        Assert.Contains("<?xpacket end=\"w\"?>", Poppler.Metadata(path), StringComparison.Ordinal);
        var fonts = Poppler.ListFonts(path);
        Assert.NotEmpty(fonts);
        Assert.All(fonts, font => Assert.True(font.Embedded && font.Subset && font.Unicode, font.ToString()));

        // Every font maps a space. pdftotext makes the spaces from the gaps, so nothing above shows it.
        var maps = Regex.Matches(Encoding.Latin1.GetString(File.ReadAllBytes(path)), @"/ToUnicode (\d+) 0 R");
        Assert.Equal(fonts.Count, maps.Count);
        Assert.All(maps, map => Assert.Contains(
            "> <0020>\n",
            Qpdf.StreamData(path, int.Parse(map.Groups[1].Value, CultureInfo.InvariantCulture)).Replace("\r", "", StringComparison.Ordinal),
            StringComparison.Ordinal));

        // 6. No ink outside the margins, at 72 dpi, where a pixel is a point.
        var margin = InvoiceDocument.MarginCentimetres * 72 / 2.54;
        var (left, top) = ((int)Math.Floor(margin), (int)Math.Floor(margin));
        var (right, bottom) = ((int)Math.Ceiling(PageSize.A4.Width - margin), (int)Math.Ceiling(PageSize.A4.Height - margin));
        var renders = Poppler.Render(path);
        Assert.Equal(Pages, renders.Count);
        for (var n = 1; n <= Pages; n++)
        {
            var stray = InkOutside(renders[n - 1], left, top, right, bottom);
            Assert.True(stray is null, $"Page {n} has ink outside its margins, first at {stray}.");
        }

        // 7. The logo (IM-11): the same image and soft mask on every page, each page with its transparency group, and
        //    nothing outside its box. Each gate compares it with Pillow's reading at its end (CheckLogoAgainstPillow).
        CheckLogo(path, renders);

        // 8. The subtotal rows (CO-11): every page but the last ends its items with the sum so far, and every page but the
        //    first starts them, below the headings, with the sum of the pages before. The sums come from the data.
        CheckSubtotals(path, pages, lots, invoice);

        return pages;
    }

    /// <summary>What page 1 must copy out in a viewer: the header, both addresses, the first items and the footer's page
    /// line.</summary>
    public static IReadOnlyList<string> PageOneStrings(InvoiceData invoice) =>
    [
        invoice.Seller.Name,
        $"Rechnung {invoice.Number}",
        $"Rechnungsdatum: {invoice.Date}",
        invoice.Buyer.Name,
        invoice.Buyer.Street,
        invoice.Buyer.City,
        invoice.Buyer.Contact,
        .. invoice.Items.Take(10).Select(item => item.Description),
        $"Seite 1 von {Pages}",
    ];

    /// <summary>
    /// Fails the test unless page 1's logo, at 144 dpi, is the logo as Pillow reads it on white, on the pixels away from its
    /// shapes' edges (IM-11). It is apart from <see cref="Check"/>, so each gate runs it last but for the Java validators,
    /// and a machine without Pillow still runs every other check (P2.14 review).
    /// </summary>
    public static void CheckLogoAgainstPillow(string path)
    {
        // Poppler may put colour and mask a pixel apart at the shapes' edges. Each gate saves its own copy of the logo, so
        // two gates never write one file.
        var (left, top) = LogoBox();
        var page = Poppler.RenderPage(path, 1, LogoResolution);
        var expected = Pillow.Read(GeneratedFiles.SaveAs(InvoiceLogo.Png(), ".png", name: Path.GetFileNameWithoutExtension(path) + "-logo"));
        var scale = LogoResolution / 72.0;
        var (x0, y0, width, height) = (left * scale, top * scale, LogoWidth * scale, LogoHeight * scale);
        var compared = 0;
        var failures = new List<string>();
        for (var y = (int)Math.Floor(y0); y < Math.Ceiling(y0 + height); y++)
        {
            for (var x = (int)Math.Floor(x0); x < Math.Ceiling(x0 + width); x++)
            {
                var (i, j) = ((int)Math.Floor(x + 0.5 - x0), (int)Math.Floor(y + 0.5 - y0));
                if (!UniformAround(i, j))
                {
                    continue;
                }

                compared++;
                var (seen, want) = (page.GetPixel(x, y), expected.GetPixel(i, j));
                if (Math.Abs(seen.R - want.R) > 1 || Math.Abs(seen.G - want.G) > 1 || Math.Abs(seen.B - want.B) > 1)
                {
                    failures.Add($"({i}, {j}): {seen}, Pillow reads {want}");
                }
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} of the logo's pixels differ. The first: {string.Join(" | ", failures.Take(5))}");
        Assert.Equal(LogoPixelsCompared, compared);
    }

    // CO-11's checks of the two rows (P2.18 plan, ruling 3).
    private static void CheckSubtotals(string path, IReadOnlyList<string> pages, IReadOnlyList<List<int>> lots, InvoiceData invoice)
    {
        // Each page's sum, from the data: every item up to the last one printed on that page.
        var sums = lots.Select(page => invoice.Items.Where(item => item.Position <= page[^1]).Sum(item => item.Net)).ToList();
        Assert.Equal(Subtotals, sums.Take(Pages - 1).Select(InvoiceAmounts.Format));

        for (var n = 1; n <= Pages; n++)
        {
            var page = pages[n - 1];
            var rows = SubtotalLine.Matches(page).Select(match => (Label: match.Groups[1].Value, Amount: match.Groups[2].Value + " €", At: match.Index)).ToList();
            List<(string Label, string Amount)> expected = [];
            if (n > 1)
            {
                expected.Add(("Übertrag", Subtotals[n - 2]));
            }

            if (n < Pages)
            {
                expected.Add(("Zwischensumme", Subtotals[n - 1]));
            }

            Assert.Equal(expected, rows.Select(row => (row.Label, row.Amount)));
            foreach (var row in rows)
            {
                var (after, before) = row.Label == "Übertrag"
                    ? (HeadingLine.Match(page).Index, page.IndexOf(", Los ", StringComparison.Ordinal))
                    : (page.LastIndexOf(", Los ", StringComparison.Ordinal), page.IndexOf(invoice.Bank, StringComparison.Ordinal));
                Assert.True(row.At > after && row.At < before, $"Page {n}'s {row.Label} stands out of its place.");
            }
        }

        // The last Übertrag and the last page's items make the net amount that page prints.
        var carried = decimal.Parse(Subtotals[^1].Replace(" €", "", StringComparison.Ordinal).Replace(".", "", StringComparison.Ordinal).Replace(',', '.'), CultureInfo.InvariantCulture);
        Assert.Equal(invoice.Net, carried + invoice.Items.Where(item => item.Position >= lots[^1][0]).Sum(item => item.Net));
        var net = pages[^1].Split('\n').Single(line => line.Contains("Nettobetrag", StringComparison.Ordinal));
        Assert.Equal("Nettobetrag" + InvoiceAmounts.Format(invoice.Net).Replace(" ", "", StringComparison.Ordinal), net.Trim().Replace(" ", "", StringComparison.Ordinal));

        for (var n = 1; n <= Pages; n++)
        {
            var words = Poppler.Words(path, n);

            // Each row's amount ends where the items' amounts end, the rightmost on the page.
            var euros = words.Where(word => word.Text == "€").ToList();
            var right = euros.Max(word => word.XMax);
            foreach (var label in words.Where(word => word.Text is "Zwischensumme" or "Übertrag"))
            {
                var euro = euros.Single(word => Math.Abs(word.YMin - label.YMin) < 1);
                Assert.True(Math.Abs(euro.XMax - right) <= 0.5, $"Page {n}'s {label.Text} ends at {euro.XMax}, its items' amounts at {right}.");
            }

            // A hidden row leaves no gap: page 1's first item right below the headings, and page 10's totals right below its
            // last item.
            if (n == 1)
            {
                var headings = words.Single(word => word.Text == "Pos.");
                var first = words.Where(word => word.YMin > headings.YMax).MinBy(word => word.YMin)!;
                Assert.True(first.YMin - headings.YMax < ItemRow, $"Page 1's first item starts {first.YMin - headings.YMax} pt below the headings.");
            }

            if (n == Pages)
            {
                var item = words.Where(word => word.Text == "Los").MaxBy(word => word.YMax)!;
                var totals = words.Single(word => word.Text == "Nettobetrag");
                Assert.True(totals.YMin - item.YMax < ItemRow, $"Page {Pages}'s totals start {totals.YMin - item.YMax} pt below its last item.");
            }
        }
    }

    // The logo's checks that need no Python (P2.14 plan, rulings 3 and 4).
    private static void CheckLogo(string path, IReadOnlyList<PpmImage> renders)
    {
        var (left, top) = LogoBox();

        // The same two objects on every page: pdfimages gives a soft mask its image's number, and the file holds two
        // images.
        var images = Poppler.ListImages(path);
        var listed = Enumerable.Range(1, Pages).SelectMany(page => new[]
        {
            (page, "image", InvoiceLogo.Width, InvoiceLogo.Height, "rgb", 3, 8, "image"),
            (page, "smask", InvoiceLogo.Width, InvoiceLogo.Height, "gray", 1, 8, "image"),
        });
        Assert.Equal(listed, images.Select(image => (image.Page, image.Type, image.Width, image.Height, image.Color, image.Components, image.BitsPerComponent, image.Encoding)));
        Assert.Single(images.Select(image => image.Object).Distinct());
        var file = Encoding.Latin1.GetString(File.ReadAllBytes(path));
        Assert.Equal(2, Regex.Matches(file, "/Subtype /Image").Count);

        // Every page draws the soft mask, so every page has its transparency group (IM-07), not only the first to draw it.
        // A page without one renders the same in poppler, and veraPDF doesn't ask for it (P2.14 review).
        var pageDictionaries = Regex.Matches(file, "/Type /Page /Parent [^\n]*").Select(match => match.Value).ToList();
        Assert.Equal(Pages, pageDictionaries.Count);
        Assert.All(pageDictionaries, page => Assert.Contains("/Group <</Type /Group /S /Transparency /CS /DeviceRGB>>", page, StringComparison.Ordinal));

        // Nothing of the logo outside its box at 144 dpi: every pixel 2 to 4 device pixels from it is white.
        var page = Poppler.RenderPage(path, 1, LogoResolution);
        var scale = LogoResolution / 72.0;
        var (x0, y0, width, height) = (left * scale, top * scale, LogoWidth * scale, LogoHeight * scale);
        for (var y = (int)Math.Floor(y0) - 4; y <= (int)Math.Floor(y0 + height) + 4; y++)
        {
            for (var x = (int)Math.Floor(x0) - 4; x <= (int)Math.Floor(x0 + width) + 4; x++)
            {
                var (cx, cy) = (x + 0.5, y + 0.5);
                if (cx >= x0 - 2 && cx <= x0 + width + 2 && cy >= y0 - 2 && cy <= y0 + height + 2)
                {
                    continue;
                }

                Assert.True(page.GetPixel(x, y) == (255, 255, 255), $"The page has ink at ({x}, {y}), outside the logo's box at 144 dpi.");
            }
        }

        // Every page's logo as page 1's, at 72 dpi: the box and 2 pixels around it, pixel for pixel.
        for (var n = 2; n <= Pages; n++)
        {
            for (var y = (int)Math.Floor(top) - 2; y < Math.Ceiling(top + LogoHeight) + 2; y++)
            {
                for (var x = (int)Math.Floor(left) - 2; x < Math.Ceiling(left + LogoWidth) + 2; x++)
                {
                    Assert.True(renders[n - 1].GetPixel(x, y) == renders[0].GetPixel(x, y), $"Page {n}'s logo differs from page 1's at ({x}, {y}).");
                }
            }
        }
    }

    // The logo box's top left, in points from the page's top left: flush with the right margin, at the top of the header
    // (P2.14 plan, ruling 1).
    private static (double Left, double Top) LogoBox()
    {
        var margin = InvoiceDocument.MarginCentimetres * 72 / 2.54;
        return (PageSize.A4.Width - margin - LogoWidth, margin);
    }

    // Whether the logo's pixels from (i - 2, j - 2) to (i + 2, j + 2) are inside it and all the same.
    private static bool UniformAround(int i, int j)
    {
        if (i < 2 || j < 2 || i >= InvoiceLogo.Width - 2 || j >= InvoiceLogo.Height - 2)
        {
            return false;
        }

        var centre = InvoiceLogo.Pixel(i, j);
        for (var dy = -2; dy <= 2; dy++)
        {
            for (var dx = -2; dx <= 2; dx++)
            {
                if (InvoiceLogo.Pixel(i + dx, j + dy) != centre)
                {
                    return false;
                }
            }
        }

        return true;
    }

    // The first pixel with a channel under 128 outside the box from (left, top) to (right, bottom), or null.
    private static (int X, int Y)? InkOutside(PpmImage render, int left, int top, int right, int bottom)
    {
        for (var y = 0; y < render.Height; y++)
        {
            for (var x = 0; x < render.Width; x++)
            {
                if (x >= left && x < right && y >= top && y < bottom)
                {
                    continue;
                }

                var (r, g, b) = render.GetPixel(x, y);
                if (r < 128 || g < 128 || b < 128)
                {
                    return (x, y);
                }
            }
        }

        return null;
    }
}
