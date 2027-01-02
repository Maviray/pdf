using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// A row's Auto item keeps the width that it was measured with where it is drawn (#289). In the page's height, the box of the
// ratio in the item would be half as wide as the page is high, and what is in it too high for it. So the item is 25 wide,
// and all of it fits in 110. In those 110 the box alone is 35 wide, and it does fit.
public sealed class AutoItemWidthDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    public static TheoryData<string> Places => [.. Around.Keys];

    private static readonly Dictionary<string, Func<IContainer, IContainer>> Around = new()
    {
        ["a column"] = place => place,
        ["an Auto item"] = Auto,
        ["a Flex item"] = Flex,
        ["two Auto items"] = place => Auto(Auto(place)),
        ["an alignment"] = place => place.AlignCenter(),
        ["an alignment in an Auto item"] = place => Auto(place).AlignCenter(),
        ["a column in a column"] = ColumnItem,
        ["a border"] = place => place.Padding(3).Border(1, Color.Black),
        ["a table's cell"] = Cell,
        ["a table's cell in an Auto item"] = place => Cell(Auto(place)),
        ["a KeepTogether"] = place => place.KeepTogether(),
        ["a ShrinkToFit"] = place => place.ShrinkToFit(),
        ["columns"] = place => place.Columns(2, 20),
    };

    [Theory]
    [InlineData(220)]
    [InlineData(300)]
    [InlineData(420)]
    [InlineData(720)]
    public void AllOfTheItemIsThereOnAPageOfAnyHeight(int height)
    {
        AssertAllThere(Save(content => Item(Auto(content)), height));
    }

    [Theory]
    [MemberData(nameof(Places))]
    public void AllOfTheItemIsThereIn(string place)
    {
        AssertAllThere(Save(content => Item(Auto(Around[place](content))), 300));
    }

    // The page is measured in its greatest height, and drawn in the height that its content takes. There the row fits in
    // full with a wider box too, but higher, and then nothing is left for what is below it.
    [Fact]
    public void WhatIsBelowTheItemIsThereOnAPageOfItsOwnHeight()
    {
        var path = Save(
            content => Auto(content).Column(item =>
            {
                item.Item().Width(25).Height(40).Text("first");
                item.Item().AspectRatio(0.5f).MaxHeight(30).AspectRatio(2).Text("mid");
            }),
            300,
            autoHeight: true);

        Assert.Equal(["first", "mid", "next"], Words(path));
    }

    [Fact]
    public void WhatIsBesideTheItemIsThereToo()
    {
        var path = Save(
            content => content.Row(row =>
            {
                Item(row.Auto());
                row.Flex().Text("beside");
                Item(row.Auto());
            }),
            300);

        Assert.Equal(["beside", "first", "first", "last", "last", "mid", "mid", "next"], Words(path).Order(StringComparer.Ordinal));
    }

    // The last block is 40 and 50 below the first, as the box is 25 wide and 50 high.
    private static void AssertAllThere(string path)
    {
        Assert.Equal(["first", "mid", "last", "next"], Words(path));
        var words = Poppler.Words(path, 1);
        Assert.Equal((words[0].XMin, words[0].YMin + 90), (words[2].XMin, words[2].YMin));
    }

    private static void Item(IContainer container) => container.Column(item =>
    {
        item.Item().Width(25).Height(40).Text("first");
        item.Item().AspectRatio(0.5f).MaxHeight(30).AspectRatio(2).Text("mid");
        item.Item().Width(25).Height(20).Text("last");
    });

    private static IContainer Auto(IContainer container)
    {
        IContainer? item = null;
        container.Row(row => item = row.Auto());
        return item!;
    }

    private static IContainer Flex(IContainer container)
    {
        IContainer? item = null;
        container.Row(row => item = row.Flex());
        return item!;
    }

    private static IContainer ColumnItem(IContainer container)
    {
        IContainer? item = null;
        container.Column(column =>
        {
            item = column.Item();
            column.Item().Height(10);
        });
        return item!;
    }

    private static IContainer Cell(IContainer container)
    {
        IContainer? cell = null;
        container.Table(table =>
        {
            table.Columns(columns => columns.Flex());
            cell = table.Cell();
        });
        return cell!;
    }

    private static List<string> Words(string path) =>
        [.. Regex.Split(Poppler.ExtractRawText(path, 1), @"\s+").Where(word => word.Length > 0)];

    private static string Save(Action<IContainer> compose, int pageHeight, bool autoHeight = false, [CallerMemberName] string name = "")
    {
        var path = GeneratedFiles.Save(
            Document.Create(document =>
            {
                document.Settings(settings => settings.Fonts(Fonts).Deterministic());
                document.Page(page =>
                {
                    page.Size(280, pageHeight);
                    page.Margin(10);
                    if (autoHeight)
                    {
                        page.AutoHeight();
                    }

                    page.DefaultTextStyle(style => style.FontSize(8));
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
