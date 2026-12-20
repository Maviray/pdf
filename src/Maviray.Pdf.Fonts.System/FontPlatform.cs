namespace Maviray.Pdf;

/// <summary>The platforms whose standard font folders <see cref="FontFolders"/> knows (spec SF-02).</summary>
internal enum FontPlatform
{
    /// <summary>A platform with no standard font folders, such as a browser.</summary>
    None,

    /// <summary>Windows.</summary>
    Windows,

    /// <summary>macOS.</summary>
    MacOS,

    /// <summary>Linux and FreeBSD, whose folders the XDG Base Directory Specification gives.</summary>
    Unix,
}
