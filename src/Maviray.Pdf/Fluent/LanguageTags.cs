namespace Maviray.Pdf;

/// <summary>
/// The check of a BCP 47 language tag's syntax, shared by the metadata, a text style and hyphenation patterns (spec
/// HY-01; P3.11 plan, ruling 10): letters and digits in hyphen-separated parts of 1 to 8 characters.
/// </summary>
internal static class LanguageTags
{
    /// <summary>Whether <paramref name="tag"/> is a BCP 47 tag by its syntax.</summary>
    public static bool IsValid(string tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        return tag.Split('-').All(part => part.Length is >= 1 and <= 8 && part.All(char.IsAsciiLetterOrDigit));
    }

    /// <summary>Throws unless <paramref name="tag"/> is a BCP 47 tag by its syntax.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="tag"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="tag"/> isn't a BCP 47 tag by its syntax.</exception>
    public static void ThrowIfInvalid(string tag, string paramName)
    {
        ArgumentNullException.ThrowIfNull(tag, paramName);
        if (!IsValid(tag))
        {
            throw new ArgumentException($"'{tag}' isn't a language tag: write letters and digits in parts of 1 to 8, joined by hyphens, such as de-DE.", paramName);
        }
    }

    /// <summary>The tag's first part, its language subtag, such as <c>de</c> for <c>de-DE</c>.</summary>
    public static string Language(string tag) => tag.IndexOf('-', StringComparison.Ordinal) is var dash and >= 0 ? tag[..dash] : tag;
}
