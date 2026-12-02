using System.Globalization;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Elements;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Layout;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Fluent;

// The Table call of TB-01: its columns first and once, then its cells in reading order, with the checks at the call.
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

    /// <summary>Runs <paramref name="check"/> in a table's Columns callback, and adds a column so the call succeeds.</summary>
    private static void Columns(Action<TableColumnsBuilder> check) =>
        new ContainerSlot().Table(table => table.Columns(columns =>
        {
            check(columns);
            columns.Flex();
        }));

    private static SpaceProbe Probe() => new("Probe", 10, 10, Blue);

    private static void Put(IContainer container, Element element) => ((ContainerSlot)container).Set(new ElementNode(element));

    private static Element Build(ContainerSlot root) => root.Build(new BuildContext(new TextStyle(), new FontRegistry()));
}
