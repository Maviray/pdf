using System.Text;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fluent;

// Sections (spec LK-01, LK-04): each is a named destination at the top of its child's first drawn part, read back
// from the file through qpdf. The pages are A4 with 50 pt margins, so the content starts 791.8898 pt up.
public sealed class SectionDocumentTests
{
    private const double PageHeight = 841.8898;

    private const double ContentTop = PageHeight - 50;

    private const string NameRule = "can't name a section: a name is 1 to 127 characters, each an ASCII letter, a digit, '-', '_' or '.'.";

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void ASectionIsANamedDestinationAtItsTop()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Height(100);
            column.Item().Section("terms").Height(40);
        }));

        var destination = Assert.Single(PdfNavigation.Destinations(path));
        Assert.Equal(("terms", 1), (destination.Name, destination.Page));
        Assert.Equal(ContentTop - 100, destination.Top, 0.001);
        Qpdf.Check(path);
    }

    // LK-01: the place is the top of what the child draws first, not of its slot (P3.6 review, minor 3).
    [Fact]
    public void ASectionPointsAtItsContentWhenItAlignsDown()
    {
        var path = Save(content => content.Section("low").Height(200).AlignBottom().Text("Low"));

        var destination = Assert.Single(PdfNavigation.Destinations(path));
        var word = Assert.Single(Poppler.Words(path, 1), word => word.Text == "Low");
        Assert.True(destination.Top < ContentTop - 150, $"The destination is at {destination.Top}, at the slot's top.");
        Assert.True(destination.Top > PageHeight - word.YMax, $"The destination is at {destination.Top}, below the word.");
    }

    [Fact]
    public void ASectionThatSplitsIsFoundAtItsStart()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Height(700);
            column.Item().Section("long").Column(boxes =>
            {
                for (var i = 0; i < 20; i++)
                {
                    boxes.Item().Width(100).Height(20);
                }
            });
        }));

        var destination = Assert.Single(PdfNavigation.Destinations(path));
        Assert.Equal(1, destination.Page);
        Assert.Equal(ContentTop - 700, destination.Top, 0.001);
    }

    [Fact]
    public void ARepeatedSectionPointsAtItsFirstDrawing()
    {
        var path = Save(ThreePages, page => page.Header().Section("top").Height(20));

        var destination = Assert.Single(PdfNavigation.Destinations(path));
        Assert.Equal(("top", 1), (destination.Name, destination.Page));
        Assert.Equal(ContentTop, destination.Top, 0.001);
    }

    [Fact]
    public void ASectionNeverDrawnHasNoPlace()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().ShowWhen(_ => false).Section("a").Height(10);
            column.Item().Section("b").ShowWhen(_ => false).Height(10);
            column.Item().Height(10);
        }));

        Assert.Empty(PdfNavigation.Destinations(path));
        Assert.False(PdfNavigation.Catalog(path).TryGetProperty("/Names", out _));
    }

    [Fact]
    public void TheDestinationsAreSortedByName()
    {
        var path = Save(content => content.Column(column =>
        {
            column.Item().Section("b").Height(10);
            column.Item().Section("a").Height(10);
            column.Item().Section("C").Height(10);
        }));

        Assert.Equal(["C", "a", "b"], PdfNavigation.Destinations(path).Select(destination => destination.Name));
    }

    [Fact]
    public void DestinationsSitBesideAttachments()
    {
        var bytes = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic());
            document.Attachment("notes.txt", Encoding.ASCII.GetBytes("notes"));
            document.Page(page =>
            {
                page.Size(PageSize.A4);
                page.Margin(50);
                page.Content().Section("terms").Height(10);
            });
        }).ToBytes();
        var path = GeneratedFiles.Save(bytes);

        var names = PdfNavigation.Catalog(path).GetProperty("/Names");
        Assert.True(names.TryGetProperty("/Dests", out _));
        Assert.True(names.TryGetProperty("/EmbeddedFiles", out _));
        Assert.Equal(["notes.txt"], Qpdf.AttachmentNames(path));
        var text = Encoding.Latin1.GetString(bytes);
        Assert.True(text.IndexOf("/Names <<", StringComparison.Ordinal) < text.IndexOf("/AF [", StringComparison.Ordinal));
        Assert.Equal("terms", Assert.Single(PdfNavigation.Destinations(path)).Name);
    }

    [Fact]
    public void ADocumentWithoutSectionsHasNoNames()
    {
        var path = Save(content => content.Height(10));

        Assert.False(PdfNavigation.Catalog(path).TryGetProperty("/Names", out _));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("A-b_c.1")]
    public void SectionNamesFollowTheRules(string name)
    {
        Assert.Equal(name, Assert.Single(PdfNavigation.Destinations(Save(content => content.Section(name).Height(10)))).Name);
    }

    [Fact]
    public void ASectionNameMayHave127Characters()
    {
        var name = new string('x', 127);

        Assert.Equal(name, Assert.Single(PdfNavigation.Destinations(Save(content => content.Section(name).Height(10)))).Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("ä")]
    [InlineData("#x")]
    [InlineData("a/b")]
    [InlineData("x128")]
    public void OtherSectionNamesAreRefused(string name)
    {
        name = name == "x128" ? new string('x', 128) : name;

        var error = Assert.Throws<ArgumentException>(() => Save(content => content.Section(name)));

        Assert.StartsWith($"'{name}' {NameRule}", error.Message, StringComparison.Ordinal);
        Assert.Equal("name", error.ParamName);
    }

    [Fact]
    public void ANullSectionNameIsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => Save(content => content.Section(null!)));
    }

    [Fact]
    public void TwoSectionsWithOneNameAreRefused()
    {
        var document = Sample(content => content.Column(column =>
        {
            column.Item().Section("x").Height(10);
            column.Item().Section("x").Height(10);
        }));

        var error = Assert.Throws<ArgumentException>(document.ToBytes);
        Assert.Equal("Two sections are named 'x': a section's name can be used once in a document.", error.Message);
        using var stream = new MemoryStream();
        Assert.Throws<ArgumentException>(() => document.Save(stream));
        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public void APageComponentsSectionIsTheSameOnEveryPage()
    {
        var path = Save(ThreePages, page => page.Footer().Component(new FooterSection("foot")));

        var destination = Assert.Single(PdfNavigation.Destinations(path));
        Assert.Equal(("foot", 1), (destination.Name, destination.Page));
        Assert.Equal(50 + 10, destination.Top, 0.001);
    }

    // P3.6 review, Important 2: the inner component is built again each time the outer one composes, and is still the
    // same section.
    [Fact]
    public void ANestedPageComponentsSectionIsTheSameOnEveryPage()
    {
        var path = Save(ThreePages, page => page.Footer().Component(new Nested()));

        var destination = Assert.Single(PdfNavigation.Destinations(path));
        Assert.Equal(("brand", 1), (destination.Name, destination.Page));
    }

    // LK-01: one name, one section, within one composition too (P3.6 review, minor 1).
    [Fact]
    public void TwoSectionsWithOneNameInAPageComponentAreRefused()
    {
        var document = Sample(ThreePages, page => page.Footer().Component(new TwoSections()));

        var error = Assert.Throws<LayoutException>(document.ToBytes);
        Assert.Equal("Page 1 > Footer > Component > Column > Item 2 > Section: the section name 'x' is already used by another section.", error.Message);
    }

    [Fact]
    public void APageComponentsSectionCantTakeAnotherSectionsName()
    {
        var document = Sample(content => content.Section("x").Height(10), page => page.Footer().Component(new FooterSection("x")));

        var error = Assert.Throws<LayoutException>(document.ToBytes);
        Assert.Equal("Page 1 > Footer > Component > Section: the section name 'x' is already used by another section.", error.Message);
    }

    private static void ThreePages(IContainer content) => content.Column(column =>
    {
        column.Item().Height(10);
        column.Item().PageBreak();
        column.Item().Height(10);
        column.Item().PageBreak();
        column.Item().Height(10);
    });

    private static string Save(Action<IContainer> content, Action<PageBuilder>? page = null, [System.Runtime.CompilerServices.CallerMemberName] string name = "") =>
        GeneratedFiles.Save(Sample(content, page).ToBytes(), name: name);

    private static Document Sample(Action<IContainer> content, Action<PageBuilder>? page = null) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Deterministic());
        document.Page(builder =>
        {
            builder.Size(PageSize.A4);
            builder.Margin(50);
            page?.Invoke(builder);
            content(builder.Content());
        });
    });

    // A footer that marks two sections of one name.
    private sealed class TwoSections : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Column(column =>
        {
            column.Item().Section("x").Height(5);
            column.Item().Section("x").Height(5);
        });
    }

    // A footer component that places another page component, which marks the section.
    private sealed class Nested : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Column(column =>
        {
            column.Item().Height(5);
            column.Item().Component(new FooterSection("brand"));
        });
    }

    // A footer that marks a section of its own on every page it is composed for (spec CO-03).
    private sealed class FooterSection(string name) : IPageComponent
    {
        public void Compose(IContainer container, PageInfo page) => container.Section(name).Height(10);
    }
}
