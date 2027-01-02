using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// An item of a wrap and an element in a line of text are measured in an unbounded height, and drawn in the height they
// measured (IE-01). An element that fills a bounded height then took what is below it, and that was lost without an
// error (#285). The page is A4 with margins of 50.
public sealed class OwnHeightDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    public static TheoryData<string, string, bool> Fillers()
    {
        var data = new TheoryData<string, string, bool>();
        foreach (var filler in new[] { "wrap", "row", "table", "contents", "ratio", "image" })
        {
            foreach (var stack in new[] { "column", "list", "table", "spanned" })
            {
                data.Add(filler, stack, false);
                data.Add(filler, stack, true);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Fillers))]
    public void WhatIsBelowAnElementThatFillsItsHeightIsThere(string filler, string stack, bool inText)
    {
        var path = Save(
            content => Put(content, inText, item => Stack(item, stack, top => Fill(top, filler), below => below.Text("below"))));

        Assert.Equal(["top", .. Filled(filler), "below", "next"], Words(path));
    }

    // A box in the wrap, a row with a taller item beside it and a padding each pass the height on.
    [Theory]
    [InlineData("row")]
    [InlineData("layers")]
    [InlineData("padding")]
    [InlineData("wrap")]
    [InlineData("columns")]
    [InlineData("shrink")]
    [InlineData("turned")]
    public void AColumnInsideAnotherElementKeepsItsItems(string outer)
    {
        var path = Save(content => content.Wrap(wrap => Outer(wrap.Item(), outer, inner => inner.Column(column =>
        {
            Fill(column.Item(), "wrap");
            column.Item().Text("below");
            Fill(column.Item(), "image");
            column.Item().Text("last");
        }))));

        Assert.Equal(["top", "a", "b", "below", "last", "next"], Words(path));
    }

    // "top" and its line end at 63.62, and the turned wrap is 70 high, as its items are wide.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatIsBelowStandsWhereItWasMeasured(bool inText)
    {
        var path = Save(content => Put(content, inText, item => item.Column(column =>
        {
            column.Item().TurnLeft().Wrap(wrap =>
            {
                wrap.Item().Width(30).Height(10);
                wrap.Item().Width(40).Height(10);
            });
            column.Item().Text("below");
        })));

        var words = Poppler.Words(path, 1).ToDictionary(word => word.Text, word => word.YMin);
        Assert.Equal(13.62 + 70, words["below"] - words["top"], 0.01);
    }

    // Only what has no room in a height gets its own. In the height of 100 the wrap's line still starts at the foot.
    [Fact]
    public void AHeightThatIsSetIsStillFilled()
    {
        var path = Save(content => content.Wrap(wrap => wrap.Item().Column(column =>
        {
            column.Item().TurnLeft().Wrap(inner => inner.Item().Width(70).Height(10));
            column.Item().Text("below");
            column.Item().Height(100).TurnLeft().Wrap(inner => inner.Item().Text("a"));
        })));

        var words = Poppler.Words(path, 1).ToDictionary(word => word.Text, word => word);
        Assert.Equal(words["top"].YMin + 13.62 + 70, words["below"].YMin, 0.01);
        Assert.Equal(words["below"].YMin + 13.62 + 100, words["a"].YMax, 0.01);
    }

    // The same where a column, a list or a table stands in between, as it was measured.
    [Theory]
    [InlineData("column")]
    [InlineData("list")]
    [InlineData("table")]
    public void AHeightThatIsSetIsFilledThroughAStack(string stack)
    {
        static void Picture(IContainer container) => container.Image(TestImages.Bytes("rgb.jpg"), ImageFit.Stretch);

        var path = Save(content => content.Wrap(wrap => wrap.Item().Column(column =>
        {
            column.Item().TurnLeft().Wrap(inner => inner.Item().Width(70).Height(10));
            column.Item().Text("below");
            var box = column.Item().Height(100).Width(50);
            switch (stack)
            {
                case "column":
                    box.Column(inner => Picture(inner.Item()));
                    break;
                case "list":
                    box.List(list => Picture(list.Item()));
                    break;
                default:
                    box.Table(table =>
                    {
                        table.Columns(columns => columns.Flex());
                        Picture(table.Cell());
                    });
                    break;
            }

            column.Item().MaxHeight(80).Column(inner => inner.Item().TurnLeft().Wrap(turned => turned.Item().Text("a")));
            column.Item().Text("last");
        })));

        var words = Poppler.Words(path, 1).ToDictionary(word => word.Text, word => word);
        Assert.Equal(words["below"].YMin + 13.62 + 100 + 80, words["a"].YMax, 0.01);
        Assert.Equal(words["below"].YMin + 13.62 + 100 + 80, words["last"].YMin, 0.01);
        Assert.Equal(words["last"].YMin + 13.62, words["next"].YMin, 0.01);
        Assert.Equal(32 * 72 / 100.0, Assert.Single(Poppler.ListImages(path)).YPpi, 1.0);
    }

    // The text is higher than the picture. At the row's height the turned picture would be wider than it was measured, and the
    // text narrower, so it needed a line more than it had room for.
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ATextBesideATurnedPictureIsWhole(bool inText, bool inColumn)
    {
        string[] words = [.. Enumerable.Range(1, 120).Select(number => $"w{number}")];
        void Beside(IContainer container) => container.Row(row =>
        {
            row.Spacing(5);
            row.Flex().Text(string.Join(' ', words));
            row.Auto().TurnRight().Image(TestImages.Bytes("rgb.jpg"));
        });

        var path = Save(content => Put(content, inText, item =>
        {
            if (inColumn)
            {
                item.Column(column =>
                {
                    column.Item().Text("first");
                    Beside(column.Item());
                });
            }
            else
            {
                Beside(item);
            }
        }));

        string[] first = inColumn ? ["first"] : [];
        Assert.Equal(["top", .. first, .. words, "next"], Words(path));
        Assert.Equal(72, Assert.Single(Poppler.ListImages(path)).XPpi);
    }

    // The header and the footer are measured and drawn apart from the rows, each as high as its own rows. The picture is 40 high.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATablesHeaderAndFooterKeepTheirRowsHeights(bool inText)
    {
        static void Picture(IContainer cell) => cell.Image(TestImages.Bytes("rgb.jpg"), ImageFit.Stretch);

        var path = Save(content => Put(content, inText, item => item.Width(60).Table(table =>
        {
            table.Columns(columns => columns.Flex());
            table.Header(header =>
            {
                Picture(header.Cell());
                header.Cell().Text("name");
            });
            table.Cell().Text("bolt");
            table.Footer(footer =>
            {
                Picture(footer.Cell());
                footer.Cell().Text("sum");
            });
        })));

        var words = Poppler.Words(path, 1).ToDictionary(word => word.Text, word => word.YMin);
        Assert.Equal(13.62 + 40, words["name"] - words["top"], 0.01);
        Assert.Equal(13.62, words["bolt"] - words["name"], 0.01);
        Assert.Equal(13.62 + 40, words["sum"] - words["bolt"], 0.01);
        Assert.InRange(words["next"] - words["sum"], 13.61, 20);
        Assert.Equal(2, Poppler.ListImages(path).Count);
    }

    // Below the turned wrap no height is left, and a turned picture as wide as that has no size.
    [Theory]
    [InlineData("picture", false)]
    [InlineData("picture", true)]
    [InlineData("row", false)]
    [InlineData("row", true)]
    public void ATurnedPictureBelowWhatFillsTheHeightIsThere(string kind, bool inText)
    {
        var path = Save(content => Put(content, inText, item => item.Column(column =>
        {
            column.Item().TurnLeft().Wrap(wrap => wrap.Item().Text("label"));
            TurnedPicture(column.Item(), kind);
        })));

        Assert.Equal(["top", "label", "next"], Words(path));
        Assert.Equal(kind == "row" ? 2 : 1, Poppler.ListImages(path).Count);
    }

    // At a page's foot it moves on to the next page, as a picture that isn't turned does. There it is as high as the page.
    [Theory]
    [InlineData("picture")]
    [InlineData("row")]
    public void ATurnedPictureWithNoHeightLeftMovesToTheNextPage(string kind)
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().TurnLeft().Wrap(wrap => wrap.Item().Text("label"));
            TurnedPicture(column.Item(), kind);
        }));

        Assert.Equal(["top", "label"], Words(path));
        Assert.Equal(["next"], Words(path, 3));
        Assert.All(Poppler.ListImages(path), image => Assert.Equal(2, image.Page));
        Assert.Equal(kind == "row" ? 2 : 1, Poppler.ListImages(path).Count);
    }

    // At the height of the item beside it, the turned box of a ratio and the turned image are wider than their width.
    [Theory]
    [InlineData("ratio", "row")]
    [InlineData("ratio", "table")]
    [InlineData("image", "row")]
    [InlineData("image", "table")]
    public void ATurnedBoxBesideAHigherItemKeepsItsHeight(string box, string beside)
    {
        void Box(IContainer container)
        {
            if (box == "ratio")
            {
                container.Width(40).TurnLeft().AspectRatio(2).Text("a b");
            }
            else
            {
                container.Width(40).TurnRight().Image(TestImages.Bytes("rgb.jpg"));
            }
        }

        static void High(IContainer container) => container.MinHeight(300).Text("high");

        var path = Save(content => content.Wrap(wrap =>
        {
            if (beside == "row")
            {
                wrap.Item().Row(row =>
                {
                    Box(row.Auto());
                    High(row.Auto());
                });
            }
            else
            {
                wrap.Item().Table(table =>
                {
                    table.Columns(columns => columns.Fixed(50).Fixed(50));
                    Box(table.Cell());
                    High(table.Cell());
                });
            }
        }));

        // The text reads upward from the box's foot. The image has its own size at 72 pixels per inch.
        if (box == "ratio")
        {
            Assert.Equal(["top", "a", "b", "high", "next"], Words(path));
            Assert.Equal(63.62 + 80, Poppler.Words(path, 1).Single(word => word.Text == "a").YMax, 0.01);
        }
        else
        {
            Assert.Equal(["top", "high", "next"], Words(path));
            Assert.Equal((72, 72), Poppler.ListImages(path).Select(image => (image.XPpi, image.YPpi)).Single());
        }
    }

    // The box is 80 wide in its height of 40, and 2 x 40 high in the turned width of the text. On a page that is an error.
    [Theory]
    [InlineData(false, "Wrap > Item 1")]
    [InlineData(true, "Text > Inline 1")]
    public void WhatFitsInNoSizeThrows(bool inText, string place)
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => Put(content, inText, item => FitsInNoSize(item.TurnLeft()))));

        Assert.Equal(
            $"Page 1 > Content > Column > Item 2 > {place} > TurnLeft: an element in a line is drawn in the size that it measured, and it doesn't fit there. The space is 53.62 \u00D7 200 pt, and it needs 100 \u00D7 200 pt. Give each image and each AspectRatio in it a width.",
            error.Message);
    }

    // As the error says: without the width, each of them fits in no size that it measures.
    [Theory]
    [InlineData("ratio", false)]
    [InlineData("ratio", true)]
    [InlineData("image", false)]
    [InlineData("image", true)]
    public void WithAWidthItFits(string box, bool inText)
    {
        void Box(IContainer container)
        {
            if (box == "ratio")
            {
                container.AspectRatio(2).Text("box");
            }
            else
            {
                container.Image(TestImages.Bytes("rgb.jpg"));
            }
        }

        string Saved(Func<IContainer, IContainer> width) => Save(content => Put(content, inText, item => item.TurnLeft().Column(column =>
        {
            Box(width(column.Item()));
            column.Item().Text("a-caption-that-is-wider");
        })));

        var error = Assert.Throws<LayoutException>(() => Saved(item => box == "ratio" ? item.Height(20) : item));
        var path = Saved(item => item.Width(40));

        Assert.EndsWith(" Give each image and each AspectRatio in it a width.", error.Message, StringComparison.Ordinal);
        Assert.Contains("wider", Words(path));
        Assert.Equal(box == "ratio" ? 0 : 1, Poppler.ListImages(path).Count);
    }

    [Theory]
    [InlineData("column")]
    [InlineData("list")]
    [InlineData("table")]
    [InlineData("spanned")]
    public void WhatFitsInNoSizeThrowsBelowWhatFillsTheHeight(string stack)
    {
        var error = Assert.Throws<LayoutException>(() => Save(content => Put(content, inText: false, item =>
            Stack(item, stack, top => Fill(top, "wrap"), below => FitsInNoSize(below.TurnRight())))));

        Assert.StartsWith("Page 1 > Content > Column > Item 2 > Wrap > Item 1 > ", error.Message, StringComparison.Ordinal);
        Assert.Contains("an element in a line is drawn in the size that it measured, and it doesn't fit there.", error.Message, StringComparison.Ordinal);
    }

    // Content that fits whole is drawn whatever space it requires, and an element without a height has nothing to lose.
    [Fact]
    public void WhatRequiresMoreSpaceOrHasNoHeightIsDrawn()
    {
        var path = Save(content => content.Wrap(wrap =>
        {
            wrap.Item().RequireSpace(100).Text("a");
            wrap.Item().Width(0).Image(TestImages.Bytes("rgb.jpg"), ImageFit.Contain);
            wrap.Item().PaddingLeft(5).Column(column =>
            {
                column.Item().Text("b");
                column.Item().RequireSpace(100).KeepTogether().Text("below");
            });
        }));

        Assert.Equal(["top", "a", "b", "below", "next"], Words(path));
    }

    // On a page the height is the page's, so there the turned wrap takes the rest of it, as FL-02 and TR-03 have it.
    [Fact]
    public void OnAPageAnElementStillFillsTheHeight()
    {
        var path = Save(content => content.Column(column =>
        {
            Fill(column.Item(), "wrap");
            column.Item().Text("below");
        }));

        Assert.Equal(["top", "a", "b"], Words(path));
        Assert.Equal(["below", "next"], Words(path, 2));
    }

    private static void FitsInNoSize(IContainer container) => container.Column(column =>
    {
        column.Item().Height(40).AspectRatio(2).Text("box");
        column.Item().Width(200).Text("wide");
    });

    private static void TurnedPicture(IContainer container, string kind)
    {
        switch (kind)
        {
            case "picture":
                container.TurnRight().Image(TestImages.Bytes("rgb.jpg"));
                break;
            case "row":
                container.TurnLeft().Row(row =>
                {
                    row.Flex().Image(TestImages.Bytes("rgb.jpg"));
                    row.Flex().Image(TestImages.Bytes("rgb.jpg"));
                });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    private static string[] Filled(string filler) => filler switch
    {
        "image" => [],
        "contents" => ["top", "1"],
        _ => ["a", "b"],
    };

    // Each is as high as its content is wide in an unbounded height, and as high as the space in a bounded one.
    private static void Fill(IContainer container, string filler)
    {
        switch (filler)
        {
            case "wrap":
                container.TurnLeft().Wrap(wrap =>
                {
                    wrap.Spacing(5);
                    wrap.Item().Text("a");
                    wrap.Item().Text("b");
                });
                break;
            case "row":
                container.TurnRight().Row(row =>
                {
                    row.Spacing(5);
                    row.Flex().Text("a");
                    row.Flex().Text("b");
                });
                break;
            case "table":
                container.TurnLeft().Table(table =>
                {
                    table.Columns(columns =>
                    {
                        columns.Flex();
                        columns.Flex();
                    });
                    table.Cell().PaddingRight(5).Text("a");
                    table.Cell().Text("b");
                });
                break;
            case "contents":
                container.TurnLeft().TableOfContents();
                break;
            case "ratio":
                container.Width(40).TurnLeft().AspectRatio(2).Text("a b");
                break;
            default:
                container.Width(40).Image(TestImages.Bytes("rgb.jpg"), ImageFit.Stretch);
                break;
        }
    }

    private static void Stack(IContainer container, string stack, Action<IContainer> top, Action<IContainer> below)
    {
        switch (stack)
        {
            case "column":
                container.Column(column =>
                {
                    column.Spacing(3);
                    top(column.Item());
                    below(column.Item());
                });
                break;
            case "list":
                container.List(list =>
                {
                    list.Bullet("-");
                    top(list.Item());
                    below(list.Item());
                });
                break;
            case "table":
                container.Table(table =>
                {
                    table.Columns(columns => columns.Flex());
                    top(table.Cell());
                    below(table.Cell());
                });
                break;
            default:
                container.Table(table =>
                {
                    table.Columns(columns =>
                    {
                        columns.Fixed(5);
                        columns.Flex();
                    });
                    table.Cell(rowSpan: 2);
                    top(table.Cell());
                    below(table.Cell());
                });
                break;
        }
    }

    private static void Outer(IContainer container, string outer, Action<IContainer> compose)
    {
        switch (outer)
        {
            case "row":
                container.Row(row =>
                {
                    compose(row.Auto());
                    row.Auto().Height(200);
                });
                break;
            case "layers":
                container.Layers(layers => compose(layers.Main()));
                break;
            case "padding":
                compose(container.Padding(7).Border(1, Color.FromHex("#000000")));
                break;
            case "wrap":
                container.Wrap(wrap => compose(wrap.Item()));
                break;
            case "columns":
                compose(container.Width(200).Columns(2, 10));
                break;
            case "shrink":
                compose(container.ShrinkToFit());
                break;
            default:
                compose(container.TurnLeft().TurnRight());
                break;
        }
    }

    private static void Put(IContainer container, bool inText, Action<IContainer> compose)
    {
        if (inText)
        {
            container.Text(text => compose(text.Inline()));
        }
        else
        {
            container.Wrap(wrap => compose(wrap.Item()));
        }
    }

    private static List<string> Words(string path, int page = 1) =>
        [.. Regex.Split(Poppler.ExtractRawText(path, page), @"[\s.-]+").Where(word => word.Length > 0)];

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
                        column.Item().Heading("top").Text("top");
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
