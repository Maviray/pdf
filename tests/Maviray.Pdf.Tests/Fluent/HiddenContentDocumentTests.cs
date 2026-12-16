using System.Globalization;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Content hidden inside a heading, section, tally or link (spec MN-01): a ShowWhen that hides it counts through every
// element that holds one child, and the search stops at an element of several children. The pages are A4 with 50 pt
// margins. A theory's files are named short, as Link-Padding.pdf, to keep their paths under Windows' 260 characters.
public sealed class HiddenContentDocumentTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    // The elements of one child that MN-01 names, a default text style, which builds none, and a ShowWhen that shows.
    public static TheoryData<string> Wrappers =>
    [
        "Padding", "AlignCenter", "Width", "MinHeight", "Border", "Background", "DefaultTextStyle", "KeepTogether",
        "RequireSpace", "Hyperlink", "Section", "Heading", "Tally", "ShowWhen", "Rotate", "Translate", "FlipHorizontal",
        "TurnLeft", "Scale", "ShrinkToFit", "AspectRatio", "CornerRadius", "Shadow", "Columns",
    ];

    [Theory]
    [MemberData(nameof(Wrappers))]
    public void AHeadingWhoseContentIsHiddenDeeperHasNoBookmark(string wrapper)
    {
        var path = Save(content => content.Column(column =>
        {
            Through(column.Item().Heading("Hidden"), wrapper).ShowWhen(_ => false).Height(10);
            column.Item().Height(10);
        }), name: $"Heading-{wrapper}");

        var catalog = PdfNavigation.Catalog(path);
        Assert.False(catalog.TryGetProperty("/Outlines", out _));
        Assert.False(catalog.TryGetProperty("/PageMode", out _));
    }

    [Theory]
    [MemberData(nameof(Wrappers))]
    public void ASectionWhoseContentIsHiddenDeeperHasNoPlace(string wrapper)
    {
        var path = Save(content => content.Column(column =>
        {
            Through(column.Item().Section("s"), wrapper).ShowWhen(_ => false).Height(10);
            column.Item().Height(10);
        }), name: $"Section-{wrapper}");

        Assert.Empty(PdfNavigation.Destinations(path));
    }

    [Theory]
    [MemberData(nameof(Wrappers))]
    public void ATallyWhoseContentIsHiddenDeeperAddsNothing(string wrapper)
    {
        var path = Save(
            content => content.Column(column =>
            {
                Through(column.Item().Tally("n", 5m), wrapper).ShowWhen(_ => false).Text("versteckt");
                column.Item().Tally("n", 2m).Text("sichtbar");
            }),
            page => page.Footer().Component(new Printed("n")),
            $"Tally-{wrapper}");

        Assert.Contains("n=2", Poppler.ExtractText(path), StringComparison.Ordinal);
    }

    // A page component builds its content again on each page, so the search stops at it (plan ruling 3): a condition
    // inside one hides only the content, and the tally around it still adds its amount, as Tally's summary says.
    [Fact]
    public void ATallyAroundAPageComponentWhoseContentIsHiddenStillAdds()
    {
        var path = Save(
            content => content.Column(column =>
            {
                column.Item().Tally("n", 5m).Component(new HiddenText());
                column.Item().Tally("n", 2m).Text("sichtbar");
            }),
            page => page.Footer().Component(new Printed("n")));

        var text = Poppler.ExtractText(path);
        Assert.Contains("n=7", text, StringComparison.Ordinal);
        Assert.DoesNotContain("versteckt", text, StringComparison.Ordinal);
    }

    // A hidden link reports no target, so a link to a name no section has doesn't stop the document (LK-03).
    [Theory]
    [MemberData(nameof(Wrappers))]
    public void ALinkWhoseContentIsHiddenDeeperHasNoAreaAndNoTarget(string wrapper)
    {
        var path = Save(content => content.Column(column =>
        {
            Through(column.Item().Link("nowhere"), wrapper).ShowWhen(_ => false).Height(10);
            column.Item().Height(10);
        }), name: $"Link-{wrapper}");

        Assert.Empty(PdfNavigation.Links(path));
    }

    // Plan Review Focus 5: a wrapper above the container of several children doesn't carry the search into it.
    [Theory]
    [InlineData("Column")]
    [InlineData("Row")]
    [InlineData("Table")]
    [InlineData("Layers")]
    [InlineData("Wrap")]
    [InlineData("Text")]
    public void AHiddenChildAmongSeveralLeavesTheHeading(string container)
    {
        var path = Save(content =>
        {
            var inside = content.Heading("Shown").Padding(5);
            switch (container)
            {
                case "Column":
                    inside.Column(column =>
                    {
                        column.Item().ShowWhen(_ => false).Height(10);
                        column.Item().Height(10);
                    });
                    break;
                case "Row":
                    inside.Row(row =>
                    {
                        row.Flex().ShowWhen(_ => false).Height(10);
                        row.Flex().Height(10);
                    });
                    break;
                case "Table":
                    inside.Table(table =>
                    {
                        table.Columns(columns => columns.Flex().Flex());
                        table.Cell().ShowWhen(_ => false).Height(10);
                        table.Cell().Height(10);
                    });
                    break;
                case "Layers":
                    inside.Layers(layers =>
                    {
                        layers.Layer().ShowWhen(_ => false).Height(10);
                        layers.Main().Height(10);
                    });
                    break;
                case "Wrap":
                    inside.Wrap(wrap =>
                    {
                        wrap.Item().ShowWhen(_ => false).Height(10);
                        wrap.Item().Height(10);
                    });
                    break;
                default:
                    inside.Text(text =>
                    {
                        text.Span("Shown");
                        text.Inline().ShowWhen(_ => false).Width(5).Height(5);
                    });
                    break;
            }
        }, name: $"Several-{container}");

        var item = Assert.Single(PdfNavigation.Outline(path));
        Assert.Equal("Shown", item.Title);
    }

    // Plan Review Focus 1: a section hidden one wrapper down has no place, so a link to it is refused, as one to a section
    // hidden directly is.
    [Fact]
    public void ALinkToASectionHiddenDeeperIsRefused()
    {
        var document = Sample(content => content.Column(column =>
        {
            column.Item().Section("b").Padding(5).ShowWhen(_ => false).Height(10);
            column.Item().Link("b").Width(10).Height(10);
        }));

        var error = Assert.Throws<LayoutException>(document.ToBytes);
        Assert.Equal("Page 1 > Content > Column > Item 2 > Link: no section named 'b' is drawn in the document.", error.Message);
    }

    // Plan Review Focus 2.
    [Fact]
    public void APageNumberOfASectionHiddenDeeperIsRefused()
    {
        var document = Sample(content => content.Column(column =>
        {
            column.Item().Section("b").Padding(5).ShowWhen(_ => false).Height(10);
            column.Item().Text(text => text.PageNumberOf("b"));
        }));

        var error = Assert.Throws<LayoutException>(document.ToBytes);
        Assert.StartsWith("Page 1 > ", error.Message, StringComparison.Ordinal);
        Assert.EndsWith("no section named 'b' is drawn in the document.", error.Message, StringComparison.Ordinal);
    }

    // Plan Review Focus 3: a header is reset after each page, so its condition is asked on every page.
    [Fact]
    public void AHeaderHeadingHiddenDeeperOnPageOneIsBookmarkedOnPageTwo()
    {
        var path = Save(
            content => content.Column(column =>
            {
                column.Item().Height(10);
                column.Item().PageBreak();
                column.Item().Height(10);
                column.Item().PageBreak();
                column.Item().Height(10);
            }),
            page => page.Header().Heading("Running").Padding(2).ShowWhen(info => info.Number > 1).Height(10));

        var item = Assert.Single(PdfNavigation.Outline(path));
        Assert.Equal(("Running", 2), (item.Title, item.Page));
    }

    // Plan Review Focus 4.
    [Fact]
    public void AContentsPageLeavesOutAHeadingHiddenDeeper()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().TableOfContents();
            column.Item().Heading("Shown").Height(10);
            column.Item().Heading("Hidden").Padding(5).ShowWhen(_ => false).Height(10);
        }));

        var text = Poppler.ExtractText(path);
        Assert.Contains("Shown", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden", text, StringComparison.Ordinal);
    }

    // The container inside the named wrapper.
    private static IContainer Through(IContainer container, string wrapper) => wrapper switch
    {
        "Padding" => container.Padding(5),
        "AlignCenter" => container.AlignCenter(),
        "Width" => container.Width(50),
        "MinHeight" => container.MinHeight(5),
        "Border" => container.Border(1, Color.FromHex("#000000")),
        "Background" => container.Background(Color.FromHex("#EEEEEE")),
        "DefaultTextStyle" => container.DefaultTextStyle(style => style.FontSize(9)),
        "KeepTogether" => container.KeepTogether(),
        "RequireSpace" => container.RequireSpace(10),
        "Hyperlink" => container.Hyperlink("https://example.com/"),
        "Section" => container.Section("inner"),
        "Heading" => container.Heading("Inner", 2),
        "Tally" => container.Tally("m", 1m),
        "ShowWhen" => container.ShowWhen(_ => true),
        "Rotate" => container.Rotate(10),
        "TurnLeft" => container.TurnLeft(),
        "Scale" => container.Scale(0.5),
        "ShrinkToFit" => container.ShrinkToFit(),
        "AspectRatio" => container.AspectRatio(10),
        "Translate" => container.Translate(1, 1),
        "FlipHorizontal" => container.FlipHorizontal(),
        "CornerRadius" => container.CornerRadius(4),
        "Shadow" => container.Shadow(Color.FromHex("#000000"), 2),
        "Columns" => container.Columns(2, 10),
        _ => throw new ArgumentOutOfRangeException(nameof(wrapper), wrapper, "No such wrapper."),
    };

    private static string Save(Action<IContainer> content, Action<PageBuilder>? page = null, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(Sample(content, page).ToBytes(), name: name);

    private static Document Sample(Action<IContainer> content, Action<PageBuilder>? page = null) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic());
        document.Page(builder =>
        {
            builder.Size(PageSize.A4);
            builder.Margin(50);
            builder.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            page?.Invoke(builder);
            content(builder.Content());
        });
    });

    // Prints the page's tally of a key, as n=2 (spec CO-06).
    private sealed class Printed(string key) : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) =>
            container.Text(string.Create(CultureInfo.InvariantCulture, $"{key}={page.Tally(key)}"));
    }

    // A text hidden on every page.
    private sealed class HiddenText : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.ShowWhen(_ => false).Text("versteckt");
    }
}
