namespace Maviray.Pdf;

/// <summary>Which names and MIME types an attached file may have (spec E-05).</summary>
internal static class AttachmentRules
{
    private const int MaxFileNameLength = 255;
    private const int MaxMimeTypeLength = 127; // the most bytes a PDF name holds
    private const string NotInFileNames = "/\\:*?\"<>|";
    private const string MimeTypePunctuation = ".+-_";

    /// <summary>
    /// Whether it is a name and not a path, without the characters that Windows, Linux and macOS don't all store. A name
    /// only Windows can't store, such as <c>CON</c> or <c>a.</c>, is allowed. Half a surrogate pair is refused, because two
    /// such names could become the same text in the file.
    /// </summary>
    public static bool IsFileName(string name)
    {
        if (name.Length is 0 or > MaxFileNameLength || name is "." or "..")
        {
            return false;
        }

        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsSurrogatePair(name, i))
            {
                i++;
            }
            else if (char.IsSurrogate(name[i]) || char.IsControl(name[i]) || NotInFileNames.Contains(name[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether it is two names joined by a slash, of the characters veraPDF accepts in PDF/A-3. RFC 9110 allows more of
    /// them, which no type in use has.
    /// </summary>
    public static bool IsMimeType(string mimeType)
    {
        var slash = mimeType.IndexOf('/', StringComparison.Ordinal);
        return mimeType.Length <= MaxMimeTypeLength
            && slash >= 0
            && IsMimeTypeName(mimeType.AsSpan(0, slash))
            && IsMimeTypeName(mimeType.AsSpan(slash + 1));
    }

    private static bool IsMimeTypeName(ReadOnlySpan<char> name)
    {
        foreach (var character in name)
        {
            if (!char.IsAsciiLetterOrDigit(character) && !MimeTypePunctuation.Contains(character, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return name.Length > 0;
    }
}
