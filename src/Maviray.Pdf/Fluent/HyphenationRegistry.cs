namespace Maviray.Pdf;

/// <summary>
/// The hyphenation patterns a document can use, by language (spec HY-01, HY-02). Text whose language, from its style or
/// else the document's metadata, has patterns here is hyphenated, unless its style says <c>Hyphenate(false)</c>. A
/// language finds the patterns registered for its whole tag, else for its language subtag, ignoring case, so <c>de-CH</c>
/// finds <c>de</c>. A registry is safe to use from many threads, and <see cref="Default"/> is the process-wide one. A
/// document can use another one through its settings.
/// </summary>
public sealed class HyphenationRegistry
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, HyphenationPatterns> _patterns = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The process-wide registry, which documents use unless their settings name another. It starts empty.</summary>
    public static HyphenationRegistry Default { get; } = new();

    /// <summary>
    /// Registers <paramref name="patterns"/> for their language. Patterns registered before for the same tag are replaced.
    /// </summary>
    /// <param name="patterns">The patterns.</param>
    /// <returns>This registry.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="patterns"/> is null.</exception>
    public HyphenationRegistry Register(HyphenationPatterns patterns)
    {
        ArgumentNullException.ThrowIfNull(patterns);
        lock (_lock)
        {
            _patterns[patterns.Language] = patterns;
        }

        return this;
    }

    /// <summary>The patterns for <paramref name="language"/>, a BCP 47 tag: its own, else its language subtag's, else null.</summary>
    internal HyphenationPatterns? Find(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        lock (_lock)
        {
            return _patterns.TryGetValue(language, out var patterns) || _patterns.TryGetValue(LanguageTags.Language(language), out patterns)
                ? patterns
                : null;
        }
    }
}
