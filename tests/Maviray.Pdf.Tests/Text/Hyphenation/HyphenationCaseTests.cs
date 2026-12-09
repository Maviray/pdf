using Maviray.Pdf.Text.Hyphenation;

namespace Maviray.Pdf.Tests.Text.Hyphenation;

// A word is lowercased by its language before the patterns see it (spec HY-01; P3.11 plan, ruling 6), by the simple
// case mappings of UnicodeData.txt 16.0.0, with no culture data or ICU (T-01): Turkish and Azerbaijani I is dotless,
// and every language's dotted capital I is i, as UnicodeData.txt maps it. CI runs these tests with globalization
// invariant too.
public sealed class HyphenationCaseTests
{
    [Theory]
    [InlineData("Istanbul", "tr", "\u0131stanbul")]
    [InlineData("Istanbul", "tr-TR", "\u0131stanbul")]
    [InlineData("Istanbul", "az", "\u0131stanbul")]
    [InlineData("Istanbul", "en", "istanbul")]
    [InlineData("\u0130zmir", "tr", "izmir")]
    [InlineData("\u0130zmir", "en", "izmir")]
    [InlineData("\u00C4pfel", "de", "\u00E4pfel")]
    [InlineData("\u0416\u0443\u043A", "ru", "\u0436\u0443\u043A")]
    [InlineData("TRAIN", "TR", "tra\u0131n")]
    public void AWordIsLoweredByItsLanguage(string word, string language, string lowered) =>
        Assert.Equal(lowered, HyphenationCase.Lower(word, language));
}
