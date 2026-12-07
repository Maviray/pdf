namespace Maviray.Pdf;

/// <summary>
/// The rule for a link's web address (spec LK-02; P3.6 plan, ruling 2): absolute, with the scheme <c>http</c>,
/// <c>https</c>, <c>mailto</c> or <c>tel</c>, written in ASCII, with the host in Punycode and the rest percent-encoded.
/// </summary>
internal static class LinkAddress
{
    /// <summary>The address as a link writes it.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="url"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="url"/> breaks the rule.</exception>
    public static string Normalize(string url, string paramName)
    {
        ArgumentNullException.ThrowIfNull(url, paramName);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https" or "mailto" or "tel"))
        {
            throw Refused(url, paramName);
        }

        // AbsoluteUri keeps a non-ASCII host as it is, so the host is put back as IdnHost gives it, in Punycode.
        var address = new UriBuilder(uri) { Host = uri.IdnHost }.Uri.AbsoluteUri;
        return address.AsSpan().ContainsAnyExceptInRange((char)0x20, (char)0x7E) ? throw Refused(url, paramName) : address;
    }

    private static ArgumentException Refused(string url, string paramName) => new(
        $"'{url}' isn't a web address a link can open: it must be absolute, with the scheme http, https, mailto or tel.",
        paramName);
}
