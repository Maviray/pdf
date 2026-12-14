using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// A reference hyphenator for checking the library's hyphens (P3.16 plan, ruling 4): Liang's algorithm over one of the
/// patterns package's files, written from the algorithm and sharing nothing with the library's own reader. It reads the
/// file's <c>\patterns{...}</c> and <c>\hyphenation{...}</c> blocks, with <c>%</c> comments dropped.
/// </summary>
internal sealed class LiangReference
{
    private readonly Dictionary<string, int[]> _patterns;
    private readonly Dictionary<string, int[]> _exceptions;
    private readonly int _leftMin;
    private readonly int _rightMin;

    private LiangReference(Dictionary<string, int[]> patterns, Dictionary<string, int[]> exceptions, int leftMin, int rightMin)
    {
        _patterns = patterns;
        _exceptions = exceptions;
        _leftMin = leftMin;
        _rightMin = rightMin;
    }

    /// <summary>
    /// Reads the package's resource <paramref name="fileName"/>, such as <c>hyph-de-1996.tex</c>. No point is closer to a
    /// word's start than <paramref name="leftMin"/> letters, or to its end than <paramref name="rightMin"/>.
    /// </summary>
    public static LiangReference Read(string fileName, int leftMin, int rightMin)
    {
        using var stream = typeof(DefaultHyphenationPatterns).Assembly.GetManifestResourceStream(fileName)
            ?? throw new ArgumentException($"The patterns package has no resource {fileName}.", nameof(fileName));
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = string.Join('\n', reader.ReadToEnd().Split('\n').Select(WithoutComment));

        var patterns = new Dictionary<string, int[]>(StringComparer.Ordinal);
        foreach (var pattern in Block(text, @"\patterns{"))
        {
            var letters = new StringBuilder();
            var values = new List<int> { 0 };
            foreach (var character in pattern)
            {
                if (char.IsAsciiDigit(character))
                {
                    values[^1] = character - '0';
                }
                else
                {
                    letters.Append(character);
                    values.Add(0);
                }
            }

            patterns[letters.ToString()] = [.. values];
        }

        var exceptions = new Dictionary<string, int[]>(StringComparer.Ordinal);
        foreach (var exception in Block(text, @"\hyphenation{"))
        {
            var points = new List<int>();
            var word = new StringBuilder();
            foreach (var character in exception)
            {
                if (character == '-')
                {
                    points.Add(word.Length);
                }
                else
                {
                    word.Append(character);
                }
            }

            exceptions[word.ToString()] = [.. points];
        }

        return new LiangReference(patterns, exceptions, leftMin, rightMin);
    }

    /// <summary>
    /// The points where <paramref name="word"/> may break, each the number of letters before it, in order. The word is
    /// lowercased by <paramref name="culture"/> first, so <c>tr-TR</c> makes <c>I</c> into U+0131. An exception's hyphens
    /// are its points; otherwise they are the odd values Liang's patterns give over <c>.word.</c>.
    /// </summary>
    public IReadOnlyList<int> Points(string word, CultureInfo culture)
    {
        var lower = word.ToLower(culture);
        if (lower.Length != word.Length)
        {
            throw new ArgumentException($"{word} changes its length when lowercased, which the reference doesn't handle.", nameof(word));
        }

        IEnumerable<int> points;
        if (_exceptions.TryGetValue(lower, out var hyphens))
        {
            points = hyphens;
        }
        else
        {
            var dotted = "." + lower + ".";
            var values = new int[dotted.Length + 1];
            for (var start = 0; start < dotted.Length; start++)
            {
                for (var end = start + 1; end <= dotted.Length; end++)
                {
                    if (_patterns.TryGetValue(dotted[start..end], out var pattern))
                    {
                        for (var k = 0; k < pattern.Length; k++)
                        {
                            values[start + k] = Math.Max(values[start + k], pattern[k]);
                        }
                    }
                }
            }

            // The value between the word's letters point - 1 and point stands after the leading dot, at point + 1.
            points = Enumerable.Range(1, word.Length - 1).Where(point => values[point + 1] % 2 == 1);
        }

        return [.. points.Where(point => point >= _leftMin && point <= word.Length - _rightMin)];
    }

    private static string WithoutComment(string line) =>
        line.IndexOf('%', StringComparison.Ordinal) is var comment and >= 0 ? line[..comment] : line;

    // The entries of the block that starts with opening, up to its closing brace, split at white space. A file without
    // the block has no entries.
    private static string[] Block(string text, string opening)
    {
        var start = text.IndexOf(opening, StringComparison.Ordinal);
        if (start < 0)
        {
            return [];
        }

        start += opening.Length;
        var end = text.IndexOf('}', start);
        return text[start..end].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }
}
