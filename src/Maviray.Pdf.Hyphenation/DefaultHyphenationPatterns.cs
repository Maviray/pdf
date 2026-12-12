namespace Maviray.Pdf;

/// <summary>
/// The hyphenation patterns compiled into this package: hyph-utf8's files for German, British and American English,
/// Russian and Turkish, unchanged.
/// </summary>
public static class DefaultHyphenationPatterns
{
    private static readonly (string Resource, string Language)[] Files =
    [
        ("hyph-de-1996.tex", "de"),
        ("hyph-en-gb.tex", "en-GB"),
        ("hyph-en-us.tex", "en"),
        ("hyph-ru.tex", "ru"),
        ("hyph-tr.tex", "tr"),
    ];

    // The files are read and checked once per process, and every registry gets the same patterns, so each language's
    // lookup table is built once and shared (P3.12 plan, ruling 3).
    private static readonly Lazy<HyphenationPatterns[]> Patterns = new(Load, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// Registers the patterns for German in its reformed orthography as <c>de</c>, British English as <c>en-GB</c>,
    /// American English as <c>en</c>, Russian as <c>ru</c> and Turkish as <c>tr</c>. A text whose language is one of
    /// these, or a regional tag of one, such as <c>de-AT</c> or <c>en-US</c>, then hyphenates.
    /// </summary>
    /// <remarks>
    /// A later registration for a tag replaces an earlier one, so these patterns replace any registered for the same tags
    /// before the call, and patterns registered after it replace these. The files are read at the first call in a
    /// process, and every call registers the same patterns, so a language's lookup table is built once, however many
    /// registries hold it.
    /// </remarks>
    /// <param name="registry">The registry, such as <see cref="HyphenationRegistry.Default"/>.</param>
    /// <returns>The registry.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="registry"/> is null.</exception>
    public static HyphenationRegistry RegisterDefaultPatterns(this HyphenationRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        foreach (var patterns in Patterns.Value)
        {
            registry.Register(patterns);
        }

        return registry;
    }

    private static HyphenationPatterns[] Load() =>
    [
        .. Files.Select(file =>
        {
            using var content = typeof(DefaultHyphenationPatterns).Assembly.GetManifestResourceStream(file.Resource)
                ?? throw new InvalidOperationException($"Maviray.Pdf.Hyphenation is missing its resource {file.Resource}.");
            return HyphenationPatterns.FromTex(file.Language, content);
        }),
    ];
}
