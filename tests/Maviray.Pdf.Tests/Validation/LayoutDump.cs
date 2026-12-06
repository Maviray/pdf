using System.Globalization;
using System.Text.Json;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// What fontTools reads of a font's layout tables, with the P3.2 plan's rules applied (spec OT-02; P3.2 plan, ruling 14):
/// the selected <c>kern</c> and <c>liga</c> lookups, every non-zero kerning pair, the legacy <c>kern</c> table's pairs
/// (null without one), the ligature rule's result on each listed ligature (−1 where none forms), and GDEF's classes and
/// mark sets (null without GDEF).
/// </summary>
internal sealed record LayoutDump(
    IReadOnlyList<int> KernLookups,
    IReadOnlyList<int> LigaLookups,
    IReadOnlyDictionary<(int First, int Second), (int FirstAdvance, int SecondAdvance)> Pairs,
    IReadOnlyDictionary<(int Left, int Right), int>? Legacy,
    IReadOnlyList<(int Lookup, ushort[] Glyphs, int Ligature, int Length)> Ligatures,
    IReadOnlyDictionary<int, int>? GlyphClasses,
    IReadOnlyDictionary<int, int>? AttachmentClasses,
    IReadOnlyList<IReadOnlySet<int>>? MarkSets)
{
    public static LayoutDump Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var pairs = new Dictionary<(int, int), (int, int)>();
        foreach (var pair in root.GetProperty("pairs").EnumerateArray())
        {
            pairs[(pair[0].GetInt32(), pair[1].GetInt32())] = (pair[2].GetInt32(), pair[3].GetInt32());
        }

        Dictionary<(int, int), int>? legacy = null;
        if (root.GetProperty("legacy").ValueKind == JsonValueKind.Array)
        {
            legacy = [];
            foreach (var pair in root.GetProperty("legacy").EnumerateArray())
            {
                legacy[(pair[0].GetInt32(), pair[1].GetInt32())] = pair[2].GetInt32();
            }
        }

        var ligatures = root.GetProperty("ligatures").EnumerateArray()
            .Select(l => (l[0].GetInt32(), l[1].EnumerateArray().Select(g => (ushort)g.GetInt32()).ToArray(), l[2].GetInt32(), l[3].GetInt32()))
            .ToList();

        var gdef = root.GetProperty("gdef");
        var hasGdef = gdef.ValueKind == JsonValueKind.Object;
        return new LayoutDump(
            Integers(root.GetProperty("kernLookups")),
            Integers(root.GetProperty("ligaLookups")),
            pairs,
            legacy,
            ligatures,
            hasGdef ? Classes(gdef.GetProperty("classes")) : null,
            hasGdef ? Classes(gdef.GetProperty("attachments")) : null,
            hasGdef ? [.. gdef.GetProperty("markSets").EnumerateArray().Select(s => (IReadOnlySet<int>)Integers(s).ToHashSet())] : null);
    }

    private static List<int> Integers(JsonElement array) => [.. array.EnumerateArray().Select(e => e.GetInt32())];

    private static Dictionary<int, int> Classes(JsonElement classes) =>
        classes.EnumerateObject().ToDictionary(c => int.Parse(c.Name, CultureInfo.InvariantCulture), c => c.Value.GetInt32());
}
