using System.Globalization;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Elements;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Fluent;

// The Table call of TB-01: its columns first and once, then its header, footer and cells in reading order, with the checks
// at the call.
public sealed class TableBuilderTests
{
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly Size Space = new(495, 742);

    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")));

    [Fact]
    public void ATableBuildsItsColumnsAndCells()
    {
        var root = new ContainerSlot();
        root.Table(table =>
        {
            table.Columns(columns => columns.Fixed(40).Flex().Fixed(80));
            for (var i = 0; i < 3; i++)
            {
                Put(table.Cell(), Probe());
            }
        });

        var calls = ElementCanvas.Draw(Build(root), Space).Calls;

        Assert.Equal([(0.0, 40.0), (40, 375), (415, 80)], calls.Select(call => (call.X, call.Width)));
    }

    [Fact]
    public void UnitsAndWeights()
    {
        var root = new ContainerSlot();
        root.Table(table =>
        {
            table.Columns(columns => columns.Fixed(1, Unit.Inch).Flex(3).Flex());
            for (var i = 0; i < 3; i++)
            {
                Put(table.Cell(), Probe());
            }
        });

        var calls = ElementCanvas.Draw(Build(root), Space).Calls;

        Assert.Equal([72.0, 317.25, 105.75], calls.Select(call => call.Width));
    }

    [Fact]
    public void TheColumnsComeFirstAndOnce()
    {
        var root = new ContainerSlot();
        root.Table(table =>
        {
            var early = Assert.Throws<InvalidOperationException>(() => table.Cell());
            table.Columns(columns => columns.Flex());
            var again = Assert.Throws<InvalidOperationException>(() => table.Columns(columns => columns.Flex()));

            Assert.Equal("A table's columns come first: call Columns before Cell.", early.Message);
            Assert.Equal("A table's columns are set once.", again.Message);
        });
    }

    [Fact]
    public void ATableNeedsAColumn()
    {
        var none = Assert.Throws<ArgumentException>(() => new ContainerSlot().Table(table => table.Columns(_ => { })));
        var never = Assert.Throws<InvalidOperationException>(() => new ContainerSlot().Table(_ => { }));

        Assert.Equal(("compose", "A table needs at least one column. (Parameter 'compose')"), (none.ParamName, none.Message));
        Assert.Equal("A table needs its columns: call Columns in the Table callback.", never.Message);
    }

    [Fact]
    public void NullCallbacksThrow()
    {
        Assert.Throws<ArgumentNullException>(() => new ContainerSlot().Table(null!));
        new ContainerSlot().Table(table =>
        {
            Assert.Throws<ArgumentNullException>(() => table.Columns(null!));
            table.Columns(columns => columns.Flex());
        });
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ABadFixedWidthThrowsNamingTheParameter(double width) => Columns(columns =>
        Assert.Equal("width", Assert.Throws<ArgumentOutOfRangeException>(() => columns.Fixed(width)).ParamName));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ABadWeightThrowsNamingTheParameter(double weight) => Columns(columns =>
        Assert.Equal("weight", Assert.Throws<ArgumentOutOfRangeException>(() => columns.Flex(weight)).ParamName));

    [Fact]
    public void AnUndefinedUnitThrowsNamingTheParameter() => Columns(columns =>
        Assert.Equal("unit", Assert.Throws<ArgumentOutOfRangeException>(() => columns.Fixed(1, (Unit)99)).ParamName));

    [Fact]
    public void AColumnsBuilderKeptAfterItsCallbackThrows()
    {
        TableColumnsBuilder? kept = null;
        new ContainerSlot().Table(table => table.Columns(columns => kept = columns.Flex()));

        var error = Assert.Throws<InvalidOperationException>(() => kept!.Fixed(10));

        Assert.Equal("The table's columns are set: add them in the Columns callback.", error.Message);
    }

    [Fact]
    public void ACellTakesOneChild()
    {
        new ContainerSlot().Table(table =>
        {
            table.Columns(columns => columns.Flex());
            var cell = table.Cell();
            cell.PageBreak();

            Assert.Throws<InvalidOperationException>(() => cell.Padding(1));
        });
    }

    // "Item 001" to "Item 300" are distinct as text, so each must come out of pdftotext once, and in order.
    [Fact]
    public void ATableOfTextReadsBackInOrder()
    {
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts));
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.Margin(20, Unit.Millimetre);
                page.Content().Table(table =>
                {
                    table.Columns(columns => columns.Fixed(40).Flex().Fixed(80));
                    for (var i = 1; i <= 300; i++)
                    {
                        table.Cell().Text(i.ToString(CultureInfo.InvariantCulture));
                        table.Cell().Text($"Item {i:000}");
                        table.Cell().AlignRight().Text((i * 10).ToString("0.00", CultureInfo.InvariantCulture));
                    }
                });
            });
        });
        var path = GeneratedFiles.Save(document.ToBytes());

        Qpdf.Check(path);
        Assert.True(int.Parse(Poppler.Info(path)["Pages"], CultureInfo.InvariantCulture) > 1);
        var text = Poppler.ExtractText(path);
        var at = -1;
        for (var i = 1; i <= 300; i++)
        {
            var item = $"Item {i:000}";
            var next = text.IndexOf(item, StringComparison.Ordinal);
            Assert.True(next > at, $"{item} is at {next}, and the item before it at {at}.");
            Assert.Equal(-1, text.IndexOf(item, next + 1, StringComparison.Ordinal));
            at = next;
        }
    }

    [Fact]
    public void CellsSpanColumnsAndRows()
    {
        var wide = new ContainerSlot();
        wide.Table(table =>
        {
            table.Columns(columns => columns.Fixed(40).Flex().Fixed(80));
            Put(table.Cell(columnSpan: 2), Probe());
            Put(table.Cell(), Probe());
        });
        var tall = new ContainerSlot();
        tall.Table(table =>
        {
            table.Columns(columns => columns.Fixed(100).Fixed(100));
            Put(table.Cell(rowSpan: 2), Probe());
            Put(table.Cell(), Probe());
            Put(table.Cell(), Probe());
        });

        var wideCalls = ElementCanvas.Draw(Build(wide), Space).Calls;
        var tallCalls = ElementCanvas.Draw(Build(tall), Space).Calls;

        Assert.Equal([(0.0, 415.0), (415, 80)], wideCalls.Select(call => (call.X, call.Width)));
        Assert.Equal(20, tallCalls[0].Height);
    }

    // The footer comes first and the header last: each section is placed as the docs say, whatever the order of the calls.
    [Fact]
    public void HeaderAndFooterRowsAreBuilt()
    {
        var root = new ContainerSlot();
        root.Table(table =>
        {
            table.Columns(columns => columns.Fixed(100));
            table.Footer(footer => Put(footer.Cell(), Probe(5)));
            Put(table.Cell(), Probe(20));
            table.Header(header => Put(header.Cell(), Probe(10)));
        });

        var (measurement, calls) = ElementCanvas.Draw(Build(root), Space);

        Assert.Equal(35, measurement.Size.Height);
        Assert.Equal([(0.0, 10.0), (10, 20), (30, 5)], calls.Select(call => (call.Y, call.Height)));
    }

    [Fact]
    public void HeaderAndFooterComeAfterTheColumnsAndOnce()
    {
        new ContainerSlot().Table(table =>
        {
            var earlyHeader = Assert.Throws<InvalidOperationException>(() => table.Header(_ => { }));
            var earlyFooter = Assert.Throws<InvalidOperationException>(() => table.Footer(_ => { }));
            table.Columns(columns => columns.Flex());
            InvalidOperationException? nested = null;
            table.Header(_ => nested = Assert.Throws<InvalidOperationException>(() => table.Header(_ => { })));
            var secondHeader = Assert.Throws<InvalidOperationException>(() => table.Header(_ => { }));
            table.Footer(_ => { });
            var secondFooter = Assert.Throws<InvalidOperationException>(() => table.Footer(_ => { }));

            Assert.Equal("A table's columns come first: call Columns before Header.", earlyHeader.Message);
            Assert.Equal("A table's columns come first: call Columns before Footer.", earlyFooter.Message);
            Assert.Equal("A table's header is set once.", nested!.Message);
            Assert.Equal("A table's header is set once.", secondHeader.Message);
            Assert.Equal("A table's footer is set once.", secondFooter.Message);
        });
    }

    [Fact]
    public void SpansAreChecked()
    {
        new ContainerSlot().Table(table =>
        {
            table.Columns(columns => columns.Flex().Flex().Flex());
            CheckSpans((columnSpan, rowSpan) => table.Cell(columnSpan, rowSpan));
            table.Header(header => CheckSpans((columnSpan, rowSpan) => header.Cell(columnSpan, rowSpan)));
            table.Footer(footer => CheckSpans((columnSpan, rowSpan) => footer.Cell(columnSpan, rowSpan)));
        });
    }

    // A row span of int.MaxValue reaches the end of the table, and one over every column leaves the next cell no place.
    [Fact]
    public void ACellWithNoPlaceLeftFailsTheDocument()
    {
        var document = Document.Create(document => document.Page(page => page.Content().Table(table =>
        {
            table.Columns(columns => columns.Flex().Flex());
            table.Cell(columnSpan: 2, rowSpan: int.MaxValue);
            table.Cell();
        })));

        var error = Assert.Throws<InvalidOperationException>(document.ToBytes);

        Assert.Equal("A table cell has no free place: row spans that reach the end of the table take the columns it needs.", error.Message);
    }

    [Fact]
    public void NullSectionCallbacksThrow()
    {
        new ContainerSlot().Table(table =>
        {
            table.Columns(columns => columns.Flex());
            Assert.Throws<ArgumentNullException>(() => table.Header(null!));
            Assert.Throws<ArgumentNullException>(() => table.Footer(null!));
        });
    }

    [Fact]
    public void AnEmptyHeaderIsNoHeader()
    {
        var root = new ContainerSlot();
        root.Table(table =>
        {
            table.Columns(columns => columns.Fixed(100));
            table.Header(_ => { });
            Put(table.Cell(), Probe(20));

            Assert.Throws<InvalidOperationException>(() => table.Header(_ => { }));
        });

        var (measurement, calls) = ElementCanvas.Draw(Build(root), Space);

        Assert.Equal(20, measurement.Size.Height);
        Assert.Equal(0, Assert.Single(calls).Y);
    }

    [Fact]
    public void ASectionBuilderKeptAfterItsCallbackStillTakesCells()
    {
        TableSectionBuilder? kept = null;
        var root = new ContainerSlot();
        root.Table(table =>
        {
            table.Columns(columns => columns.Fixed(100));
            table.Header(header => kept = header);
            Put(table.Cell(), Probe(20));
        });

        Put(kept!.Cell(), Probe(10));
        var calls = ElementCanvas.Draw(Build(root), Space).Calls;

        Assert.Equal([(0.0, 10.0), (10, 20)], calls.Select(call => (call.Y, call.Height)));
    }

    // The header shows the page count, so the engine runs its passes to find it (L-04), and each page's header must show it.
    [Fact]
    public void APageCountInAHeaderShowsTheTotal()
    {
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts));
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.Margin(20, Unit.Millimetre);
                page.Content().Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    table.Header(header => header.Cell().Text(text =>
                    {
                        text.Span("Page ");
                        text.PageNumber();
                        text.Span(" of ");
                        text.PageCount();
                    }));
                    for (var i = 1; i <= 90; i++)
                    {
                        table.Cell().Text($"Row {i:00}");
                    }
                });
            });
        });
        var path = GeneratedFiles.Save(document.ToBytes());

        var pages = int.Parse(Poppler.Info(path)["Pages"], CultureInfo.InvariantCulture);
        var texts = Poppler.ExtractText(path).Split('\f');

        Assert.True(pages > 1);
        for (var page = 1; page <= pages; page++)
        {
            var heading = $"Page {page} of {pages}";
            var text = texts[page - 1];
            var at = text.IndexOf(heading, StringComparison.Ordinal);
            Assert.True(at >= 0, $"Page {page} doesn't show \"{heading}\".");
            Assert.Equal(-1, text.IndexOf(heading, at + 1, StringComparison.Ordinal));
        }
    }

    /// <summary>Checks that <paramref name="cell"/> throws for spans out of their ranges, in a table of three columns.</summary>
    private static void CheckSpans(Func<int, int, IContainer> cell)
    {
        foreach (var columnSpan in new[] { 0, 4 })
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => cell(columnSpan, 1));
            Assert.Equal("columnSpan", error.ParamName);
            Assert.StartsWith("A cell's column span is from 1 to the table's 3 columns.", error.Message, StringComparison.Ordinal);
        }

        var rows = Assert.Throws<ArgumentOutOfRangeException>(() => cell(1, 0));
        Assert.Equal("rowSpan", rows.ParamName);
        Assert.StartsWith("A cell's row span is 1 or more.", rows.Message, StringComparison.Ordinal);
    }

    /// <summary>Runs <paramref name="check"/> in a table's Columns callback, and adds a column so the call succeeds.</summary>
    private static void Columns(Action<TableColumnsBuilder> check) =>
        new ContainerSlot().Table(table => table.Columns(columns =>
        {
            check(columns);
            columns.Flex();
        }));

    private static SpaceProbe Probe(double height = 10) => new("Probe", 10, height, Blue);

    private static void Put(IContainer container, Element element) => ((ContainerSlot)container).Set(new ElementNode(element));

    private static Element Build(ContainerSlot root) => root.Build(new BuildContext(new TextStyle(), new FontRegistry()));
}
