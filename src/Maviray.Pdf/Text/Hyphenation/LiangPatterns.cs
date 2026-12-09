namespace Maviray.Pdf.Text.Hyphenation;

/// <summary>
/// A language's patterns, ready for Liang's algorithm (spec HY-01; P3.11 plan, ruling 5): a table from each pattern's
/// characters to its values, and the exceptions, each with its points. A table is immutable, and safe to share between
/// threads.
/// </summary>
internal sealed class LiangPatterns
{
    private readonly Dictionary<string, byte[]> _values = new(StringComparer.Ordinal);
    private readonly Dictionary<string, byte[]>.AlternateLookup<ReadOnlySpan<char>> _lookup;
    private readonly Dictionary<string, int[]> _exceptions = new(StringComparer.Ordinal);
    private readonly int _longest;

    public LiangPatterns(string language, TexPatternFile file)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(file);
        Language = language;
        LeftMin = file.LeftMin;
        RightMin = file.RightMin;
        foreach (var pattern in file.Patterns)
        {
            var (letters, values) = Split(pattern);
            _longest = Math.Max(_longest, letters.Length);
            if (_values.TryGetValue(letters, out var known))
            {
                // A pattern written twice keeps the higher value at each place.
                for (var i = 0; i < known.Length; i++)
                {
                    known[i] = Math.Max(known[i], values[i]);
                }
            }
            else
            {
                _values.Add(letters, values);
            }
        }

        // An exception is lowercased by the patterns' language, as TeX lowercases it, so it matches the lowercased word
        // (P3.11 review). Lowercasing keeps each code point's UTF-16 length, so the points stay between the same letters.
        foreach (var exception in file.Exceptions)
        {
            var word = HyphenationCase.Lower(exception.Replace("-", string.Empty, StringComparison.Ordinal), language);
            var points = new List<int>();
            for (int i = 0, letters = 0; i < exception.Length; i++)
            {
                if (exception[i] == '-')
                {
                    points.Add(letters);
                }
                else
                {
                    letters++;
                }
            }

            _exceptions[word] = [.. points];
        }

        _lookup = _values.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    /// <summary>The language tag the patterns were registered for, whose casing rules a word is lowered by.</summary>
    public string Language { get; }

    /// <summary>The fewest letters a hyphen leaves before it.</summary>
    public int LeftMin { get; }

    /// <summary>The fewest letters a hyphen leaves after it.</summary>
    public int RightMin { get; }

    /// <summary>
    /// The points of <paramref name="word"/>, already lowercased: the UTF-16 indices between its letters where the patterns'
    /// highest value is odd, or its exception's, each with at least <see cref="LeftMin"/> code points before it and
    /// <see cref="RightMin"/> after it.
    /// </summary>
    public IReadOnlyList<int> Points(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        var candidates = _exceptions.TryGetValue(word, out var exception) ? exception : Liang(word);
        var points = new List<int>(candidates.Length);
        var total = CodePoints(word, word.Length);
        foreach (var point in candidates)
        {
            var before = CodePoints(word, point);
            if (before >= LeftMin && total - before >= RightMin)
            {
                points.Add(point);
            }
        }

        return points;
    }

    // Liang's scan of the word between dots: each pattern that matches raises the values at its places, and a point
    // stands where the highest value is odd. The place before the word's character p is the dotted word's p + 1.
    private int[] Liang(string word)
    {
        var dotted = $".{word}.";
        var values = new byte[dotted.Length + 1];
        for (var start = 0; start < dotted.Length; start++)
        {
            for (var length = 1; length <= _longest && start + length <= dotted.Length; length++)
            {
                if (_lookup.TryGetValue(dotted.AsSpan(start, length), out var pattern))
                {
                    for (var k = 0; k < pattern.Length; k++)
                    {
                        values[start + k] = Math.Max(values[start + k], pattern[k]);
                    }
                }
            }
        }

        var points = new List<int>();
        for (var p = 1; p < word.Length; p++)
        {
            if (values[p + 1] % 2 == 1 && !char.IsLowSurrogate(word[p]))
            {
                points.Add(p);
            }
        }

        return [.. points];
    }

    // A pattern's characters, and its value at each of their places: before each character, and after the last.
    private static (string Letters, byte[] Values) Split(string pattern)
    {
        var letters = new System.Text.StringBuilder(pattern.Length);
        var values = new List<byte> { 0 };
        foreach (var c in pattern)
        {
            if (char.IsAsciiDigit(c))
            {
                values[^1] = (byte)(c - '0');
            }
            else
            {
                letters.Append(c);
                values.Add(0);
            }
        }

        return (letters.ToString(), [.. values]);
    }

    private static int CodePoints(string word, int end)
    {
        var count = 0;
        for (var i = 0; i < end; i++)
        {
            if (!char.IsLowSurrogate(word[i]))
            {
                count++;
            }
        }

        return count;
    }
}
