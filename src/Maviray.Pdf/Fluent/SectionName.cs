namespace Maviray.Pdf;

/// <summary>
/// The rule for a section's name (spec LK-01): 1 to 127 characters, each an ASCII letter, a digit, <c>-</c>, <c>_</c> or
/// <c>.</c>, so it needs no escaping in a URL. <c>Section</c> and <c>Link</c> check it at the call (P3.6 plan, ruling 3).
/// </summary>
internal static class SectionName
{
    private const int MaxLength = 127;

    private static readonly System.Buffers.SearchValues<char> Allowed =
        System.Buffers.SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_.");

    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> breaks the rule.</exception>
    public static void Check(string name, string paramName)
    {
        ArgumentNullException.ThrowIfNull(name, paramName);
        if (name.Length is 0 or > MaxLength || name.AsSpan().ContainsAnyExcept(Allowed))
        {
            throw new ArgumentException(
                $"'{name}' can't name a section: a name is 1 to 127 characters, each an ASCII letter, a digit, '-', '_' or '.'.",
                paramName);
        }
    }
}
