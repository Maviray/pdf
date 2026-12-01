using System.Xml;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

// What XML 1.0 can't hold becomes U+FFFD, and everything else stays (E-02).
public sealed class XmlCharactersTests
{
    [Theory]
    [InlineData("a\u0000b", "a\uFFFDb")]
    [InlineData("\u0008\u000B\u000C\u001F", "\uFFFD\uFFFD\uFFFD\uFFFD")]
    [InlineData("\uFFFE\uFFFF", "\uFFFD\uFFFD")]
    public void ReplacesWhatXmlCantHold(string text, string expected) => Assert.Equal(expected, XmlCharacters.Clean(text));

    // Not InlineData: an attribute's strings are stored as UTF-8, which can't hold half a surrogate pair.
    [Fact]
    public void ReplacesEachLoneSurrogate()
    {
        Assert.Equal("a\uFFFD", XmlCharacters.Clean("a" + (char)0xD83D));
        Assert.Equal("\uFFFDa", XmlCharacters.Clean((char)0xDE00 + "a"));
        Assert.Equal("\uFFFD\uFFFD", XmlCharacters.Clean(new string([(char)0xDE00, (char)0xD83D])));
    }

    [Fact]
    public void KeepsEverythingElse()
    {
        var text = "Fatura – Счёт № 42\t\r\n\u007F\u0085\u009F\u2028\uFDD0\uFFFD" + char.ConvertFromUtf32(0x1F600) + char.ConvertFromUtf32(0x1FFFE);

        Assert.Same(text, XmlCharacters.Clean(text));
    }

    // Every UTF-16 unit, against the framework's own rule.
    [Fact]
    public void AgreesWithXmlConvert() => Assert.All(Enumerable.Range(0, 0x10000), unit =>
        Assert.Equal(XmlConvert.IsXmlChar((char)unit), XmlCharacters.Clean(((char)unit).ToString())[0] == unit));
}
