using System.Text;

namespace Maviray.Pdf.Text.Hyphenation;

/// <summary>
/// Lowercases a word for its language's patterns (spec HY-01; P3.11 plan, ruling 6), with no culture data (T-01): each
/// rune by Unicode's simple case mapping, after Turkish and Azerbaijani <c>I</c> becomes dotless <c>ı</c> and their
/// <c>İ</c> becomes <c>i</c>.
/// </summary>
internal static class HyphenationCase
{
    private const int DotlessI = 0x0131;
    private const int DottedCapitalI = 0x0130;

    /// <summary><paramref name="word"/>, lowercased by the casing of <paramref name="language"/>, a BCP 47 tag.</summary>
    public static string Lower(ReadOnlySpan<char> word, string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        var turkic = IsTurkic(language);
        var lowered = new StringBuilder(word.Length);
        Span<char> units = stackalloc char[2];
        foreach (var rune in word.EnumerateRunes())
        {
            var lower = turkic && rune.Value == 'I' ? new Rune(DotlessI)
                : turkic && rune.Value == DottedCapitalI ? new Rune('i')
                : Rune.ToLowerInvariant(rune);
            lowered.Append(units[..lower.EncodeToUtf16(units)]);
        }

        return lowered.ToString();
    }

    private static bool IsTurkic(string language)
    {
        var dash = language.IndexOf('-', StringComparison.Ordinal);
        var primary = dash >= 0 ? language.AsSpan(0, dash) : language.AsSpan();
        return primary.Equals("tr", StringComparison.OrdinalIgnoreCase) || primary.Equals("az", StringComparison.OrdinalIgnoreCase);
    }
}
