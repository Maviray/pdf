using System.Text;
using Maviray.Pdf.Text.Unicode;

namespace Maviray.Pdf.Text.Hyphenation;

/// <summary>
/// Lowercases a word for its language's patterns (spec HY-01; P3.11 plan, ruling 6), with no culture data or ICU (T-01):
/// each rune by its simple lowercase mapping in the generated table, from <c>UnicodeData.txt</c>, after Turkish and
/// Azerbaijani <c>I</c> becomes dotless <c>ı</c>. The table already maps <c>İ</c> to <c>i</c>, as both languages want.
/// No simple mapping changes a code point's UTF-16 length.
/// </summary>
internal static class HyphenationCase
{
    private const int DotlessI = 0x0131;

    /// <summary><paramref name="word"/>, lowercased by the casing of <paramref name="language"/>, a BCP 47 tag.</summary>
    public static string Lower(ReadOnlySpan<char> word, string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        var turkic = IsTurkic(language);
        var lowered = new StringBuilder(word.Length);
        Span<char> units = stackalloc char[2];
        foreach (var rune in word.EnumerateRunes())
        {
            var lower = turkic && rune.Value == 'I' ? new Rune(DotlessI) : SimpleLowercase(rune);
            lowered.Append(units[..lower.EncodeToUtf16(units)]);
        }

        return lowered.ToString();
    }

    private static Rune SimpleLowercase(Rune rune)
    {
        var index = LowercaseData.CodePoints.BinarySearch(rune.Value);
        return index >= 0 ? new Rune(LowercaseData.Lowercases[index]) : rune;
    }

    private static bool IsTurkic(string language)
    {
        var dash = language.IndexOf('-', StringComparison.Ordinal);
        var primary = dash >= 0 ? language.AsSpan(0, dash) : language.AsSpan();
        return primary.Equals("tr", StringComparison.OrdinalIgnoreCase) || primary.Equals("az", StringComparison.OrdinalIgnoreCase);
    }
}
