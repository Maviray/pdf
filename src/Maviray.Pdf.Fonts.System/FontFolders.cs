namespace Maviray.Pdf;

/// <summary>
/// The folders where a platform's installed fonts are, the user's before the system's (spec SF-02). The platform, its
/// environment variables and its special folders are given, so each platform's list is the same strings on every
/// machine, and the tests check every platform's.
/// </summary>
internal static class FontFolders
{
    private const string DataHome = "XDG_DATA_HOME";
    private const string DataDirectories = "XDG_DATA_DIRS";

    // The XDG Base Directory Specification's value for XDG_DATA_DIRS when it isn't set or is empty.
    private static readonly string[] DefaultDataDirectories = ["/usr/local/share", "/usr/share"];

    /// <summary>The platform this process runs on.</summary>
    internal static FontPlatform Current { get; } =
        OperatingSystem.IsWindows() ? FontPlatform.Windows
        : OperatingSystem.IsMacOS() ? FontPlatform.MacOS
        : OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD() ? FontPlatform.Unix
        : FontPlatform.None;

    /// <summary>This machine's standard font folders, from its environment.</summary>
    internal static IReadOnlyList<string> Standard() =>
        Standard(Current, Environment.GetEnvironmentVariable, Environment.GetFolderPath);

    /// <summary>
    /// A platform's standard font folders. A folder whose base is empty, such as the home folder of a user without
    /// one, is left out, and so is a folder listed already.
    /// </summary>
    /// <param name="platform">The platform.</param>
    /// <param name="variable">Reads an environment variable, giving null when it isn't set. Only
    /// <c>XDG_DATA_HOME</c> and <c>XDG_DATA_DIRS</c> are read.</param>
    /// <param name="specialFolder">Gives a special folder's path, or "" when there is none, as
    /// <see cref="Environment.GetFolderPath(Environment.SpecialFolder)"/> does.</param>
    internal static IReadOnlyList<string> Standard(
        FontPlatform platform, Func<string, string?> variable, Func<Environment.SpecialFolder, string> specialFolder)
    {
        var folders = new List<string>();
        switch (platform)
        {
            case FontPlatform.Windows:
                // The special folder is the one %LOCALAPPDATA% names, and is known when the variable isn't set.
                Add(folders, Join(specialFolder(Environment.SpecialFolder.LocalApplicationData), '\\', @"Microsoft\Windows\Fonts"));
                Add(folders, specialFolder(Environment.SpecialFolder.Fonts));
                break;

            case FontPlatform.MacOS:
                Add(folders, Join(specialFolder(Environment.SpecialFolder.UserProfile), '/', "Library/Fonts"));
                Add(folders, "/Library/Fonts");
                Add(folders, "/System/Library/Fonts");
                break;

            case FontPlatform.Unix:
                // The XDG Base Directory Specification: a relative path in either variable is ignored, and an
                // XDG_DATA_DIRS that isn't set or is empty means its default.
                var home = specialFolder(Environment.SpecialFolder.UserProfile);
                var dataHome = variable(DataHome);
                Add(folders, IsAbsolute(dataHome) ? Join(dataHome, '/', "fonts") : Join(home, '/', ".local/share/fonts"));
                Add(folders, Join(home, '/', ".fonts"));
                var dataDirectories = variable(DataDirectories);
                foreach (var directory in string.IsNullOrEmpty(dataDirectories) ? DefaultDataDirectories : dataDirectories.Split(':'))
                {
                    if (IsAbsolute(directory))
                    {
                        Add(folders, Join(directory, '/', "fonts"));
                    }
                }

                break;
        }

        return folders.ToArray();
    }

    private static bool IsAbsolute(string? path) => path is not null && path.StartsWith('/');

    // Joins with the platform's own separator, not the running system's, after dropping a trailing separator from the
    // base, so "/" gives "/fonts". An empty base gives no folder.
    private static string? Join(string? folder, char separator, string relative) =>
        string.IsNullOrEmpty(folder) ? null : folder.TrimEnd(separator, '/') + separator + relative;

    private static void Add(List<string> folders, string? folder)
    {
        if (!string.IsNullOrEmpty(folder) && !folders.Contains(folder, StringComparer.Ordinal))
        {
            folders.Add(folder);
        }
    }
}
