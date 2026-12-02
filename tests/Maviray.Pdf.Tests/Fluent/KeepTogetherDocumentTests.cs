using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Keep-together through the public API (spec TB-07, TB-08). Text is 10 pt with lines of 12 on A4 with margins of 20 mm,
// so a page holds 60 lines.
public sealed class KeepTogetherDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")));

    // 58 lines leave room for 2 of the 5 totals, so they all move to page 2.
    [Fact]
    public void TotalsMoveToTheNextPageWhole()
    {
        var seen = new List<Diagnostic>();
        var path = GeneratedFiles.Save(Sample(seen, content => content.Column(column =>
        {
            for (var line = 1; line <= 58; line++)
            {
                column.Item().Text($"Line {line:00}");
            }

            column.Item().KeepTogether().Column(totals =>
            {
                for (var total = 1; total <= 5; total++)
                {
                    totals.Item().Text($"Total {total}");
                }
            });
        })).ToBytes());

        var pages = Poppler.ExtractText(path).Split('\f');

        Assert.Equal("2", Poppler.Info(path)["Pages"]);
        Assert.Contains("Line 58", pages[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Total", pages[0], StringComparison.Ordinal);
        Assert.All(Enumerable.Range(1, 5), total => Assert.Contains($"Total {total}", pages[1], StringComparison.Ordinal));
        Assert.Empty(seen);
    }

    // Issue #72's done-when: content taller than a page splits, with a diagnostic.
    [Fact]
    public void ContentTallerThanAPageSplitsWithADiagnostic()
    {
        var seen = new List<Diagnostic>();
        var path = GeneratedFiles.Save(Sample(seen, content => content.KeepTogether().Column(column =>
        {
            for (var line = 1; line <= 100; line++)
            {
                column.Item().Text($"Line {line:000}");
            }
        })).ToBytes());

        Qpdf.Check(path);
        Assert.Equal("2", Poppler.Info(path)["Pages"]);
        var diagnostic = Assert.Single(seen);
        Assert.Equal(
            (DiagnosticKind.KeepTogetherBroken, "Page 1 > Content > KeepTogether", 1),
            (diagnostic.Kind, diagnostic.ElementPath, diagnostic.PageNumber));
    }

    private static Document Sample(List<Diagnostic> seen, Action<IContainer> content) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).OnDiagnostic(seen.Add));
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10).LineHeight(1.2));
            content(page.Content());
        });
    });
}
