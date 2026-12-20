namespace Maviray.Pdf.Tests.FontsSystem;

// Where FontCatalog.Installed looks on each platform (SF-02). Each test gives the platform's environment variables and
// special folders, so every platform's list is checked on every machine. A variable the test doesn't give reads as
// null, and a special folder as "", as Environment.GetFolderPath gives one that doesn't exist. The only variables and
// special folders asked for are those SF-01 allows.
public sealed class FontFoldersTests
{
    private static readonly string[] AllowedVariables = ["XDG_DATA_HOME", "XDG_DATA_DIRS"];

    private static readonly Environment.SpecialFolder[] AllowedSpecialFolders =
    [
        Environment.SpecialFolder.LocalApplicationData,
        Environment.SpecialFolder.Fonts,
        Environment.SpecialFolder.UserProfile,
    ];

    [Fact]
    public void WindowsLooksInTheUsersFolderThenTheSystems()
    {
        Assert.Equal(
            [@"C:\Users\u\AppData\Local\Microsoft\Windows\Fonts", @"C:\Windows\Fonts"],
            Folders(FontPlatform.Windows, Windows(@"C:\Users\u\AppData\Local")));
        Assert.Equal(
            [@"C:\Users\u\AppData\Local\Microsoft\Windows\Fonts", @"C:\Windows\Fonts"],
            Folders(FontPlatform.Windows, Windows(@"C:\Users\u\AppData\Local\")));
        Assert.Equal([@"C:\Windows\Fonts"], Folders(FontPlatform.Windows, Windows("")));
    }

    [Fact]
    public void MacOSLooksInTheUsersLibraryThenTheSystems()
    {
        Assert.Equal(
            ["/Users/u/Library/Fonts", "/Library/Fonts", "/System/Library/Fonts"],
            Folders(FontPlatform.MacOS, Home("/Users/u")));
        Assert.Equal(["/Library/Fonts", "/System/Library/Fonts"], Folders(FontPlatform.MacOS, Home("")));
    }

    [Fact]
    public void UnixLooksInTheXdgFoldersByDefault()
    {
        string[] expected = ["/home/u/.local/share/fonts", "/home/u/.fonts", "/usr/local/share/fonts", "/usr/share/fonts"];

        Assert.Equal(expected, Folders(FontPlatform.Unix, Home("/home/u")));
        Assert.Equal(expected, Folders(FontPlatform.Unix, Home("/home/u"), new() { ["XDG_DATA_DIRS"] = "" }));
    }

    [Fact]
    public void UnixFollowsTheXdgVariables()
    {
        var variables = new Dictionary<string, string>
        {
            ["XDG_DATA_HOME"] = "/x/data/",
            ["XDG_DATA_DIRS"] = "/a:/b/:rel::/a:/x/data",
        };

        Assert.Equal(
            ["/x/data/fonts", "/home/u/.fonts", "/a/fonts", "/b/fonts"],
            Folders(FontPlatform.Unix, Home("/home/u"), variables));
    }

    [Fact]
    public void UnixIgnoresRelativePaths()
    {
        Assert.Equal(
            ["/home/u/.local/share/fonts", "/home/u/.fonts", "/usr/local/share/fonts", "/usr/share/fonts"],
            Folders(FontPlatform.Unix, Home("/home/u"), new() { ["XDG_DATA_HOME"] = "data" }));
        Assert.Equal(
            ["/home/u/.local/share/fonts", "/home/u/.fonts"],
            Folders(FontPlatform.Unix, Home("/home/u"), new() { ["XDG_DATA_DIRS"] = "rel" }));
    }

    [Fact]
    public void UnixWithoutAHomeLooksOnlyInTheSystemsFolders()
    {
        Assert.Equal(["/usr/local/share/fonts", "/usr/share/fonts"], Folders(FontPlatform.Unix, Home("")));
    }

    [Fact]
    public void OtherPlatformsHaveNoFolders()
    {
        Assert.Empty(Folders(FontPlatform.None, Home("/home/u"), new() { ["XDG_DATA_HOME"] = "/x" }));
    }

    [Fact]
    public void TheCurrentPlatformIsTheMachines()
    {
        var expected =
            OperatingSystem.IsWindows() ? FontPlatform.Windows
            : OperatingSystem.IsMacOS() ? FontPlatform.MacOS
            : OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD() ? FontPlatform.Unix
            : FontPlatform.None;

        Assert.Equal(expected, FontFolders.Current);
    }

    private static Dictionary<Environment.SpecialFolder, string> Windows(string localApplicationData) => new()
    {
        [Environment.SpecialFolder.LocalApplicationData] = localApplicationData,
        [Environment.SpecialFolder.Fonts] = @"C:\Windows\Fonts",
    };

    private static Dictionary<Environment.SpecialFolder, string> Home(string userProfile) => new()
    {
        [Environment.SpecialFolder.UserProfile] = userProfile,
    };

    private static IReadOnlyList<string> Folders(
        FontPlatform platform,
        Dictionary<Environment.SpecialFolder, string> specialFolders,
        Dictionary<string, string>? variables = null)
    {
        var folders = FontFolders.Standard(
            platform,
            name =>
            {
                Assert.Contains(name, AllowedVariables);
                return variables is not null && variables.TryGetValue(name, out var value) ? value : null;
            },
            folder =>
            {
                Assert.Contains(folder, AllowedSpecialFolders);
                return specialFolders.TryGetValue(folder, out var path) ? path : "";
            });
        return folders;
    }
}
