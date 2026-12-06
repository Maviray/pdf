using System.Collections.Concurrent;
using System.Diagnostics;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Layout;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Fonts.Layout;

/// <summary>
/// Checks the layout tables' readers against fontTools, which we didn't write (P3 kerning, ligatures and benchmarks spec,
/// OT-02; P3.2 plan, ruling 14). For Noto Sans in four faces and DejaVu Sans in two, both select the same lookups, and
/// give every pair of glyphs the same kerning, every listed ligature the same result, the legacy table the same pairs,
/// and every glyph the same GDEF classes and mark sets.
/// </summary>
public sealed class OpenTypeAgreementTests
{
    public static TheoryData<string, string> Fonts => new()
    {
        { "Noto Sans", "Regular" },
        { "Noto Sans", "Bold" },
        { "Noto Sans", "Italic" },
        { "Noto Sans", "BoldItalic" },
        { "DejaVu Sans", "Regular" },
        { "DejaVu Sans", "Bold" },
    };

    [Theory]
    [MemberData(nameof(Fonts))]
    public void OurLayoutAgreesWithFontTools(string family, string style)
    {
        var (path, font) = family == "Noto Sans"
            ? (TestFonts.NotoSansPath(style), TestFonts.NotoSans(style))
            : (TestFonts.DejaVuSansPath(style), TestFonts.DejaVuSans(style));
        var theirs = FontTools.Layout(path);
        var layout = font.Layout;

        Assert.Empty(layout.IgnoredTables);
        Assert.Equal(theirs.KernLookups, layout.KerningLookups.Select(l => l.Index));
        Assert.Equal(theirs.LigaLookups, layout.LigatureLookups.Select(l => l.Index));
        Assert.True(theirs.Pairs.Count > 1000, $"fontTools gives only {theirs.Pairs.Count} kerning pairs.");

        var clock = Stopwatch.StartNew();
        var differences = new ConcurrentQueue<string>();
        Pairs(font, differences, (first, second) =>
        {
            int firstAdvance = 0, secondAdvance = 0;
            foreach (var lookup in layout.KerningLookups)
            {
                if (lookup.TryGetAdjustment(first, second, out var a, out var b))
                {
                    firstAdvance += a;
                    secondAdvance += b;
                }
            }

            var expected = theirs.Pairs.GetValueOrDefault((first, second));
            return (firstAdvance, secondAdvance) == expected ? null : $"kerning ({first}, {second}): fontTools gives {expected}, we give {(firstAdvance, secondAdvance)}";
        });

        if (theirs.Legacy is { } legacyPairs)
        {
            Assert.True(font.TryGetTable("kern", out var kern));
            var legacy = Assert.IsType<LegacyKerningTable>(LegacyKerningTable.Read(kern));
            Pairs(font, differences, (left, right) =>
            {
                var expected = legacyPairs.GetValueOrDefault((left, right));
                var ours = legacy.Adjustment(left, right);
                return ours == expected ? null : $"legacy ({left}, {right}): fontTools gives {expected}, we give {ours}";
            });
        }

        foreach (var (lookupIndex, glyphs, ligature, length) in theirs.Ligatures)
        {
            var lookup = layout.LigatureLookups.Single(l => l.Index == lookupIndex);
            var ours = lookup.TryMatch(glyphs, out var made, out var taken) ? (made, taken) : (-1, 0);
            if (ours != (ligature, length))
            {
                differences.Enqueue($"ligature [{string.Join(", ", glyphs)}] in lookup {lookupIndex}: fontTools gives {(ligature, length)}, we give {ours}");
            }
        }

        var definitions = Assert.IsType<GlyphDefinitionTable>(layout.GlyphDefinitions);
        var markSets = theirs.MarkSets ?? [];
        for (var glyph = 0; glyph < font.GlyphCount; glyph++)
        {
            var id = (ushort)glyph;
            if (definitions.GlyphClass(id) != theirs.GlyphClasses?.GetValueOrDefault(glyph)
                || definitions.MarkAttachmentClass(id) != theirs.AttachmentClasses?.GetValueOrDefault(glyph)
                || Enumerable.Range(0, markSets.Count + 1).Any(set => definitions.IsInMarkSet((ushort)set, id) != (set < markSets.Count && markSets[set].Contains(glyph))))
            {
                differences.Enqueue($"GDEF glyph {glyph}: fontTools and we read it differently");
            }
        }

        Assert.True(differences.IsEmpty, $"{differences.Count} differences. The first: {string.Join("; ", differences.Take(10))}");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), $"The comparison took {clock.Elapsed}.");
    }

    // Applies compare to every pair of the font's glyphs, the first glyphs in parallel, and queues each difference.
    private static void Pairs(TrueTypeFont font, ConcurrentQueue<string> differences, Func<ushort, ushort, string?> compare) =>
        Parallel.For(0, font.GlyphCount, first =>
        {
            for (var second = 0; second < font.GlyphCount; second++)
            {
                if (compare((ushort)first, (ushort)second) is { } difference)
                {
                    differences.Enqueue(difference);
                }
            }
        });
}
