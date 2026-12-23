using System.Runtime.CompilerServices;
using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// <see cref="Pillow.ReadInSrgb"/> (P4.4 plan, ruling 5): an image read through the profile its file carries, into sRGB.
/// Each quadrant's centre must be within 2 of what Pillow 13.0.0 with LittleCMS 2.19 gave, since CI's Pillow may round
/// otherwise. No test profile tells the intents apart: each gives the same colours at all four, so neither these tests
/// nor the colour sampler's show the intent the script asks for, relative colorimetric.
/// </summary>
public sealed class PillowSrgbTests
{
    private const int Tolerance = 2;

    private static readonly (int X, int Y)[] Centres = [(12, 8), (36, 8), (12, 24), (36, 24)];

    // sGrey with a linear curve takes each of ColourImages.Greys, 40, 100, 160 and 220, to the sRGB grey of that light.
    private static readonly (byte R, byte G, byte B)[] LinearGreys =
        [(110, 110, 110), (168, 168, 168), (208, 208, 208), (239, 239, 239)];

    [Fact]
    public void AnRgbProfileIsApplied() =>
        AssertCentres(
            ProfiledImages.Jpeg(TestImages.Bytes("tones.jpg"), TestProfiles.DisplayP3V2),
            ".jpg",
            [(217, 69, 51), (38, 162, 80), (59, 101, 186), (214, 188, 53)]);

    [Fact]
    public void ACmykProfileIsApplied() =>
        AssertCentres(
            ProfiledImages.Jpeg(TestImages.Bytes("cmyk-adobe.jpg"), TestProfiles.Cmyk),
            ".jpg",
            [(0, 174, 239), (236, 0, 140), (255, 242, 0), (35, 31, 32)]);

    [Fact]
    public void APaletteIsReadThroughItsProfile() =>
        AssertCentres(
            ProfiledImages.Png(ColourImages.PalettePng(), TestProfiles.DisplayP3V2),
            ".png",
            [(216, 69, 50), (38, 162, 81), (61, 101, 186), (214, 189, 52)]);

    [Fact]
    public void AGreyProfileIsApplied() =>
        AssertCentres(ProfiledImages.Png(ColourImages.GreyPng(), TestProfiles.LinearGrey), ".png", LinearGreys);

    [Fact]
    public void A16BitGreyIsReadThroughItsProfile() =>
        AssertCentres(ProfiledImages.Png(ColourImages.GreyPng(16), TestProfiles.LinearGrey), ".png", LinearGreys);

    [Fact]
    public void A1BitGreyIsReadThroughItsProfile() =>
        AssertCentres(
            ProfiledImages.Png(ColourImages.BlackAndWhitePng(), TestProfiles.LinearGrey),
            ".png",
            [(0, 0, 0), (255, 255, 255), (255, 255, 255), (0, 0, 0)]);

    [Fact]
    public void ATransparentPaletteEntryIsCompositedOnWhite() =>
        AssertCentres(
            ProfiledImages.Png(ColourImages.PalettePng(transparent: 1), TestProfiles.DisplayP3V2),
            ".png",
            [(216, 69, 50), (255, 255, 255), (61, 101, 186), (214, 189, 52)]);

    [Fact]
    public void AnAlphaChannelIsCompositedOnWhite() =>
        AssertCentres(
            ProfiledImages.Png(ColourImages.TonesWithAlphaPng(), TestProfiles.DisplayP3V2),
            ".png",
            [(216, 69, 50), (38, 162, 81), (255, 255, 255), (214, 189, 52)]);

    [Fact]
    public void AnImageWithoutAProfileIsReadAsPpmReadsIt()
    {
        var path = TestImages.FilePath("tones.jpg");

        Assert.True(Pillow.ReadInSrgb(path).IsSameAs(Pillow.Read(path)));
    }

    private static void AssertCentres(
        byte[] image, string extension, (byte R, byte G, byte B)[] expected, [CallerMemberName] string name = "")
    {
        var read = Pillow.ReadInSrgb(GeneratedFiles.SaveAs(image, extension, name: name));

        var failures = new List<string>();
        for (var i = 0; i < Centres.Length; i++)
        {
            var (x, y) = Centres[i];
            var seen = read.GetPixel(x, y);
            var want = expected[i];
            if (Math.Abs(seen.R - want.R) > Tolerance || Math.Abs(seen.G - want.G) > Tolerance || Math.Abs(seen.B - want.B) > Tolerance)
            {
                failures.Add($"({x}, {y}): {seen}, want {want}");
            }
        }

        Assert.True(failures.Count == 0, $"{name}: {string.Join(" | ", failures)}");
    }
}
