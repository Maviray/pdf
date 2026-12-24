using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Fluent;

// A colour profile that can't be used (spec IC-05): reported once for each image file, the first time it is drawn.
public sealed class ColorProfileDiagnosticTests
{
    private const string Reason = "the profile is damaged: it has no 'acsp' signature";

    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")));

    [Fact]
    public void AnIgnoredProfileIsReportedOnceAtItsFirstDraw()
    {
        var damaged = ProfiledImages.Jpeg(Jpeg(3), DamagedProfile());
        var seen = new List<Diagnostic>();

        Document.Create(d =>
        {
            d.Settings(settings => settings.OnDiagnostic(seen.Add));
            d.Page(page => page.Content().Image(Jpeg(3)));
            d.Page(page => page.Content().Column(column =>
            {
                column.Item().Image(damaged);
                column.Item().Image(damaged);
            }));
            d.Page(page => page.Content().Image(damaged));
        }).ToBytes();

        var diagnostic = Assert.Single(seen);
        Assert.Equal(DiagnosticKind.ColorProfileIgnored, diagnostic.Kind);
        Assert.Equal(2, diagnostic.PageNumber);
        Assert.Equal("Page 2 > Content > Column > Item 1 > Image", diagnostic.ElementPath);
        Assert.Equal("The JPEG of 16 \u00D7 8 pixels has a colour profile that is ignored: " + Reason + ".", diagnostic.Message);
    }

    [Fact]
    public void EachFileIsReported()
    {
        var seen = new List<Diagnostic>();

        Document.Create(d =>
        {
            d.Settings(settings => settings.OnDiagnostic(seen.Add));
            d.Page(page => page.Content().Column(column =>
            {
                column.Item().Image(ProfiledImages.Jpeg(Jpeg(3), DamagedProfile()));
                column.Item().Image(ProfiledImages.Png(new TestPngBuilder(4, 2, 2, 8).Build(), DamagedProfile()));
            }));
        }).ToBytes();

        Assert.Equal(
            [
                "The JPEG of 16 \u00D7 8 pixels has a colour profile that is ignored: " + Reason + ".",
                "The PNG of 4 \u00D7 2 pixels has a colour profile that is ignored: " + Reason + ".",
            ],
            seen.Select(diagnostic => diagnostic.Message));
        Assert.All(seen, diagnostic => Assert.Equal(DiagnosticKind.ColorProfileIgnored, diagnostic.Kind));
    }

    // A profile without the tags that draw its colours (spec IC-06) is reported as a damaged one is, once for each file.
    [Fact]
    public void AProfileWithoutItsTagsIsReported()
    {
        var jpeg = ProfiledImages.Jpeg(Jpeg(3), TestProfiles.RenameTag(TestProfiles.DisplayP3V2, "bTRC", "bTRX"));
        var png = ProfiledImages.Png(new TestPngBuilder(4, 2, 0, 8).Build(), new TestProfileBuilder("GRAY").Tags(("wtpt", "XYZ ")).Build());
        var seen = new List<Diagnostic>();

        Document.Create(d =>
        {
            d.Settings(settings => settings.OnDiagnostic(seen.Add));
            d.Page(page => page.Content().Column(column =>
            {
                column.Item().Image(jpeg);
                column.Item().Image(png);
                column.Item().Image(jpeg);
                column.Item().Image(png);
            }));
        }).ToBytes();

        Assert.Equal(
            [
                "The JPEG of 16 \u00D7 8 pixels has a colour profile that is ignored: the profile has no 'bTRC' tag, and no 'A2B0' tag, to draw its colours.",
                "The PNG of 4 \u00D7 2 pixels has a colour profile that is ignored: the profile has no 'kTRC' tag, and no 'A2B0' tag, to draw its colours.",
            ],
            seen.Select(diagnostic => diagnostic.Message));
        Assert.All(seen, diagnostic => Assert.Equal(DiagnosticKind.ColorProfileIgnored, diagnostic.Kind));
    }

    [Fact]
    public void AKeptProfileIsntReported()
    {
        var seen = new List<Diagnostic>();

        Document.Create(d =>
        {
            d.Settings(settings => settings.OnDiagnostic(seen.Add));
            d.Page(page => page.Content().Column(column =>
            {
                column.Item().Image(ProfiledImages.Jpeg(Jpeg(3), TestProfiles.DisplayP3V4));
                column.Item().Image(Jpeg(3, scan: 2));
            }));
        }).ToBytes();

        Assert.Empty(seen);
    }

    [Fact]
    public void ARefusedCmykJpegIsntReported()
    {
        var seen = new List<Diagnostic>();
        var document = Document.Create(d =>
        {
            d.Settings(settings => settings.Fonts(Fonts).Conformance(PdfConformance.PdfA2b).OnDiagnostic(seen.Add));
            d.Page(page => page.Content().Image(ProfiledImages.Jpeg(Jpeg(4), TestProfiles.DisplayP3V4)));
        });

        Assert.Throws<InvalidOperationException>(document.ToBytes);
        Assert.Empty(seen);
    }

    [Fact]
    public void TheKindIsFour() => Assert.Equal(4, (int)DiagnosticKind.ColorProfileIgnored);

    // A JPEG of 16 x 8 pixels with the components given.
    private static byte[] Jpeg(int components, byte scan = 1) =>
        new TestJpegBuilder().Tables().Frame(16, 8, components).Scan(scan, 2, 3).End().Build();

    // Display P3 without its 'acsp' signature.
    private static byte[] DamagedProfile()
    {
        var profile = TestProfiles.DisplayP3V2;
        profile[36] = (byte)'x';
        return profile;
    }
}
