using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Fonts.Cff;

namespace Maviray.Pdf.Tests.FontsSystem;

// Registering an installed family (SF-04): every face the catalog lists for it, under the catalog's spelling, each
// loaded before any is registered. Unless a test says otherwise, the catalog scans a folder of NotoSerif.otc,
// DejaVuSans.ttf and DejaVuSans-Bold.ttf.
public sealed class SystemFontRegistrationTests : IDisposable
{
    private const string Line = "Gr\u00FC\u00DFe aus K\u00F6ln: office affluent AVATAR 2026";

    private readonly TestFontFolder _folder = new();
    private readonly FontCatalog _catalog;

    public SystemFontRegistrationTests()
    {
        _folder.Write("NotoSerif.otc", File.ReadAllBytes(TestFonts.NotoSerifCollectionPath()));
        _folder.Write("DejaVuSans.ttf", File.ReadAllBytes(TestFonts.DejaVuSansPath("Regular")));
        _folder.Write("DejaVuSans-Bold.ttf", File.ReadAllBytes(TestFonts.DejaVuSansPath("Bold")));
        _catalog = FontCatalog.Scan([_folder.Path]);
    }

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void EveryFaceOfTheFamilyRegisters()
    {
        var registry = new FontRegistry();

        Assert.Same(registry, registry.RegisterSystemFamily("Noto Serif", _catalog));
        Assert.Equal(["Noto Serif"], registry.Families);
        Assert.Equal(("NotoSerif-Regular", false), Matched(registry, "Noto Serif", 400));
        Assert.Equal(("NotoSerif-Bold", false), Matched(registry, "Noto Serif", 700));
    }

    [Fact]
    public void AFamilyIsRegisteredAsTheCatalogSpellsIt()
    {
        var registry = new FontRegistry().RegisterSystemFamily("noto SERIF", _catalog);

        Assert.Equal(["Noto Serif"], registry.Families);
        Assert.Equal(("NotoSerif-Bold", false), Matched(registry, "Noto Serif", 700));
    }

    // The document is what registering each face by its path gives.
    [Theory]
    [InlineData("Noto Serif", "NotoSerif.otc", 0, "NotoSerif.otc", 1)]
    [InlineData("DejaVu Sans", "DejaVuSans.ttf", 0, "DejaVuSans-Bold.ttf", 0)]
    public void ARegisteredFamilyDrawsAsItsFilesDo(string family, string regular, int regularIndex, string bold, int boldIndex)
    {
        var installed = new FontRegistry().RegisterSystemFamily(family, _catalog);
        var registered = new FontRegistry()
            .Register(family, Path.Combine(_folder.Path, regular), regularIndex)
            .Register(family, Path.Combine(_folder.Path, bold), boldIndex);

        Assert.Equal(Draw(registered, family), Draw(installed, family));
    }

    // The face at 700 is listed as usable, since the listing doesn't read the part that is wrong, and fails to load.
    [Theory]
    [InlineData("hhea")]
    [InlineData("CharstringType 1")]
    public void AFaceThatCantLoadRegistersNoneOfItsFamily(string fault)
    {
        using var folder = new TestFontFolder();
        var a = folder.Write("a.ttf", TestFontFolder.Face("F"));
        var b = folder.Write("b.ttf", Unloadable("F", fault));
        var catalog = FontCatalog.Scan([folder.Path]);
        var registry = new FontRegistry();

        var exception = Assert.IsAssignableFrom<Exception>(Record.Exception(() => registry.RegisterSystemFamily("F", catalog)));

        Assert.Equal([a, b], catalog.Faces.Select(face => face.Path));
        Assert.IsType(fault == "hhea" ? typeof(InvalidDataException) : typeof(NotSupportedException), exception);
        Assert.IsType(exception.GetType(), exception.InnerException);
        Assert.Equal($"Face 0 of {b}: {exception.InnerException!.Message}", exception.Message);
        Assert.Empty(registry.Families);
    }

    // Register's clash escapes, and the faces registered before it stay.
    [Fact]
    public void AClashKeepsTheFacesBeforeIt()
    {
        var registry = new FontRegistry().Register("Noto Serif", TestFonts.DejaVuSansPath("Bold"));

        var exception = Assert.Throws<ArgumentException>(() => registry.RegisterSystemFamily("Noto Serif", _catalog));

        Assert.StartsWith("The family 'Noto Serif' already has an upright face of weight 700.", exception.Message, StringComparison.Ordinal);
        Assert.Equal(("NotoSerif-Regular", false), Matched(registry, "Noto Serif", 400));
        Assert.Equal(("DejaVuSans-Bold", false), Matched(registry, "Noto Serif", 700));
    }

    [Fact]
    public void TryRegistersAFamilyOrSaysItIsntListed()
    {
        using var folder = new TestFontFolder();
        folder.Write("g.ttf", Unloadable("G", "hhea"));
        var unloadable = FontCatalog.Scan([folder.Path]);
        var registry = new FontRegistry();

        Assert.True(registry.TryRegisterSystemFamily("DejaVu Sans", _catalog));
        Assert.Equal(("DejaVuSans", false), Matched(registry, "DejaVu Sans", 400));
        Assert.Equal(("DejaVuSans-Bold", false), Matched(registry, "DejaVu Sans", 700));
        Assert.False(registry.TryRegisterSystemFamily("Nope", _catalog));
        Assert.Equal(["DejaVu Sans"], registry.Families);

        // Every other failure throws as from RegisterSystemFamily.
        Assert.Throws<ArgumentException>(() => registry.TryRegisterSystemFamily("DejaVu Sans", _catalog));
        Assert.Throws<InvalidDataException>(() => registry.TryRegisterSystemFamily("G", unloadable));
        Assert.Equal(["DejaVu Sans"], registry.Families);
    }

    [Fact]
    public void AnUnlistedFamilyThrows()
    {
        var registry = new FontRegistry();

        var exception = Assert.Throws<ArgumentException>(() => registry.RegisterSystemFamily("Nope", _catalog));

        Assert.Equal("family", exception.ParamName);
        Assert.StartsWith("The family 'Nope' isn't installed: the catalog lists no face of it.", exception.Message, StringComparison.Ordinal);
        Assert.Empty(registry.Families);
    }

    // A family whose every face the catalog skipped is installed, so the message says so, and where the reasons are
    // (the review's minor 3).
    [Fact]
    public void AFamilyWhoseFacesWereAllSkippedSaysSo()
    {
        using var folder = new TestFontFolder();
        folder.Write("forbidden.ttf", new TestFontBuilder().Names("Forbidden", "Forbidden", "Regular").FsType(0x0002).Build());
        var os2 = new byte[80];
        os2[1] = 4;
        folder.Write("damaged.ttf", new TestFontBuilder().Names("Damaged", "Damaged", "Regular").Table("OS/2", os2).Build());
        var catalog = FontCatalog.Scan([folder.Path]);
        Assert.Equal(2, catalog.Skipped.Count);
        var registry = new FontRegistry();

        foreach (var family in new[] { "forbidden", "Damaged" })
        {
            Assert.False(registry.TryRegisterSystemFamily(family, catalog));
            var exception = Assert.Throws<ArgumentException>(() => registry.RegisterSystemFamily(family, catalog));
            Assert.Equal("family", exception.ParamName);
            Assert.StartsWith(
                $"The family '{family}' is installed, but the catalog skipped each of its faces: FontCatalog.Skipped gives the reasons.",
                exception.Message,
                StringComparison.Ordinal);
        }

        Assert.Empty(registry.Families);
    }

    [Fact]
    public void TheArgumentsAreChecked()
    {
        var registry = new FontRegistry();
        Func<FontRegistry, string, object>[] calls =
        [
            (fonts, family) => fonts.RegisterSystemFamily(family),
            (fonts, family) => fonts.RegisterSystemFamily(family, _catalog),
            (fonts, family) => fonts.TryRegisterSystemFamily(family),
            (fonts, family) => fonts.TryRegisterSystemFamily(family, _catalog),
        ];

        foreach (var call in calls)
        {
            Assert.Equal("registry", Assert.Throws<ArgumentNullException>(() => call(null!, "Noto Serif")).ParamName);
            Assert.Equal("family", Assert.Throws<ArgumentNullException>(() => call(registry, null!)).ParamName);
            Assert.Equal("family", Assert.Throws<ArgumentException>(() => call(registry, "  ")).ParamName);
        }

        Assert.Equal("catalog", Assert.Throws<ArgumentNullException>(() => registry.RegisterSystemFamily("Noto Serif", null!)).ParamName);
        Assert.Equal("catalog", Assert.Throws<ArgumentNullException>(() => registry.TryRegisterSystemFamily("Noto Serif", null!)).ParamName);
        Assert.Empty(registry.Families);
    }

    // The catalog lists DejaVuSans-Bold.ttf first, so the bold face loads before the regular file is found gone.
    [Fact]
    public void AFileGoneSinceTheScanRegistersNothing()
    {
        File.Delete(Path.Combine(_folder.Path, "DejaVuSans.ttf"));
        var registry = new FontRegistry();

        Assert.Throws<FileNotFoundException>(() => registry.RegisterSystemFamily("DejaVu Sans", _catalog));
        Assert.Empty(registry.Families);
    }

    // A collection replaced since the scan by a file of fewer faces: the error names the face and the file, and nothing
    // is registered (the review's minor 4).
    [Fact]
    public void AFaceGoneSinceTheScanRegistersNothing()
    {
        var collection = Path.Combine(_folder.Path, "NotoSerif.otc");
        File.Copy(TestFonts.DejaVuSansPath("Regular"), collection, overwrite: true);
        var registry = new FontRegistry();

        var exception = Assert.Throws<IOException>(() => registry.RegisterSystemFamily("Noto Serif", _catalog));

        Assert.Equal($"Face 1 of {collection}: the file has changed since the search, and has no such face now.", exception.Message);
        Assert.IsType<ArgumentOutOfRangeException>(exception.InnerException);
        Assert.Empty(registry.Families);
    }

    // A face of the family at 700 that the listing reads as usable and Register refuses: an hhea too short to read, or
    // CFF outlines of the charstring type it doesn't take.
    private static byte[] Unloadable(string family, string fault)
    {
        var font = new TestFontBuilder().Names(family + "-Bold", family, "Bold").Os2(4, 700, 0x0020);
        return (fault == "hhea"
            ? font.Table("hhea", new byte[10])
            : font.CffOutlines(new TestCffBuilder().TopDict(0x0C06, TestCffBuilder.Operands(1)).Build().Data)).Build();
    }

    private static (string? PostScriptName, bool Substituted) Matched(FontRegistry registry, string family, int weight)
    {
        var match = registry.Match(family, weight, italic: false);
        Assert.NotNull(match);
        return (match.Face.Font.PostScriptName, match.Substituted);
    }

    // The line in the family, in regular and in bold, on a PDF/A-2b A5 page, as CollectionDocumentTests draws it.
    private static byte[] Draw(FontRegistry fonts, string family) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(fonts).Deterministic().Conformance(PdfConformance.PdfA2b));
        document.Page(page =>
        {
            page.Size(PageSize.A5);
            page.Margin(36);
            page.Content().Column(column =>
            {
                column.Item().Text(Line).FontFamily(family).FontSize(14).Weight(FontWeight.Normal);
                column.Item().Text(Line).FontFamily(family).FontSize(14).Weight(FontWeight.Bold);
            });
        });
    }).ToBytes();
}
