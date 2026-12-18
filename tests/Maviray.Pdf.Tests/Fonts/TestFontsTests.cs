using System.Security.Cryptography;

namespace Maviray.Pdf.Tests.Fonts;

public sealed class TestFontsTests
{
    // The checksums of NotoSans-v2.015 (notofonts/latin-greek-cyrillic), recorded in the P1.1 plan. A replaced or
    // re-encoded file fails here before any font test can pass for the wrong reason.
    [Theory]
    [InlineData("NotoSans-Regular.ttf", "478c558ea716033cd60c03438f628dfa75694dcf6b5f6d505a2f05fd2b4f3823")]
    [InlineData("NotoSans-Bold.ttf", "1df075a380fc7cb898acf64c1f7b3b4dd780de3caa860178bf929de35817a913")]
    [InlineData("NotoSans-Italic.ttf", "467e3f89eeca4108bb8710a2b9e0cf2281ac56d5b0609211a83776d0505eecb5")]
    [InlineData("NotoSans-BoldItalic.ttf", "1b602a9d6353be42c91df097a4857b69fa2696f26703d7a33b54a15d87c2622c")]
    [InlineData("OFL.txt", "cee9892f9f0cc8fe882c9e9537ee6a89621d86ee7ceaf70b02e2b2b1c25c061a")]
    public void NotoSansFilesAreTheRecordedRelease(string fileName, string sha256)
    {
        var bytes = File.ReadAllBytes(TestFonts.FilePath(fileName));

        Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    // The checksums of DejaVu Sans 2.37 (dejavu-fonts/dejavu-fonts, release version_2_37), recorded in the P2.20 plan.
    [Theory]
    [InlineData("DejaVuSans.ttf", "7da195a74c55bef988d0d48f9508bd5d849425c1770dba5d7bfc6ce9ed848954")]
    [InlineData("DejaVuSans-Bold.ttf", "e6476c1b80502924294eed40894c5b18e06c181444ca953e5334262df9c27724")]
    [InlineData("LICENSE", "7a083b136e64d064794c3419751e5c7dd10d2f64c108fe5ba161eae5e5958a93")]
    public void DejaVuFilesAreTheRecordedRelease(string fileName, string sha256)
    {
        var bytes = File.ReadAllBytes(TestFonts.DejaVuFilePath(fileName));

        Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    // The checksums of NotoSerif-v2.015 (notofonts/latin-greek-cyrillic), its unhinted CFF files, recorded in the P3.24
    // plan, ruling 1.
    [Theory]
    [InlineData("NotoSerif-Regular.otf", "effc8af8f0abbcca580d7f018f854ca6373dd981d807c0ea66e67439b12b981c")]
    [InlineData("NotoSerif-Bold.otf", "c855efec2da8ce202be462f089e6ee2446305d17503a29ddc5ca4847a294dca2")]
    [InlineData("OFL.txt", "cee9892f9f0cc8fe882c9e9537ee6a89621d86ee7ceaf70b02e2b2b1c25c061a")]
    public void NotoSerifFilesAreTheRecordedRelease(string fileName, string sha256)
    {
        var bytes = File.ReadAllBytes(TestFonts.NotoSerifFilePath(fileName));

        Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    // The cut that make_test_fonts.py makes from Noto Sans CJK SC Regular at notofonts/noto-cjk's tag Sans2.004, and
    // that repository's licence, recorded in the P3.24 plan, rulings 1 and 17.
    [Theory]
    [InlineData("NotoSansCJKsc-Regular-cut.otf", "b051a361515b621ed3254206e8ef71495641585edadea4c37e3ce706580f06d4")]
    [InlineData("LICENSE", "6a73f9541c2de74158c0e7cf6b0a58ef774f5a780bf191f2d7ec9cc53efe2bf2")]
    public void NotoSansCjkFilesAreTheRecordedCut(string fileName, string sha256)
    {
        var bytes = File.ReadAllBytes(TestFonts.NotoSansCjkFilePath(fileName));

        Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    // The collections that make_test_fonts.py --collections makes with fontTools 4.68.0, recorded in the P3.26 plan,
    // ruling 1.
    [Theory]
    [InlineData("DejaVu", "d8b79cba1fb6b372730291147d8425307e5ad7bc2a3de193778c15fef6b4f828")]
    [InlineData("NotoSerif", "d3fc97fa002fcb44e35aa830680240a77e61f149709f39cb63566c4214229595")]
    public void CollectionsAreTheRecordedBuild(string collection, string sha256)
    {
        var path = collection == "DejaVu" ? TestFonts.DejaVuSansCollectionPath() : TestFonts.NotoSerifCollectionPath();

        Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))));
    }
}
