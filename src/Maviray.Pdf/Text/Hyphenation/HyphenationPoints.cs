using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Text.Hyphenation;

/// <summary>
/// Where a paragraph's words may be hyphenated (spec HY-01; P3.11 plan, ruling 8): in each span with patterns, each run of
/// letters, lowercased by the patterns' language, split at Liang's points. A point is kept only where a grapheme cluster
/// starts and no ligature joins the letters on its two sides. A run with a soft hyphen between the break opportunities
/// around it is the author's to break, so the patterns leave it alone.
/// </summary>
internal static class HyphenationPoints
{
    private const char SoftHyphen = (char)0x00AD;

    /// <summary>The UTF-16 indices of the points of <paramref name="text"/>, in order, or null when there are none.</summary>
    /// <param name="text">The paragraph's text.</param>
    /// <param name="spans">Its spans, whose styles give their patterns.</param>
    /// <param name="spanStarts">Where each span starts in <paramref name="text"/>, then the text's length.</param>
    /// <param name="clusterStarts">Whether a grapheme cluster starts at each UTF-16 index.</param>
    /// <param name="codePointAt">The code point that starts at each UTF-16 index.</param>
    /// <param name="ligatureContinuing">Each ligature's code points after its first cluster, as [first, end), in order.</param>
    /// <param name="breaks">The break opportunity before each UTF-16 index, before any point is added.</param>
    public static List<int>? Find(
        string text,
        IReadOnlyList<TextSpan> spans,
        IReadOnlyList<int> spanStarts,
        ReadOnlySpan<LineBreakKind> breaks,
        ReadOnlySpan<bool> clusterStarts,
        ReadOnlySpan<int> codePointAt,
        ReadOnlySpan<(int First, int End)> ligatureContinuing)
    {
        List<int>? points = null;
        for (var s = 0; s < spans.Count; s++)
        {
            if (spans[s].Style.Hyphenation is not { } patterns)
            {
                continue;
            }

            var end = spanStarts[s + 1];
            for (var i = spanStarts[s]; i < end;)
            {
                if (!IsLetterAt(text, i, end, out var width))
                {
                    i += width;
                    continue;
                }

                var start = i;
                while (i < end && IsLetterAt(text, i, end, out width))
                {
                    i += width;
                }

                if (JoinedBySoftHyphen(text, breaks, start, i))
                {
                    continue;
                }

                var lowered = HyphenationCase.Lower(text.AsSpan(start, i - start), patterns.Language);
                if (lowered.Length != i - start)
                {
                    // Lowercasing changed the word's length, so its points wouldn't fall between its letters.
                    continue;
                }

                foreach (var point in patterns.Points(lowered))
                {
                    var index = start + point;
                    if (clusterStarts[index] && !InsideLigature(ligatureContinuing, codePointAt[index]))
                    {
                        (points ??= []).Add(index);
                    }
                }
            }
        }

        return points;
    }

    // Whether one ligature draws the code points on both sides of a code point's start (KL-02).
    private static bool InsideLigature(ReadOnlySpan<(int First, int End)> continuing, int codePoint)
    {
        int low = 0, high = continuing.Length - 1;
        while (low <= high)
        {
            var middle = (low + high) / 2;
            if (codePoint < continuing[middle].First)
            {
                high = middle - 1;
            }
            else if (codePoint >= continuing[middle].End)
            {
                low = middle + 1;
            }
            else
            {
                return true;
            }
        }

        return false;
    }

    // Whether the code point at a UTF-16 index, read no further than end, is a letter; and its UTF-16 length.
    private static bool IsLetterAt(string text, int index, int end, out int width)
    {
        Rune.DecodeFromUtf16(text.AsSpan(index, end - index), out var rune, out width);
        return IsLetter(rune);
    }

    // A letter or a mark (Unicode L or M), by .NET's character data, which needs no culture (P3.11 plan, ruling 8). A lone
    // surrogate decodes as U+FFFD, which is neither.
    private static bool IsLetter(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter
            or UnicodeCategory.TitlecaseLetter or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter
            or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;

    // Whether a soft hyphen stands between the break opportunities around [start, end), across spans. The opportunity after
    // a soft hyphen is its own, so it doesn't bound the word (P3.11 review).
    private static bool JoinedBySoftHyphen(string text, ReadOnlySpan<LineBreakKind> breaks, int start, int end)
    {
        for (var i = start; i > 0; i--)
        {
            if (text[i - 1] == SoftHyphen)
            {
                return true;
            }

            if (breaks[i] != LineBreakKind.None)
            {
                break;
            }
        }

        for (var i = end; i < text.Length; i++)
        {
            if (breaks[i] != LineBreakKind.None)
            {
                break;
            }

            if (text[i] == SoftHyphen)
            {
                return true;
            }
        }

        return false;
    }
}
