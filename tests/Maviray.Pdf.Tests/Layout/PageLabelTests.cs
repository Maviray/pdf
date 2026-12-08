using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Layout;

// A page's label in each format (spec PN-01; P3.9 plan, ruling 2). PDFium reads the same labels from /PageLabels: 26 is
// z, 27 aa, 52 ZZ, 53 AAA, and 3,999 mmmcmxcix.
public sealed class PageLabelTests
{
    [Theory]
    [InlineData(NumberFormat.LowerRoman, 1, "i")]
    [InlineData(NumberFormat.LowerRoman, 4, "iv")]
    [InlineData(NumberFormat.LowerRoman, 9, "ix")]
    [InlineData(NumberFormat.LowerRoman, 14, "xiv")]
    [InlineData(NumberFormat.LowerRoman, 40, "xl")]
    [InlineData(NumberFormat.LowerRoman, 90, "xc")]
    [InlineData(NumberFormat.LowerRoman, 400, "cd")]
    [InlineData(NumberFormat.LowerRoman, 900, "cm")]
    [InlineData(NumberFormat.LowerRoman, 1994, "mcmxciv")]
    [InlineData(NumberFormat.LowerRoman, 3998, "mmmcmxcviii")]
    [InlineData(NumberFormat.LowerRoman, 3999, "mmmcmxcix")]
    [InlineData(NumberFormat.UpperRoman, 3999, "MMMCMXCIX")]
    public void RomanNumeralsRunToThreeThousandNineHundredNinetyNine(NumberFormat format, int number, string text) =>
        Assert.Equal(text, new PageLabel(number, format).ToString());

    [Theory]
    [InlineData(NumberFormat.LowerLetters, 1, "a")]
    [InlineData(NumberFormat.LowerLetters, 26, "z")]
    [InlineData(NumberFormat.LowerLetters, 27, "aa")]
    [InlineData(NumberFormat.LowerLetters, 52, "zz")]
    [InlineData(NumberFormat.LowerLetters, 53, "aaa")]
    [InlineData(NumberFormat.LowerLetters, 79, "aaaa")]
    [InlineData(NumberFormat.UpperLetters, 52, "ZZ")]
    [InlineData(NumberFormat.UpperLetters, 53, "AAA")]
    public void LettersRepeatPastZ(NumberFormat format, int number, string text) =>
        Assert.Equal(text, new PageLabel(number, format).ToString());

    // PN-04: letters end where Roman numerals do. 3,999 is u, 154 times.
    [Fact]
    public void LettersRunToThreeThousandNineHundredNinetyNine() =>
        Assert.Equal(new string('u', 154), new PageLabel(3999, NumberFormat.LowerLetters).ToString());

    [Theory]
    [InlineData(NumberFormat.LowerRoman)]
    [InlineData(NumberFormat.UpperRoman)]
    [InlineData(NumberFormat.LowerLetters)]
    [InlineData(NumberFormat.UpperLetters)]
    public void ANumberPastThreeThousandNineHundredNinetyNineThrows(NumberFormat format) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageLabel(4000, format).ToString());

    [Fact]
    public void DecimalHasNoGrouping() => Assert.Equal("12345", new PageLabel(12345, NumberFormat.Decimal).ToString());
}
