using System.Text;

namespace Maviray.Pdf.Writer;

/// <summary>The characters an XML 1.0 document can hold, which is how the XMP metadata is written (spec E-02).</summary>
internal static class XmlCharacters
{
    /// <summary>
    /// <paramref name="text"/> with U+FFFD in place of each character XML can't hold: control characters other than tab,
    /// line feed and carriage return, U+FFFE, U+FFFF and lone surrogates. The same instance when it has none.
    /// </summary>
    public static string Clean(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var cleaned = new StringBuilder(text.Length);
        Span<char> units = stackalloc char[2];

        // The enumeration itself gives U+FFFD for each lone surrogate.
        foreach (var rune in text.EnumerateRunes())
        {
            var length = (IsHeld(rune.Value) ? rune : Rune.ReplacementChar).EncodeToUtf16(units);
            cleaned.Append(units[..length]);
        }

        return cleaned.Equals(text) ? text : cleaned.ToString();
    }

    private static bool IsHeld(int character) =>
        character is >= 0x20 and not (0xFFFE or 0xFFFF) or '\t' or '\n' or '\r';
}
