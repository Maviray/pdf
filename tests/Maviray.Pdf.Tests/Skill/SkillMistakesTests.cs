using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Skill;

// The skill's table of common mistakes: each mistake that throws gives the words that the table quotes, and each silent one
// does what the table says.
public sealed class SkillMistakesTests
{
    private const string Section = "## Common mistakes";

    private static readonly Dictionary<string, Mistake> Mistakes = new(StringComparer.Ordinal)
    {
        ["isn't registered, and no family is registered"] = Mistake.Of<LayoutException>(document =>
        {
            document.Settings(settings => settings.Fonts(new FontRegistry()));
            document.Page(page => page.Content().Text("Hello"));
        }),
        ["The registered families are"] =
            Mistake.OnThePage<LayoutException>(content => content.Text("Hello").FontFamily("Arial")),
        ["a container takes one child"] = Mistake.OnThePage<InvalidOperationException>(content =>
        {
            content.Padding(10);
            content.Text("Hello");
        }),
        ["each slot takes one call"] = Mistake.Of<InvalidOperationException>(document => document.Page(page =>
        {
            page.Content().Text("Hello");
            page.Content().Text("Hello again");
        })),
        ["call Columns before Cell"] = Mistake.OnThePage<InvalidOperationException>(content => content.Table(table =>
        {
            table.Cell().Text("Hello");
            table.Columns(columns => columns.Flex());
        })),
        ["it can never fit"] =
            Mistake.OnThePage<LayoutException>(content => content.Height(40).Image(TestImages.Bytes("landscape-444.jpg"))),
        ["its fixed and auto items and spacing need"] = Mistake.OnThePage<LayoutException>(content => content.Row(row =>
        {
            row.Fixed(400).Text("Hello");
            row.Fixed(400).Text("Hello");
        })),
        ["is drawn in the document"] = Mistake.OnThePage<LayoutException>(content => content.Link("terms").Text("Terms")),
        ["call ImageFormats.Register() once"] =
            new Mistake(typeof(NotSupportedException), () => ReadWithoutThePackage(TestImages.Bytes("texture.gif"))),
        ["PDF/A doesn't allow .notdef"] = Mistake.Of<LayoutException>(document =>
        {
            document.Settings(settings => settings.Conformance(PdfConformance.PdfA2b));
            document.Page(page => page.Content().Text("Done \u2713"));
        }),
        ["doesn't allow the CMYK colour"] = Mistake.Of<LayoutException>(document =>
        {
            document.Settings(settings => settings.Conformance(PdfConformance.PdfA2b));
            document.Page(page => page.Content().Text("Hello").FontColor(Color.FromCmyk(100, 50, 0, 10)));
        }),
    };

    public static TheoryData<string> Messages => [.. Mistakes.Keys];

    [Theory]
    [MemberData(nameof(Messages))]
    public void EachMessageIsTheLibrarys(string words)
    {
        FontRegistry.Default.RegisterNotoSans();

        var error = Record.Exception(Mistakes[words].Make);

        Assert.IsType(Mistakes[words].Error, error);
        Assert.Contains(words, error.Message, StringComparison.Ordinal);
        Assert.Contains(Rows(), row => row.StartsWith($"| \"{words}\"", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryQuotedMessageIsTested()
    {
        var quoted = Rows().Select(row => Regex.Match(row, "^\\| \"(?<words>[^\"]+)\"")).Where(match => match.Success);

        Assert.Equal(Mistakes.Keys.Order(StringComparer.Ordinal), quoted.Select(match => match.Groups["words"].Value).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AStyleWhoseResultIsDroppedDoesNothing()
    {
        var path = SampleDocument.SaveContent(container => container.Column(column =>
        {
            column.Item().DefaultTextStyle(style =>
            {
                style.FontSize(30);
                return style;
            }).Text("Dropped");
            column.Item().DefaultTextStyle(style => style.FontSize(30)).Text("Returned");
        }));

        var heights = Poppler.Words(path, 1).ToDictionary(word => word.Text, word => word.YMax - word.YMin);
        Assert.Equal(3, heights["Returned"] / heights["Dropped"], 0.05);
    }

    [Fact]
    public void WithoutPatternsOrALanguageWordsStayWhole()
    {
        const string Word = "Donaudampfschifffahrtsgesellschaft";
        var german = new HyphenationRegistry().RegisterDefaultPatterns();

        Assert.Equal($"{Word} {Word}", Drawn(new HyphenationRegistry(), "de"));
        Assert.Equal($"{Word} {Word}", Drawn(german, language: null));
        Assert.Contains('\u00AD', Drawn(german, "de"));

        static string Drawn(HyphenationRegistry patterns, string? language) => SampleDocument.Pages(SampleDocument.Save(document =>
        {
            document.Settings(settings => settings.Hyphenation(patterns));
            document.Page(page => page.Content().Width(300).Text(text =>
            {
                var span = text.Span($"{Word} {Word}").Hyphenate();
                _ = language is null ? span : span.Language(language);
            }));
        }))[0];
    }

    [Fact]
    public void TheFirstCallIsTheOuterOne()
    {
        var path = SampleDocument.SaveContent(container => container.Row(row =>
        {
            row.Fixed(100).Background(Color.Black).Padding(20).Height(20);
            row.Fixed(100).Padding(20).Background(Color.Black).Height(20);
        }));

        var page = Poppler.RenderPage(path, 1, 72);
        Assert.Equal((0, 0, 0), page.GetPixel(40 + 10, 40 + 10));
        Assert.Equal((0xFF, 0xFF, 0xFF), page.GetPixel(140 + 10, 40 + 10));
        Assert.Equal((0, 0, 0), page.GetPixel(140 + 30, 40 + 30));
    }

    [Fact]
    public void TheCallbackRunsOnEverySave()
    {
        FontRegistry.Default.RegisterNotoSans();
        var runs = 0;
        var document = Document.Create(builder =>
        {
            runs++;
            builder.Page(page => page.Content().Text("Hello"));
        });

        Assert.Equal(0, runs);
        document.ToBytes();
        document.ToBytes();
        Assert.Equal(2, runs);
        Assert.Contains("| saving is slow | Move the loading of data out of the callback. |", Rows());
    }

    [Fact]
    public void TwoSavesDifferUnlessTheDocumentIsDeterministic()
    {
        FontRegistry.Default.RegisterNotoSans();

        Assert.NotEqual(Save(settings => settings), Save(settings => settings));
        Assert.Equal(Save(settings => settings.Deterministic()), Save(settings => settings.Deterministic()));
        Assert.Contains(Rows(), row => row.StartsWith("| two saves differ | ", StringComparison.Ordinal)
            && row.Contains("`Deterministic()`", StringComparison.Ordinal));

        static byte[] Save(Func<SettingsBuilder, SettingsBuilder> configure) => Document.Create(document =>
        {
            document.Settings(settings => configure(settings));
            document.Page(page => page.Content().Text("Hello"));
        }).ToBytes();
    }

    [Fact]
    public void AHeightSendsTheRestToTheNextPage()
    {
        Assert.Equal(2, Pages(box => box.Height(40)));
        Assert.Equal(1, Pages(box => box.MinHeight(40)));
        Assert.Equal(1, Pages(box => box.Height(40).ShrinkToFit()));
        Assert.Contains(Rows(), row => row.StartsWith("| part of a box's content is on the next page | ", StringComparison.Ordinal)
            && row.Contains("`MinHeight(40)`", StringComparison.Ordinal)
            && row.Contains("`Height(40).ShrinkToFit()`", StringComparison.Ordinal));

        // Four lines, of about 14 points each.
        static int Pages(Func<IContainer, IContainer> box) => SampleDocument.Pages(SampleDocument.SaveContent(
            container => box(container).Text("one\ntwo\nthree\nfour"))).Count;
    }

    // The rows of the section's tables.
    private static IEnumerable<string> Rows() =>
        SkillPages.Text(SkillPages.Main).Split('\n')
            .SkipWhile(line => line != Section)
            .Skip(1)
            .TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal))
            .Where(line => line.StartsWith('|'));

    // The tests' own process has the images package registered, so the core without it is a second copy.
    private static void ReadWithoutThePackage(byte[] file)
    {
        var context = new AssemblyLoadContext("a core without the images package", isCollectible: true);
        try
        {
            var core = context.LoadFromAssemblyPath(typeof(RasterImage).Assembly.Location);
            var read = core.GetType(typeof(RasterImage).FullName!, throwOnError: true)!.GetMethod(nameof(RasterImage.Read))!;
            read.Invoke(null, BindingFlags.DoNotWrapExceptions, null, [file], null);
        }
        finally
        {
            context.Unload();
        }
    }

    private sealed record Mistake(Type Error, Action Make)
    {
        public static Mistake Of<TError>(Action<DocumentBuilder> compose)
            where TError : Exception => new(typeof(TError), () => Document.Create(compose).ToBytes());

        public static Mistake OnThePage<TError>(Action<IContainer> compose)
            where TError : Exception => Of<TError>(document => document.Page(page => compose(page.Content())));
    }
}
