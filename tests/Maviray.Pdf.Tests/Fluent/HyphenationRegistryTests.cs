using Maviray.Pdf.Tests.Text.Hyphenation;

namespace Maviray.Pdf.Tests.Fluent;

// The registry a document's hyphenation patterns come from (spec NA-01, HY-01, HY-02): patterns for a language tag, else
// for its language subtag, ignoring case. A later registration replaces an earlier one.
public sealed class HyphenationRegistryTests
{
    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void ARegionFindsItsLanguage()
    {
        var german = HyphenationPatterns.FromTex("de", TestHyphenationPatterns.Tex);
        var registry = new HyphenationRegistry().Register(german);

        Assert.Same(german, registry.Find("de-DE"));
        Assert.Same(german, registry.Find("de-CH"));
        Assert.Same(german, registry.Find("de"));
    }

    [Fact]
    public void ARegisteredRegionComesFirst()
    {
        var american = HyphenationPatterns.FromTex("en", TestHyphenationPatterns.Tex);
        var british = HyphenationPatterns.FromTex("en-GB", TestHyphenationPatterns.Tex);
        var registry = new HyphenationRegistry().Register(american);

        Assert.Same(american, registry.Find("en-GB"));
        registry.Register(british);
        Assert.Same(british, registry.Find("en-GB"));
        Assert.Same(american, registry.Find("en-US"));
    }

    [Fact]
    public void TagsCompareWithoutCase() =>
        Assert.Same(TestHyphenationPatterns.English, new HyphenationRegistry().Register(TestHyphenationPatterns.English).Find("EN-us"));

    [Fact]
    public void ALaterRegistrationReplacesAnEarlierOne()
    {
        var later = HyphenationPatterns.FromTex("en", TestHyphenationPatterns.Tex);

        var registry = new HyphenationRegistry().Register(TestHyphenationPatterns.English).Register(later);

        Assert.Same(later, registry.Find("en"));
    }

    [Fact]
    public void AnUnknownLanguageFindsNothing() =>
        Assert.Null(new HyphenationRegistry().Register(TestHyphenationPatterns.English).Find("tr"));

    [Fact]
    public void TheDefaultStartsEmpty() => Assert.Null(HyphenationRegistry.Default.Find("en"));

    [Fact]
    public void NullsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new HyphenationRegistry().Register(null!));
        Assert.Throws<ArgumentNullException>(() => Document.Create(document => document.Settings(settings => settings.Hyphenation(null!))).ToBytes());
    }

    // Two documents generated at once, sharing a registry whose table is built on first use, give the bytes each gives
    // alone (Review Focus 5). Each runs on a thread of its own, and both start together, so the first use is shared
    // (P3.11 review).
    [Fact]
    public void AConcurrentDocumentGivesTheSameBytes()
    {
        var alone = Sample(new HyphenationRegistry().Register(HyphenationPatterns.FromTex("en", TestHyphenationPatterns.Tex)));
        var shared = new HyphenationRegistry().Register(HyphenationPatterns.FromTex("en", TestHyphenationPatterns.Tex));

        var both = new byte[2][];
        using var start = new Barrier(both.Length);
        var threads = Enumerable.Range(0, both.Length).Select(i => new Thread(() =>
        {
            start.SignalAndWait();
            both[i] = Sample(shared);
        })).ToList();

        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());

        Assert.Equal(alone, both[0]);
        Assert.Equal(alone, both[1]);
    }

    private static byte[] Sample(HyphenationRegistry registry) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Hyphenation(registry).Deterministic());
        document.Metadata(metadata => metadata.Language("en"));
        document.Page(page =>
        {
            page.Size(120, 300).Margin(10);
            page.Content().Text("The hyphenation of a nation in an office: hyphenation, nation, office.");
        });
    }).ToBytes();
}
