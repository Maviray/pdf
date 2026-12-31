using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Skill;

// The samples of the skill's page on layout, and what the page says about them.
public sealed class LayoutSamplesTests
{
    private const double Margin = 40;

    [Fact]
    public void EachPageSetHasItsOwnSize()
    {
        var path = SampleDocument.Save(document =>
        {
            // skill begin: page-sets
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.MarginVertical(20, Unit.Millimetre);
                page.MarginLeft(25, Unit.Millimetre);
                page.MarginRight(20, Unit.Millimetre);
                page.Content().Text("A letter");
            });
            document.Page(page =>
            {
                page.Size(PageSize.A4.Landscape());
                page.Margin(15, Unit.Millimetre);
                page.Content().Text("A wide table");
            });
            document.Page(page =>
            {
                page.Size(80, 297, Unit.Millimetre);
                page.AutoHeight();
                page.Margin(5, Unit.Millimetre);
                page.Content().Text("A receipt, as tall as its content");
            });
            // skill end: page-sets
        });

        var boxes = Poppler.MediaBoxes(path);
        Assert.Equal(3, boxes.Count);
        Assert.Equal((595.28, 841.89), (Math.Round(boxes[0].Width, 2), Math.Round(boxes[0].Height, 2)));
        Assert.Equal((841.89, 595.28), (Math.Round(boxes[1].Width, 2), Math.Round(boxes[1].Height, 2)));
        Assert.Equal(226.77, Math.Round(boxes[2].Width, 2));
        Assert.InRange(boxes[2].Height, 30, 80);
        Assert.Equal(25 * 72 / 25.4, SampleDocument.LeftOf(path, "A"), 1.0);
    }

    [Fact]
    public void ItemsStandWhereTheRowPutsThem()
    {
        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: rows-and-columns
            container.Column(column =>
            {
                column.Spacing(8);
                column.Item().Row(row =>
                {
                    row.Spacing(12);
                    row.Fixed(90).Text("Fixed: 90 wide");
                    row.Flex(2).Text("Flex(2): two thirds of the rest");
                    row.Flex().Text("Flex(): one third");
                });
                column.Item().HorizontalLine(0.5, Color.FromHex("#999999"));
                column.Item().Background(Color.FromHex("#EEF2F7")).Padding(8).Text("Boxed: colour under the padding");
                column.Item().AlignRight().Width(150).Text("Right: a box of 150");
            });
            // skill end: rows-and-columns
        });

        var rest = PageSize.A5.Width - (2 * Margin) - 90 - (2 * 12);
        Assert.Equal(Margin, SampleDocument.LeftOf(path, "Fixed:"), 1.0);
        Assert.Equal(Margin + 90 + 12, SampleDocument.LeftOf(path, "Flex(2):"), 1.0);
        Assert.Equal(Margin + 90 + 12 + (rest * 2 / 3) + 12, SampleDocument.LeftOf(path, "Flex():"), 1.0);
        Assert.Equal(Margin + 8, SampleDocument.LeftOf(path, "Boxed:"), 1.0);
        Assert.Equal(PageSize.A5.Width - Margin - 150, SampleDocument.LeftOf(path, "Right:"), 1.0);
    }

    [Fact]
    public void TheTablesHeaderIsOnEachPage()
    {
        var lines = Enumerable.Range(1, 40).Select(number => (Number: number, Item: $"Part {number}", Amount: number * 10m)).ToList();

        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: table
            container.Table(table =>
            {
                table.Columns(columns => columns.Fixed(40).Flex().Fixed(80));
                table.Header(header =>
                {
                    HeaderCell(header.Cell()).Text("No.");
                    HeaderCell(header.Cell()).Text("Item");
                    HeaderCell(header.Cell()).AlignRight().Text("Amount");
                });
                foreach (var (number, item, amount) in lines)
                {
                    var fill = number % 2 == 0 ? Color.FromHex("#F2F2F2") : Color.White;
                    BodyCell(table.Cell(), fill).Text($"{number}");
                    BodyCell(table.Cell(), fill).Text(item);
                    BodyCell(table.Cell(), fill).AlignRight().Text($"{amount:N2}");
                }

                BodyCell(table.Cell(columnSpan: 2), Color.White).Text("Total").Bold();
                BodyCell(table.Cell(), Color.White).AlignRight().Text($"{lines.Sum(line => line.Amount):N2}").Bold();
            });

            static IContainer HeaderCell(IContainer cell) => cell.BorderBottom(1, Color.Black).PaddingVertical(4);
            static IContainer BodyCell(IContainer cell, Color fill) => cell.Background(fill).PaddingVertical(3);
            // skill end: table
        });

        var pages = SampleDocument.Pages(path);
        Assert.Equal(2, pages.Count);
        Assert.All(pages, page => Assert.StartsWith("No. Item Amount", page, StringComparison.Ordinal));
        Assert.EndsWith($"Total {8200m:N2}", pages[1], StringComparison.Ordinal);
    }

    [Fact]
    public void AListIsNumberedAndNested()
    {
        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: lists
            container.List(list =>
            {
                list.Numbered();
                list.Spacing(4);
                list.Item().Text("Check the order number.");
                list.Item().Column(item =>
                {
                    item.Item().Text("Compare the two addresses:");
                    item.Item().List(inner =>
                    {
                        inner.Item().Text("where the invoice goes");
                        inner.Item().Text("where the parcel goes");
                    });
                });
                list.Item().Text("Sign, and send it back.");
            });
            // skill end: lists
        });

        Assert.Equal(
            "1. Check the order number. 2. Compare the two addresses: \u2022 where the invoice goes \u2022 where the parcel goes 3. Sign, and send it back.",
            Assert.Single(SampleDocument.Pages(path), page => page.Length > 0));
    }

    [Fact]
    public void AKeptBlockIsOnOnePage()
    {
        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: keep-together
            container.Column(column =>
            {
                column.Item().Height(460).Text("What stands before");
                column.Item().KeepTogether().Column(block =>
                {
                    block.Item().Text("Signed in London, 24 November 2026");
                    block.Item().Height(60);
                    block.Item().Text("Name and signature");
                });
                column.Item().PageBreak();
                column.Item().RequireSpace(60).Column(chapter =>
                {
                    chapter.Item().Text("Terms").FontSize(14).Bold();
                    chapter.Item().Text("At least 60 points of heading and text are on the heading's page.");
                });
            });
            // skill end: keep-together
        });

        var pages = SampleDocument.Pages(path);
        Assert.Equal(["What stands before", "Signed in London, 24 November 2026 Name and signature"], pages.Take(2));
        Assert.StartsWith("Terms At least 60 points", pages[2], StringComparison.Ordinal);
    }

    [Fact]
    public void AComponentIsComposedInPlace()
    {
        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: component-use
            container.Component(new AddressBlock("Example Ltd", "1 High Street", "London"));
            // skill end: component-use
        });

        Assert.Equal(["Example Ltd 1 High Street London"], SampleDocument.Pages(path));
    }

    [Fact]
    public void ConditionsPickThePages()
    {
        var path = SampleDocument.Save(document => document.Page(page =>
        {
            page.Size(PageSize.A5);

            // skill begin: page-conditions
            page.Header().Column(header =>
            {
                header.Item().ShowWhen(info => info.IsFirst).Text("Example Ltd").FontSize(20).Bold();
                header.Item().ShowWhen(info => !info.IsFirst).Text("Invoice 2026-0042, continued");
            });
            page.Footer().ShowWhen(info => info.IsLast).Text("Thank you for your order.");
            // skill end: page-conditions
            page.Content().Column(column =>
            {
                column.Item().Text("one");
                column.Item().PageBreak();
                column.Item().Text("two");
            });
        }));

        Assert.Equal(
            ["Example Ltd one", "Invoice 2026-0042, continued two Thank you for your order."],
            SampleDocument.Pages(path));
    }

    [Fact]
    public void TheSubtotalGoesFromPageToPage()
    {
        var lines = Enumerable.Range(1, 40).Select(number => (Item: $"Part {number}", Amount: 100m)).ToList();

        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: running-subtotal-use
            container.Table(table =>
            {
                table.Columns(columns => columns.Flex().Fixed(90));
                table.Header(header =>
                {
                    header.Cell().Text("Item").Bold();
                    header.Cell().AlignRight().Text("Amount").Bold();
                    header.Cell(columnSpan: 2).ShowWhen(page => !page.IsFirst).Component(new BroughtForward());
                });
                table.Footer(footer => footer.Cell(columnSpan: 2).BorderTop(1, Color.Black).Component(new CarriedForward()));
                foreach (var (item, amount) in lines)
                {
                    table.Cell().Text(item);
                    table.Cell().AlignRight().Tally("net", amount).Text($"{amount:N2}");
                }
            });
            // skill end: running-subtotal-use
        });

        var pages = SampleDocument.Pages(path);
        Assert.Equal(2, pages.Count);
        var first = pages[0].Split("Part ").Length - 1;
        Assert.InRange(first, 1, 39);
        Assert.EndsWith($"Carried forward {first * 100m:N2}", pages[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Brought forward", pages[0], StringComparison.Ordinal);
        Assert.StartsWith($"Item Amount Brought forward {first * 100m:N2} Part {first + 1}", pages[1], StringComparison.Ordinal);
        Assert.EndsWith($"Total {4000m:N2}", pages[1], StringComparison.Ordinal);
    }

    [Fact]
    public void TheWatermarkIsOnEachPage()
    {
        var path = SampleDocument.Save(document => document.Page(page =>
        {
            page.Size(PageSize.A5);

            // skill begin: watermark
            page.Background().AlignMiddle().AlignCenter().Rotate(-45).Text("DRAFT").FontSize(96).FontColor(Color.FromHex("#E5E5E5"));
            // skill end: watermark
            page.Content().Column(column =>
            {
                column.Item().Text("one");
                column.Item().PageBreak();
                column.Item().Text("two");
            });
        }));

        Assert.Equal(["DRAFTone", "DRAFTtwo"], new[] { 1, 2 }.Select(page => string.Concat(Poppler.ExtractRawText(path, page).Split())));
    }

    [Fact]
    public void TextRunsFromColumnToColumn()
    {
        var text = string.Concat(Enumerable.Repeat(SampleDocument.Terms, 12));

        var path = SampleDocument.SaveContent(container =>
        {
            // skill begin: columns
            container.Columns(2, gap: 18).Text(text);
            // skill end: columns
        });

        var width = (PageSize.A5.Width - (2 * Margin) - 18) / 2;
        var lefts = Poppler.Words(path, 1).Select(word => word.XMin).ToList();
        Assert.Equal(Margin, lefts.Min(), 1.0);
        Assert.DoesNotContain(Poppler.Words(path, 1), word => word.XMax > Margin + width + 1 && word.XMin < Margin + width + 17);
        Assert.Contains(lefts, left => Math.Abs(left - (Margin + width + 18)) < 1);
    }

    // skill begin: component
    sealed class AddressBlock(string name, string street, string city) : IComponent
    {
        public void Compose(IContainer container) => container.Column(column =>
        {
            column.Item().Text(name).Bold();
            column.Item().Text(street);
            column.Item().Text(city);
        });
    }
    // skill end: component

    // skill begin: running-subtotal
    sealed class BroughtForward : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Row(row =>
        {
            row.Flex().Text("Brought forward");
            row.Auto().Text($"{page.TallyBefore("net"):N2}");
        });
    }

    sealed class CarriedForward : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Row(row =>
        {
            row.Flex().Text(page.IsLast ? "Total" : "Carried forward");
            row.Auto().Text($"{page.TallyBefore("net") + page.Tally("net"):N2}");
        });
    }
    // skill end: running-subtotal
}
