using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using Maviray.Pdf.Tests.Text.Hyphenation;
using Maviray.Pdf.Text.Hyphenation;

namespace Maviray.Pdf.Tests.HyphenationPackage;

// The Maviray.Pdf.Hyphenation package (HY-03): hyph-utf8's files for five languages, compiled in unchanged, and
// RegisterDefaultPatterns().
public sealed class DefaultHyphenationPatternsTests
{
    private static readonly Assembly Package = typeof(DefaultHyphenationPatterns).Assembly;

    // The checksums of the files of hyph-utf8's release of 2026-02-21, commit f813b21e7f3e7f6db811cac5899423b3607ad053,
    // recorded in the P3.12 plan (ruling 2). A replaced, truncated or re-encoded file fails here.
    [Theory]
    [InlineData("hyph-de-1996.tex", "374ad1ce3263f8a2791ec070ef9b516c532dae64456f3fb656e617e8ae53a9d3")]
    [InlineData("hyph-en-gb.tex", "e95bb4ab350f620c41c231c4785d7bdb4f91949d3e631b30e08b3ead3c340a52")]
    [InlineData("hyph-en-us.tex", "f4ffcd96c5cbc886bdad23f95dcae8edc3cd3620eae62f7946eceda97c4e68f8")]
    [InlineData("hyph-ru.tex", "ce988fcc66e5e29d7474df5ab5b489d3f52a50ebccf570997f992d84221b922a")]
    [InlineData("hyph-tr.tex", "9243b6fc1426b07dae71c6136bd7d4a907e01a36ab6326f349ee6c310e6bb2b5")]
    public void TheResourcesAreTheRecordedFiles(string fileName, string sha256)
    {
        Assert.Equal(
            ["hyph-de-1996.tex", "hyph-en-gb.tex", "hyph-en-us.tex", "hyph-ru.tex", "hyph-tr.tex"],
            Package.GetManifestResourceNames().Order(StringComparer.Ordinal));
        using var resource = Package.GetManifestResourceStream(fileName)!;

        Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(resource)));
    }

    [Theory]
    [InlineData("de")]
    [InlineData("en-GB")]
    [InlineData("en")]
    [InlineData("ru")]
    [InlineData("tr")]
    public void TheFiveLanguagesAreRegistered(string tag)
    {
        var registry = new HyphenationRegistry().RegisterDefaultPatterns();

        Assert.Equal(tag, registry.Find(tag)!.Language);
    }

    [Theory]
    [InlineData("de-DE", "de")]
    [InlineData("de-AT", "de")]
    [InlineData("de-CH", "de")]
    [InlineData("en-US", "en")]
    [InlineData("en-AU", "en")]
    [InlineData("en-GB", "en-GB")]
    [InlineData("ru-RU", "ru")]
    [InlineData("tr-TR", "tr")]
    public void RegionalTagsFindThePackagesPatterns(string tag, string language)
    {
        var registry = new HyphenationRegistry().RegisterDefaultPatterns();

        Assert.Equal(language, registry.Find(tag)!.Language);
    }

    [Theory]
    [InlineData("de", "Zahlungsbedingungen", "Zah-lungs-be-din-gun-gen")]
    [InlineData("de", "Stra\u00DFenbahn", "Stra-\u00DFen-bahn")]
    [InlineData("en-GB", "organisation", "or-gan-isa-tion")]
    [InlineData("en", "organization", "or-ga-ni-za-tion")]
    [InlineData("ru", "\u0434\u043E\u043A\u0443\u043C\u0435\u043D\u0442\u0430\u0446\u0438\u044F", "\u0434\u043E-\u043A\u0443-\u043C\u0435\u043D-\u0442\u0430-\u0446\u0438\u044F")]
    [InlineData("tr", "kitaplar\u0131m\u0131z", "ki-tap-la-r\u0131-m\u0131z")]
    [InlineData("tr", "\u0130stanbul", "\u0130s-tan-bul")]
    public void EachLanguageHyphenatesASampleWord(string tag, string word, string hyphenated)
    {
        var table = new HyphenationRegistry().RegisterDefaultPatterns().Find(tag)!.Table;

        var points = table.Points(HyphenationCase.Lower(word, tag));

        var shown = new StringBuilder(word);
        foreach (var point in points.Reverse())
        {
            shown.Insert(point, '-');
        }

        Assert.Equal(hyphenated, shown.ToString());
    }

    [Fact]
    public void ItReturnsTheRegistry()
    {
        var registry = new HyphenationRegistry();

        Assert.Same(registry, registry.RegisterDefaultPatterns());
    }

    // The files are read once per process, and every registry gets the same patterns, so each language's table is built
    // once (P3.12 plan, ruling 3).
    [Fact]
    public void EveryRegistryGetsTheSameObjects()
    {
        var first = new HyphenationRegistry().RegisterDefaultPatterns();
        var second = new HyphenationRegistry().RegisterDefaultPatterns();

        Assert.Same(first.Find("de"), second.Find("de"));
    }

    // A later Register replaces an earlier one (HY-02), so the package's patterns replace a caller's that came before
    // them, and a caller's that come after replace the package's (P3.12 plan, ruling 5).
    [Fact]
    public void EarlierPatternsAreReplacedAndLaterOnesWin()
    {
        var before = new HyphenationRegistry().Register(TestHyphenationPatterns.English).RegisterDefaultPatterns();
        var after = new HyphenationRegistry().RegisterDefaultPatterns().Register(TestHyphenationPatterns.English);

        Assert.Same(new HyphenationRegistry().RegisterDefaultPatterns().Find("en"), before.Find("en"));
        Assert.Same(TestHyphenationPatterns.English, after.Find("en"));
    }

    // Eight threads make the process's first call together (Review Focus 4), so they race to read the files. Other tests
    // have usually read them by now, so the test loads a fresh copy of the package, whose files nobody has read yet.
    // Maviray.Pdf still comes from the default context, so the registries are the test's own type. Explicit threads and a
    // barrier start the calls together, where Parallel.For could wait for the thread pool to grow.
    [Fact]
    public void ManyThreadsShareOneSet()
    {
        var context = new AssemblyLoadContext("unread patterns", isCollectible: true);
        try
        {
            var register = context.LoadFromAssemblyPath(Package.Location)
                .GetType(typeof(DefaultHyphenationPatterns).FullName!)!
                .GetMethod(nameof(DefaultHyphenationPatterns.RegisterDefaultPatterns))!;
            var registries = new HyphenationRegistry[8];
            using var start = new Barrier(registries.Length);
            var threads = Enumerable.Range(0, registries.Length).Select(i => new Thread(() =>
            {
                start.SignalAndWait();
                registries[i] = (HyphenationRegistry)register.Invoke(null, [new HyphenationRegistry()])!;
            })).ToList();

            threads.ForEach(thread => thread.Start());
            threads.ForEach(thread => thread.Join());

            Assert.Single(registries.Select(registry => registry.Find("de")).Distinct(ReferenceEqualityComparer.Instance));
        }
        finally
        {
            context.Unload();
        }
    }

    [Fact]
    public void ANullRegistryThrows() =>
        Assert.Throws<ArgumentNullException>(() => DefaultHyphenationPatterns.RegisterDefaultPatterns(null!));

    // The core carries no pattern data (anti-goal): the patterns come only from this package, or from the caller.
    [Fact]
    public void TheCoreHoldsNoPatterns() =>
        Assert.DoesNotContain(
            typeof(HyphenationPatterns).Assembly.GetManifestResourceNames(),
            name => name.EndsWith(".tex", StringComparison.OrdinalIgnoreCase));
}
