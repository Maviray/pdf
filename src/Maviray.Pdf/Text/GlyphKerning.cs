using Maviray.Pdf.Fonts;

namespace Maviray.Pdf.Text;

/// <summary>
/// Kerning (spec KL-02; P3.3 plan, ruling 2): for each glyph of a prepared paragraph, the points added after it. It works
/// on runs of consecutive code points with one span and one font, in a span that kerns; code points without glyphs don't
/// end a run, whatever font they resolved to, so a fallback font's letters kern across a soft hyphen. Each of the font's
/// <c>kern</c> lookups walks the run in turn, skipping the glyphs its flags ignore, and their values add up. A pair's
/// first advance goes after the glyph just before its second glyph, so a mark the lookup skips stays over its base, and
/// its second advance after the second glyph. A font without those lookups takes its legacy <c>kern</c> table's value
/// for each pair of adjacent glyphs. Values are summed in font units, then scaled once.
/// </summary>
internal static class GlyphKerning
{
    /// <param name="spans">The paragraph's spans.</param>
    /// <param name="codePointSpans">Each code point's span, with a sentinel at the end.</param>
    /// <param name="codePointFonts">Each code point's font, as an index in its span's fonts, with a sentinel at the end.</param>
    /// <param name="glyphStarts">Where each code point's glyphs start, with the glyph count at the end.</param>
    /// <param name="glyphs">The paragraph's glyphs.</param>
    /// <returns>For each glyph, the kerning after it in points, 0 for none; empty when no glyph is kerned, so text that
    /// doesn't kern allocates nothing more.</returns>
    public static double[] Measure(IReadOnlyList<TextSpan> spans, int[] codePointSpans, int[] codePointFonts, int[] glyphStarts, PreparedGlyph[] glyphs)
    {
        double[]? kerning = null;
        var codePointCount = glyphStarts.Length - 1;
        int[]? units = null;
        for (var start = 0; start < codePointCount;)
        {
            if (glyphStarts[start] == glyphStarts[start + 1])
            {
                start++;
                continue;
            }

            var span = codePointSpans[start];
            var font = codePointFonts[start];
            var end = start + 1;
            while (end < codePointCount
                && (glyphStarts[end] == glyphStarts[end + 1] || (codePointSpans[end] == span && codePointFonts[end] == font)))
            {
                end++;
            }

            var style = spans[span].Style;
            var first = glyphStarts[start];
            var last = glyphStarts[end];
            var typeface = style.Fonts[font];

            // A font without kerning data allocates nothing.
            if (style.Kerning && last - first > 1 && (typeface.Layout.KerningLookups.Count > 0 || typeface.Layout.LegacyKerning is not null))
            {
                units ??= new int[glyphs.Length];
                Kern(typeface, glyphs, first, last, units);
                var scale = style.Size / typeface.UnitsPerEm;
                for (var g = first; g < last; g++)
                {
                    if (units[g] != 0)
                    {
                        kerning ??= new double[glyphs.Length];
                        kerning[g] = units[g] * scale;
                    }
                }
            }

            start = end;
        }

        return kerning ?? [];
    }

    // Adds the run's kerning, in font units, after each of glyphs [first, last).
    private static void Kern(TrueTypeFont font, PreparedGlyph[] glyphs, int first, int last, int[] units)
    {
        var layout = font.Layout;
        if (layout.KerningLookups.Count > 0)
        {
            // By index, so no enumerator is allocated for each run.
            for (var l = 0; l < layout.KerningLookups.Count; l++)
            {
                var lookup = layout.KerningLookups[l];
                var previous = -1;
                for (var g = first; g < last; g++)
                {
                    var glyph = glyphs[g].GlyphId;
                    if (lookup.Filter.Ignores(glyph))
                    {
                        continue;
                    }

                    if (previous >= 0 && lookup.TryGetAdjustment(glyphs[previous].GlyphId, glyph, out var firstAdvance, out var secondAdvance))
                    {
                        units[g - 1] += firstAdvance;
                        units[g] += secondAdvance;
                    }

                    previous = g;
                }
            }
        }
        else if (layout.LegacyKerning is { } legacy)
        {
            for (var g = first + 1; g < last; g++)
            {
                units[g - 1] += legacy.Adjustment(glyphs[g - 1].GlyphId, glyphs[g].GlyphId);
            }
        }
    }
}
