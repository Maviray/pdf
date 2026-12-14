using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Tests.Validation;

// The reference hyphenator the paragraph sampler's hyphens are checked against (P3.16 plan, ruling 4), on the patterns
// package's own files: P3.12's sample words, two exceptions of hyph-en-us.tex, and a Turkish word that starts with I.
public sealed class LiangReferenceTests
{
    [Theory]
    [InlineData("hyph-de-1996.tex", 2, 2, "de-DE", "Zahlungsbedingungen", "Zah-lungs-be-din-gun-gen")]
    [InlineData("hyph-de-1996.tex", 2, 2, "de-DE", "Stra\u00DFenbahn", "Stra-\u00DFen-bahn")]
    [InlineData("hyph-en-gb.tex", 2, 3, "en-GB", "organisation", "or-gan-isa-tion")]
    [InlineData("hyph-en-us.tex", 2, 3, "en-US", "organization", "or-ga-ni-za-tion")]
    [InlineData("hyph-ru.tex", 2, 2, "ru-RU", "\u0434\u043E\u043A\u0443\u043C\u0435\u043D\u0442\u0430\u0446\u0438\u044F", "\u0434\u043E-\u043A\u0443-\u043C\u0435\u043D-\u0442\u0430-\u0446\u0438\u044F")]
    [InlineData("hyph-tr.tex", 2, 2, "tr-TR", "kitaplar\u0131m\u0131z", "ki-tap-la-r\u0131-m\u0131z")]
    [InlineData("hyph-tr.tex", 2, 2, "tr-TR", "\u0130stanbul", "\u0130s-tan-bul")]
    public void ItHyphenatesTheSampleWords(string fileName, int leftMin, int rightMin, string culture, string word, string hyphenated) =>
        Assert.Equal(hyphenated, Hyphenated(LiangReference.Read(fileName, leftMin, rightMin), word, culture));

    // present is an exception without hyphens, so it has no points, though the patterns would give it some; ta-ble is one
    // with a hyphen.
    [Theory]
    [InlineData("present", "present")]
    [InlineData("table", "ta-ble")]
    public void ExceptionsComeFirst(string word, string hyphenated) =>
        Assert.Equal(hyphenated, Hyphenated(LiangReference.Read("hyph-en-us.tex", 2, 3), word, "en-US"));

    // A Turkish word that starts with I. hyph-tr.tex gives the dotless i, U+0131, and the dotted i the same patterns, so
    // the casing can't move a point: the word splits the same lowercased with a dotless i, as Turkish lowercases I, or
    // with a dotted one, as English does. The library's Turkish casing is pinned by HyphenationCaseTests, and its
    // lowercasing of exceptions by LiangPatternsTests.
    [Theory]
    [InlineData("tr-TR")]
    [InlineData("en-US")]
    public void ATurkishWordThatStartsWithIHyphenatesUnderEitherCasing(string culture) =>
        Assert.Equal("I\u015F\u0131k-lan-d\u0131r-ma", Hyphenated(LiangReference.Read("hyph-tr.tex", 2, 2), "I\u015F\u0131kland\u0131rma", culture));

    // No point stands closer to an end than the minimums: hyph-en-us.tex's patterns allow or-ga-ni-za-tion, and with
    // minimums of 3 and 5 the first and the last point go.
    [Fact]
    public void TheMinimumsDropPointsNearTheEnds() =>
        Assert.Equal("orga-ni-zation", Hyphenated(LiangReference.Read("hyph-en-us.tex", 3, 5), "organization", "en-US"));

    private static string Hyphenated(LiangReference reference, string word, string culture)
    {
        var shown = new StringBuilder(word);
        foreach (var point in reference.Points(word, CultureInfo.GetCultureInfo(culture)).Reverse())
        {
            shown.Insert(point, '-');
        }

        return shown.ToString();
    }
}
