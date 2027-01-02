using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// A ShrinkToFit that is drawn at the size it measured, as an alignment, a row's Auto item and a column draw it, keeps its
// scale and all its content (#281). The page is A4 with margins of 50, so 495.28 wide and 741.89 high inside.
public sealed class ShrinkToFitDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    public static TheoryData<string, string> PlacesAndBlocks()
    {
        var data = new TheoryData<string, string>();
        foreach (var place in new[] { "Center", "Right", "Middle", "Auto", "CenterInAuto" })
        {
            foreach (var block in new[] { "Row", "Table", "Wrap", "Columns" })
            {
                data.Add(place, block);
            }
        }

        return data;
    }

    // Each block is 900 high, and fails where it is narrower than its widths.
    [Theory]
    [MemberData(nameof(PlacesAndBlocks))]
    public void ABlockOfFixedWidthsIsShrunk(string place, string block)
    {
        var path = Save(content => Fill(In(content, place).ShrinkToFit(), block), $"{nameof(ABlockOfFixedWidthsIsShrunk)}{place}{block}");

        Assert.Equal(["Name", "Value"], Words(path, 1));
        Assert.Equal(["next"], Words(path, 2));
    }

    // Not in an Auto item: its width is unbounded, so nothing is too wide for it.
    [Theory]
    [InlineData("")]
    [InlineData("Center")]
    public void ARowWiderThanItsSpaceIsShrunk(string place)
    {
        var path = Save(content => In(content, place).ShrinkToFit().Row(row =>
        {
            row.Fixed(400).Text("Name");
            row.Fixed(300).Text("Value");
        }));

        Assert.Equal(["Name", "Value", "next"], Words(path, 1));
    }

    // Until #281 only the first 114 of 240 numbers were drawn, without an error.
    [Theory]
    [InlineData("")]
    [InlineData("Center")]
    [InlineData("Auto")]
    public void ATextInAPaddedBoxOfARatioIsThereInFull(string place)
    {
        var numbers = Enumerable.Range(1, 240).Select(number => $"{number}").ToList();

        var path = Save(content =>
            In(content, place).MaxWidth(150).MaxHeight(300).ShrinkToFit().Padding(10).AspectRatio(0.7).Text(string.Join(' ', numbers)));

        Assert.Equal([.. numbers, "next"], Words(path, 1));
    }

    // A row draws its items at its own height, 185. In a wrap and in a line of text it asked them in an unbounded one, where
    // the turned box took 180. At 185 it would be wider than its item at every scale.
    [Theory]
    [InlineData("WrapItem")]
    [InlineData("Inline")]
    public void AnItemLowerThanItsRowIsDrawnAsItMeasured(string place)
    {
        var path = Save(content => In(content, place).Row(row =>
        {
            row.Fixed(120).ShrinkToFit().TurnLeft().AspectRatio(1.5).Text("Photo");
            row.Fixed(60).Height(185).Text("Side");
        }));

        Assert.Equal(["Photo", "Side", "next"], Words(path, 1).Order(StringComparer.Ordinal));
    }

    // Neither place bounds the height, which is the width of the turned box.
    [Theory]
    [InlineData("WrapItem")]
    [InlineData("Inline")]
    public void ATurnedBoxInAnUnboundedHeightIsShrunk(string place)
    {
        var path = Save(content =>
            In(content, place).MaxWidth(70).ShrinkToFit().Padding(17).TurnLeft().AspectRatio(0.33).Width(72).Height(120).Text("Photo"));

        Assert.Equal(["Photo", "next"], Words(path, 1).Order(StringComparer.Ordinal));
    }

    // An alignment and an Auto item draw the column at its own width. Until #286 the small text found another scale there, was
    // higher than it measured, and "last" was lost without an error.
    [Theory]
    [InlineData("")]
    [InlineData("Center")]
    [InlineData("Right")]
    public void AnItemBelowAShrunkTextWithAnElementInALineIsThere(string place)
    {
        var words = Enumerable.Range(1, 40).Select(number => $"word{number}").ToList();

        var path = Save(content => In(content, place).MaxWidth(380).Column(column =>
        {
            column.Item().MaxHeight(20).ShrinkToFit().Text(text =>
            {
                text.Span("Note: ");
                text.Inline().Text(string.Join(' ', words));
                text.Span(" End.");
            });
            column.Item().Text("last");
        }));

        var all = words.Concat(["Note:", "End.", "last", "next"]).Order(StringComparer.Ordinal);
        Assert.Equal(all, Words(path, 1).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Center")]
    [InlineData("Right")]
    [InlineData("Auto")]
    [InlineData("CenterInAuto")]
    public void AnItemBelowAShrinkToFitInAnotherIsThere(string place)
    {
        var path = Save(content => In(content, place).Column(column =>
        {
            column.Item().MaxHeight(57).ShrinkToFit().Column(inner =>
            {
                inner.Spacing(3);
                inner.Item().MaxHeight(20).ShrinkToFit().Width(39).Height(34).Text("Photo");
                inner.Item().Width(18).Height(47).Text("ID");
            });
            column.Item().Text("last");
        }));

        Assert.Equal(["Photo", "ID", "last", "next"], Words(path, 1));
    }

    // An Auto item is measured in an unbounded width first, so it takes other blocks than an alignment to lose the item.
    [Theory]
    [InlineData("Auto")]
    [InlineData("CenterInAuto")]
    public void AnItemBelowARowOfShrinkToFitsInAnotherIsThereInAnAutoItem(string place)
    {
        var path = Save(content => In(content, place).Column(column =>
        {
            column.Item().MaxWidth(25).ShrinkToFit().Column(inner =>
            {
                inner.Item().ShrinkToFit().Width(5).Height(50);
                inner.Item().Row(row =>
                {
                    row.Auto().ShrinkToFit().Width(40).Height(5);
                    row.Flex().ShrinkToFit().Width(25).Height(5);
                });
            });
            column.Item().Text("last");
        }));

        Assert.Equal(["last", "next"], Words(path, 1));
    }

    private static IContainer In(IContainer content, string place)
    {
        switch (place)
        {
            case "":
                return content;
            case "Center":
                return content.AlignCenter();
            case "Right":
                return content.AlignRight();
            case "Middle":
                return content.AlignMiddle();
            case "WrapItem":
                IContainer? wrapped = null;
                content.Wrap(wrap => wrapped = wrap.Item());
                return wrapped!;
            case "Inline":
                IContainer? inline = null;
                content.Text(text => inline = text.Inline());
                return inline!;
            default:
                IContainer? item = null;
                content.Row(row => item = row.Auto());
                return place == "Auto" ? item! : item!.AlignCenter();
        }
    }

    private static void Fill(IContainer container, string block)
    {
        switch (block)
        {
            case "Row":
                container.Row(row =>
                {
                    row.Fixed(100).Height(900).Text("Name");
                    row.Fixed(60).Text("Value");
                });
                break;
            case "Table":
                container.Table(table =>
                {
                    table.Columns(columns =>
                    {
                        columns.Fixed(100);
                        columns.Fixed(60);
                    });
                    table.Cell().Height(900).Text("Name");
                    table.Cell().Text("Value");
                });
                break;
            case "Wrap":
                container.Wrap(wrap =>
                {
                    wrap.Item().Width(160).Height(900).Text("Name");
                    wrap.Item().Text("Value");
                });
                break;
            default:
                container.Width(160).Columns(1).Row(row =>
                {
                    row.Fixed(100).Height(900).Text("Name");
                    row.Fixed(60).Text("Value");
                });
                break;
        }
    }

    private static List<string> Words(string path, int page) =>
        [.. Regex.Split(Poppler.ExtractRawText(path, page), @"\s+").Where(word => word.Length > 0)];

    private static string Save(Action<IContainer> compose, [CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.Save(
            Document.Create(document =>
            {
                document.Settings(settings => settings.Fonts(Fonts).Deterministic());
                document.Page(page =>
                {
                    page.Margin(50);
                    page.DefaultTextStyle(style => style.FontSize(10));
                    page.Content().Column(column =>
                    {
                        compose(column.Item());
                        column.Item().Text("next");
                    });
                });
            }).ToBytes(),
            name: name);
        Qpdf.Check(path);
        return path;
    }
}
