using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Writer;

/// <summary>
/// The ToUnicode CMap of an embedded font (spec F-09): it maps each CID to its text, so text copies out and searches
/// exactly, and a ligature as its letters (KL-02). It follows the standard form of Adobe's ToUnicode mapping files: one
/// two-byte code space, <c>bfchar</c> entries in CID order, at most 100 per block as the format allows, and UTF-16BE
/// destinations, so a character above U+FFFF is its surrogate pair, and a text of several characters their units run
/// together. CID 0, <c>.notdef</c>, has no entry.
/// </summary>
internal static class ToUnicodeCMap
{
    private const int EntriesPerBlock = 100;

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

    /// <param name="texts">The text of each CID, from CID 0, whose entry is ignored. Each is well-formed UTF-16, of 1 to
    /// 256 units.</param>
    /// <returns>The CMap as ASCII, every line ending with LF.</returns>
    public static byte[] Build(IReadOnlyList<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var text = new StringBuilder(Header);
        for (var first = 1; first < texts.Count; first += EntriesPerBlock)
        {
            var count = Math.Min(EntriesPerBlock, texts.Count - first);
            text.Append(CultureInfo.InvariantCulture, $"{count} beginbfchar\n");
            for (var cid = first; cid < first + count; cid++)
            {
                text.Append(CultureInfo.InvariantCulture, $"<{cid:X4}> <");
                foreach (var unit in texts[cid])
                {
                    text.Append(CultureInfo.InvariantCulture, $"{(int)unit:X4}");
                }

                text.Append(">\n");
            }

            text.Append("endbfchar\n");
        }

        text.Append(Footer);
        return Encoding.ASCII.GetBytes(text.ToString());
    }
}
