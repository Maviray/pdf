using System.Globalization;
using System.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

/// <summary>
/// The ToUnicode CMap that makes text copy out (spec F-09): the standard form of Adobe's ToUnicode mapping, one
/// <c>bfchar</c> entry per CID in CID order, at most 100 per block, and a surrogate pair above U+FFFF.
/// </summary>
public sealed class ToUnicodeCMapTests
{
    private const string Header =
        "/CIDInit /ProcSet findresource begin\n"
        + "12 dict begin\n"
        + "begincmap\n"
        + "/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n"
        + "/CMapName /Adobe-Identity-UCS def\n"
        + "/CMapType 2 def\n"
        + "1 begincodespacerange\n"
        + "<0000> <FFFF>\n"
        + "endcodespacerange\n";

    private const string Footer =
        "endcmap\n"
        + "CMapName currentdict /CMapResource defineresource pop\n"
        + "end\n"
        + "end\n";

    [Fact]
    public void WritesTheStandardFormWithASurrogatePair()
    {
        var text = Encoding.ASCII.GetString(ToUnicodeCMap.Build(["", "A", "B", "\U0001F600"]));

        Assert.Equal(
            Header
            + "3 beginbfchar\n"
            + "<0001> <0041>\n"
            + "<0002> <0042>\n"
            + "<0003> <D83DDE00>\n"
            + "endbfchar\n"
            + Footer,
            text);
    }

    // Readers such as pdftotext make the spaces from the gaps between the characters, so only this shows that a space has a
    // character of its own, and which.
    [Fact]
    public void SpacesAreMapped()
    {
        var text = Encoding.ASCII.GetString(ToUnicodeCMap.Build(["", " ", "\u00A0", "\u202F", "\u2009", "A"]));

        Assert.Equal(
            Header
            + "5 beginbfchar\n"
            + "<0001> <0020>\n"
            + "<0002> <00A0>\n"
            + "<0003> <202F>\n"
            + "<0004> <2009>\n"
            + "<0005> <0041>\n"
            + "endbfchar\n"
            + Footer,
            text);
    }

    [Fact]
    public void SplitsIntoBlocksOf100()
    {
        string[] texts = ["", .. Enumerable.Range(1, 250).Select(cid => char.ConvertFromUtf32(0x4E00 + cid))];

        var text = Encoding.ASCII.GetString(ToUnicodeCMap.Build(texts));

        var headers = text.Split('\n').Where(line => line.EndsWith(" beginbfchar", StringComparison.Ordinal)).ToArray();
        Assert.Equal(["100 beginbfchar", "100 beginbfchar", "50 beginbfchar"], headers);
        var body = text[(text.IndexOf("endcodespacerange\n", StringComparison.Ordinal) + "endcodespacerange\n".Length)..];
        var entries = body.Split('\n').Where(line => line.StartsWith('<')).ToArray();
        Assert.Equal(250, entries.Length);
        Assert.Equal("<0001> <4E01>", entries[0]);
        Assert.Equal("<00FA> <4EFA>", entries[^1]);
        Assert.Equal(
            Enumerable.Range(1, 250).Select(cid => string.Create(CultureInfo.InvariantCulture, $"<{cid:X4}> <{0x4E00 + cid:X4}>")),
            entries);
    }

    // KL-02: a ligature maps to its letters, their UTF-16 units run together, a surrogate pair among them.
    [Fact]
    public void ALigatureMapsToItsLetters()
    {
        var text = Encoding.ASCII.GetString(ToUnicodeCMap.Build(["", "A", "fi", "\U0001F600x"]));

        Assert.Contains("<0002> <00660069>\n", text, StringComparison.Ordinal);
        Assert.Contains("<0003> <D83DDE000078>\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void WithOnlyNotdefThereAreNoEntries()
    {
        var text = Encoding.ASCII.GetString(ToUnicodeCMap.Build([""]));

        Assert.Equal(Header + Footer, text);
    }
}
