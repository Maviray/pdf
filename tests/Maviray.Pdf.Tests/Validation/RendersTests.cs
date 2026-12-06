using System.Runtime.CompilerServices;
using System.Text;
using Xunit.Sdk;

namespace Maviray.Pdf.Tests.Validation;

// Approved renders (spec VR-03; P2.22 plan, ruling 4), on documents of A5 pages made here. Each test has folders of its
// own and sets the setups. A first check leaves each page's render and fails; approving moves the renders in, as a
// maintainer copies them from CI's files.
public sealed class RendersTests
{
    private static readonly RenderSetup Setup = new("linux-x64", "20261201T000000Z", "24.02.0", "159.0.8149.0", "5.15.2");

    [Fact]
    public void TheDifferencesNameEachValue()
    {
        var current = new RenderSetup("win-x64", "", "26.09.0", "159.0.8149.0", "5.15.3");

        Assert.Equal(
            ["platform: linux-x64 → win-x64", "ubuntuSnapshot: 20261201T000000Z → none", "poppler: 24.02.0 → 26.09.0", "pypdfium2: 5.15.2 → 5.15.3"],
            RenderSetup.Differences(Setup, current));
        Assert.Empty(RenderSetup.Differences(Setup, Setup with { }));
    }

    // A machine without poppler or pypdfium2 skips this, as it does the other validators' tests (VR-02).
    [Fact]
    public void TheCurrentSetupIsFound()
    {
        ExternalTool.Locate("pdftoppm");
        var current = RenderSetup.Current;
        if (current.Pypdfium2.Length == 0)
        {
            ExternalTool.Unavailable("pypdfium2 is not installed, so its version can't be read. Install it with 'pip install pypdfium2==5.15.2'.");
        }

        Assert.Equal(System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier, current.Platform);
        Assert.Equal(Environment.GetEnvironmentVariable("MAVIRAY_PDF_UBUNTU_SNAPSHOT") ?? "", current.UbuntuSnapshot);
        Assert.Matches(@"^[0-9]+\.[0-9]+\.[0-9]+$", current.Poppler);
        Assert.Matches(@"^[0-9]+\.[0-9]+\.[0-9]+$", current.Pypdfium2);
        Assert.Matches(@"^[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+", current.Pdfium);
    }

    [Fact]
    public void TheManifestHoldsEachValue()
    {
        var path = Path.Combine(Folders().Approved, "setup.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """
            {
              "platform": "linux-x64",
              "ubuntuSnapshot": "20261201T000000Z",
              "poppler": "24.02.0",
              "pdfium": "159.0.8149.0",
              "pypdfium2": "5.15.2"
            }
            """);

        Assert.Equal(Setup, RenderSetup.Read(path));
    }

    [Fact]
    public void ADifferentSetupComparesNothingAndWarns()
    {
        var folders = Folders();
        var path = Save(Letter("Summe 1234"));
        var other = Setup with { Platform = "win-x64", UbuntuSnapshot = "" };
        var warnings = new List<string>();

        Renders.Check(path, "letter", [Renderer.Poppler, Renderer.Pdfium], folders.Approved, folders.Generated, Setup, other, false, warnings.Add);
        var failure = Assert.Throws<FailException>(() =>
            Renders.Check(path, "letter", [Renderer.Poppler], folders.Approved, folders.Generated, Setup, other, true, warnings.Add));

        var warning = Assert.Single(warnings);
        Assert.Contains("letter", warning, StringComparison.Ordinal);
        Assert.Contains("platform: linux-x64 → win-x64; ubuntuSnapshot: 20261201T000000Z → none", warning, StringComparison.Ordinal);
        Assert.Contains("platform: linux-x64 → win-x64; ubuntuSnapshot: 20261201T000000Z → none", failure.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(folders.Generated));
    }

    [Fact]
    public void AMissingApprovedRenderFailsAndLeavesTheNewOne()
    {
        var folders = Folders();
        var path = Save(Letter("Summe 1234", "Seite 2"));

        var failure = Assert.Throws<FailException>(() => Check(path, folders));

        Assert.Contains("letter, page 1, poppler: no approved render", failure.Message, StringComparison.Ordinal);
        Assert.Contains("letter, page 2, poppler: no approved render", failure.Message, StringComparison.Ordinal);
        Assert.True(Pillow.Read(Path.Combine(folders.Generated, "poppler", "letter-2.png")).IsSameAs(Poppler.RenderPage(path, 2, Renders.Resolution)));
    }

    [Fact]
    public void AMatchingRenderPasses()
    {
        var folders = Folders();
        var path = Save(Letter("Summe 1234"));
        Assert.Throws<FailException>(() => Check(path, folders, Renderer.Poppler, Renderer.Pdfium));
        Approve(folders);

        Check(path, folders, Renderer.Poppler, Renderer.Pdfium);

        Assert.True(File.Exists(Path.Combine(folders.Approved, "pdfium", "letter-1.png")));
        Assert.Empty(Directory.GetFiles(folders.Generated, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void AChangedPageLeavesItsRenderAndADiffAndFails()
    {
        var folders = Folders();
        Assert.Throws<FailException>(() => Check(Save(Letter("Summe 1234"), "before"), folders));
        Approve(folders);
        var changed = Save(Letter("Summe 1235"), "after");

        var failure = Assert.Throws<FailException>(() => Check(changed, folders));

        var match = System.Text.RegularExpressions.Regex.Match(
            failure.Message, @"letter, page 1, poppler: (\d+) pixels differ, in the box at \((\d+), (\d+)\), (\d+) × (\d+) pixels");
        Assert.True(match.Success, failure.Message);
        var render = Poppler.RenderPage(changed, 1, Renders.Resolution);
        Assert.True(Pillow.Read(Path.Combine(folders.Generated, "poppler", "letter-1.png")).IsSameAs(render));
        var diff = PpmImage.Parse(File.ReadAllBytes(Path.Combine(folders.Generated, "poppler", "letter-1-diff.ppm")));
        Assert.Equal((render.Width, render.Height), (diff.Width, diff.Height));
        var red = Enumerable.Range(0, diff.Height).Sum(y => Enumerable.Range(0, diff.Width).Count(x => diff.GetPixel(x, y) == (255, 0, 0)));
        Assert.Equal(int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), red);
        Assert.Equal(((byte)223, (byte)223, (byte)223), diff.GetPixel(0, 0)); // white, faded to grey
    }

    [Fact]
    public void AChangedPageCountFails()
    {
        var folders = Folders();
        Assert.Throws<FailException>(() => Check(Save(Letter("Summe 1234", "Seite 2"), "two"), folders));
        Approve(folders);

        var failure = Assert.Throws<FailException>(() => Check(Save(Letter("Summe 1234"), "one"), folders));

        Assert.Contains("letter has 1 page, and poppler has approved renders of 2", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ACorruptApprovedRenderFailsNamingIt()
    {
        var folders = Folders();
        var path = Save(Letter("Summe 1234"));
        Assert.Throws<FailException>(() => Check(path, folders));
        Approve(folders);
        var approved = Path.Combine(folders.Approved, "poppler", "letter-1.png");
        File.WriteAllBytes(approved, Encoding.ASCII.GetBytes("not a PNG"));

        var failure = Assert.Throws<FailException>(() => Check(path, folders));

        Assert.Contains($"letter, page 1, poppler: the approved render {approved} can't be read", failure.Message, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(folders.Generated, "poppler", "letter-1.png")));
    }

    [Fact]
    public void AnApprovedRenderOfAnotherSizeFails()
    {
        var folders = Folders();
        Assert.Throws<FailException>(() => Check(Save(Letter("Summe 1234"), "a5"), folders));
        Approve(folders);

        var failure = Assert.Throws<FailException>(() => Check(Save(Letter(PageSize.A4, "Summe 1234"), "a4"), folders));

        Assert.Contains("letter, page 1, poppler: the render is 1191 × 1684 pixels, and the approved one 840 × 1191", failure.Message, StringComparison.Ordinal);
    }

    private static void Check(string path, (string Approved, string Generated) folders, params Renderer[] renderers) =>
        Renders.Check(path, "letter", renderers.Length == 0 ? [Renderer.Poppler] : renderers, folders.Approved, folders.Generated, Setup, Setup, true, _ => Assert.Fail("No warning was expected."));

    /// <summary>Moves every render a check left into the approved folder, as a maintainer approves CI's renders.</summary>
    private static void Approve((string Approved, string Generated) folders)
    {
        foreach (var render in Directory.GetFiles(folders.Generated, "*.png", SearchOption.AllDirectories))
        {
            var target = Path.Combine(folders.Approved, Path.GetRelativePath(folders.Generated, render));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(render, target, overwrite: true);
        }

        Directory.Delete(folders.Generated, recursive: true);
    }

    private static (string Approved, string Generated) Folders([CallerMemberName] string test = "")
    {
        var root = Path.Combine(AppContext.BaseDirectory, "generated", nameof(RendersTests), test);
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }

        return (Path.Combine(root, "approved"), Path.Combine(root, "generated"));
    }

    private static string Save(Document document, string name = "letter", [CallerMemberName] string test = "") =>
        GeneratedFiles.Save(document.ToBytes(), name: $"{test}-{name}");

    private static Document Letter(params string[] pages) => Letter(PageSize.A5, pages);

    /// <summary>One page for each text, with margins of 20 mm and Noto Sans at 10 pt.</summary>
    private static Document Letter(PageSize size, params string[] pages) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(new FontRegistry().RegisterNotoSans()).Deterministic());
        document.Page(page =>
        {
            page.Size(size);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans").FontSize(10));
            page.Content().Column(column =>
            {
                for (var index = 0; index < pages.Length; index++)
                {
                    if (index > 0)
                    {
                        column.Item().PageBreak();
                    }

                    column.Item().Text(pages[index]);
                }
            });
        });
    });
}
