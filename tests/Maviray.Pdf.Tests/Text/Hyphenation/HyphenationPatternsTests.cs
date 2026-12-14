using System.Text;

namespace Maviray.Pdf.Tests.Text.Hyphenation;

// HyphenationPatterns.FromTex (spec NA-01, HY-02): it checks its language as the metadata's is, and reads and checks the
// file at the call, so a malformed one never fails while a document is generated.
public sealed class HyphenationPatternsTests
{
    [Fact]
    public void NullArgumentsThrow()
    {
        Assert.Equal("language", Assert.Throws<ArgumentNullException>(() => HyphenationPatterns.FromTex(null!, TestHyphenationPatterns.Tex)).ParamName);
        Assert.Equal("content", Assert.Throws<ArgumentNullException>(() => HyphenationPatterns.FromTex("en", (string)null!)).ParamName);
        Assert.Equal("content", Assert.Throws<ArgumentNullException>(() => HyphenationPatterns.FromTex("en", (Stream)null!)).ParamName);
    }

    [Fact]
    public void ALanguageIsCheckedAsTheMetadatasIs()
    {
        var error = Assert.Throws<ArgumentException>(() => HyphenationPatterns.FromTex("de DE", TestHyphenationPatterns.Tex));

        Assert.Equal("language", error.ParamName);
        Assert.StartsWith("'de DE' isn't a language tag: write letters and digits in parts of 1 to 8, joined by hyphens, such as de-DE.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLanguageIsKept() => Assert.Equal("en-GB", HyphenationPatterns.FromTex("en-GB", TestHyphenationPatterns.Tex).Language);

    [Fact]
    public void AStreamIsReadInFullAtTheCall()
    {
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(TestHyphenationPatterns.Tex));

        var patterns = HyphenationPatterns.FromTex("en", stream);
        stream.Dispose();

        Assert.Equal([2, 6], patterns.Table.Points("hyphenation"));
    }

    [Fact]
    public void AMalformedFileFailsAtTheCall() =>
        Assert.Throws<FormatException>(() => HyphenationPatterns.FromTex("en", "\\patterns{ a12b }"));
}
