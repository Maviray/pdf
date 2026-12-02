using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Invoice;

/// <summary>
/// What L-17 checks on the driving invoice's file, with TB-10's checks of the table's headings. The plain invoice's gate
/// and the e-invoice's (E-10) both do. Keep it in step with <c>docs/qa/checklists/viewer-check.md</c>: it pins the items
/// on each page and the totals the checklist states.
/// </summary>
internal static class InvoiceChecks
{
    private const int Pages = 10;

    // Each page's first and last item, as the checklist states them.
    private static readonly (int First, int Last)[] PageItems =
        [(1, 35), (36, 75), (76, 115), (116, 155), (156, 195), (196, 235), (236, 275), (276, 315), (316, 355), (356, 385)];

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

        var lots = pages.Select(page => Lot.Matches(page).Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).ToList());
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
