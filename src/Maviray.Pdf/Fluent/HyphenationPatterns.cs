using System.Text;
using Maviray.Pdf.Text.Hyphenation;

namespace Maviray.Pdf;

/// <summary>
/// A language's hyphenation patterns, in the format of TeX's hyph-utf8 files (spec HY-02). A file is read and checked when
/// it is made, so a malformed one fails here and never while a document is generated. The table its patterns are looked
/// up in is built when a document first needs the language, once, and shared by every document and thread. Register
/// patterns in a <see cref="HyphenationRegistry"/> to hyphenate text in their language.
/// </summary>
public sealed class HyphenationPatterns
{
    private readonly Lazy<LiangPatterns> _table;

    private HyphenationPatterns(string language, TexPatternFile file)
    {
        Language = language;
        _table = new Lazy<LiangPatterns>(() => new LiangPatterns(language, file), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>The BCP 47 tag the patterns are for, such as <c>de</c> or <c>en-GB</c>.</summary>
    public string Language { get; }

    /// <summary>The patterns' lookup table, built on first use (P3.11 plan, ruling 5).</summary>
    internal LiangPatterns Table => _table.Value;

    /// <summary>
    /// Patterns from the text of a hyph-utf8 file: its <c>\patterns{…}</c> block, its <c>\hyphenation{…}</c> exceptions,
    /// if any, and the fewest letters a hyphen leaves on each side, from its header's <c>hyphenmins</c>, else 2 and 3.
    /// </summary>
    /// <param name="language">The BCP 47 tag the patterns are for, such as <c>de</c>, <c>en-GB</c> or <c>tr</c>.</param>
    /// <param name="content">The file's text.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="language"/> isn't a BCP 47 tag by its syntax.</exception>
    /// <exception cref="FormatException">The file is malformed. The message begins with the line, as <c>Line n:</c>.</exception>
    public static HyphenationPatterns FromTex(string language, string content)
    {
        LanguageTags.ThrowIfInvalid(language, nameof(language));
        ArgumentNullException.ThrowIfNull(content);
        return new HyphenationPatterns(language, TexPatternReader.Read(content));
    }

    /// <summary>
    /// Patterns from a hyph-utf8 file's bytes, in UTF-8, as <see cref="FromTex(string, string)"/> reads its text. The stream
    /// is read to its end at the call, and stays open.
    /// </summary>
    /// <param name="language">The BCP 47 tag the patterns are for, such as <c>de</c>, <c>en-GB</c> or <c>tr</c>.</param>
    /// <param name="content">The file's bytes.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="language"/> isn't a BCP 47 tag by its syntax.</exception>
    /// <exception cref="FormatException">The file is malformed. The message begins with the line, as <c>Line n:</c>.</exception>
    public static HyphenationPatterns FromTex(string language, Stream content)
    {
        LanguageTags.ThrowIfInvalid(language, nameof(language));
        ArgumentNullException.ThrowIfNull(content);
        using var reader = new StreamReader(content, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        return FromTex(language, reader.ReadToEnd());
    }
}
