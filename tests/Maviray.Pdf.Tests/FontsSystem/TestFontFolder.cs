using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.FontsSystem;

/// <summary>
/// A folder of fonts for a catalog to scan, deleted when disposed, with the links and unreadable entries each platform
/// can make.
/// </summary>
internal sealed class TestFontFolder : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("maviray-fonts-");
    private readonly List<string> _junctions = [];

    /// <summary>The folder's full path.</summary>
    public string Path => _root.FullName;

    /// <summary>
    /// A font of one face of <paramref name="family"/>, whose PostScript name tells its family, weight, style and width.
    /// </summary>
    public static byte[] Face(string family, ushort weight = 400, bool italic = false, ushort width = 5) =>
        new TestFontBuilder()
            .Names($"{family.Replace(" ", "", StringComparison.Ordinal)}-{weight}{(italic ? "i" : "")}w{width}", family, "Regular")
            .Os2(4, weight, italic ? (ushort)0x0001 : (ushort)0x0040)
            .WidthClass(width)
            .Build();

    /// <summary>Writes a file, making the folders on the way, and gives its full path.</summary>
    public string Write(string relativePath, byte[] data)
    {
        var path = FullPath(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, data);
        return path;
    }

    /// <summary>Makes a folder and gives its full path.</summary>
    public string Folder(string relativePath) => Directory.CreateDirectory(FullPath(relativePath)).FullName;

    /// <summary>
    /// Makes a link to a folder and gives its full path: a symbolic link on Linux and macOS, and on Windows, where a
    /// symbolic link needs rights the machine may lack, a junction, which <see cref="FileSystemInfo.LinkTarget"/> reads
    /// as a link too.
    /// </summary>
    public string LinkFolder(string relativePath, string target)
    {
        var path = FullPath(relativePath);
        if (OperatingSystem.IsWindows())
        {
            var result = ExternalTool.RunFile(
                Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", "/c", "mklink", "/J", path, target);
            Assert.True(result.ExitCode == 0, $"mklink /J failed:\n{result.StandardOutput}\n{result.StandardError}");
            _junctions.Add(path);
        }
        else
        {
            Directory.CreateSymbolicLink(path, target);
        }

        return path;
    }

    /// <summary>
    /// Makes a symbolic link to a file and gives its full path. Where Windows refuses one, as it does without Developer
    /// Mode or administrator rights, the test is skipped, and CI's Linux run covers the case.
    /// </summary>
    public string LinkFile(string relativePath, string target)
    {
        var path = FullPath(relativePath);
        try
        {
            File.CreateSymbolicLink(path, target);
        }
        catch (Exception exception) when (OperatingSystem.IsWindows() && exception is IOException or UnauthorizedAccessException)
        {
            Assert.Skip($"Windows refused a symbolic link ({exception.GetType().Name}), as it does without Developer Mode or administrator rights. CI's Linux run covers this case.");
        }

        return path;
    }

    /// <summary>
    /// Makes a named pipe with <c>mkfifo</c> and gives its full path. Windows keeps named pipes out of folders, so there
    /// the test is skipped, and CI's Linux run covers the case.
    /// </summary>
    public string Pipe(string relativePath)
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows keeps named pipes out of folders. CI's Linux run covers this case.");
        }

        var path = FullPath(relativePath);
        var result = ExternalTool.RunFile("mkfifo", path);
        Assert.True(result.ExitCode == 0, $"mkfifo failed:\n{result.StandardOutput}\n{result.StandardError}");
        return path;
    }

    /// <summary>
    /// Makes a file or folder unreadable until the result is disposed. On Linux and macOS it gets no permissions. On
    /// Windows a folder's access rules deny the current user its listing, and a file is held open with no sharing.
    /// </summary>
    public IDisposable Unreadable(string relativePath)
    {
        var path = FullPath(relativePath);
        if (OperatingSystem.IsWindows())
        {
            return Directory.Exists(path)
                ? DenyListing(path)
                : new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        }

        return RemovePermissions(path);
    }

    // A recursive delete refuses a junction without administrator rights, so each is removed first, by itself, which
    // removes the link and not its target.
    public void Dispose()
    {
        foreach (var junction in Enumerable.Reverse(_junctions))
        {
            Directory.Delete(junction);
        }

        _root.Delete(recursive: true);
    }

    private string FullPath(string relativePath) => System.IO.Path.Combine(Path, relativePath);

    [SupportedOSPlatform("windows")]
    private static Restore DenyListing(string path)
    {
        var folder = new DirectoryInfo(path);
        var rule = new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        var security = folder.GetAccessControl();
        security.AddAccessRule(rule);
        folder.SetAccessControl(security);
        return new Restore(() =>
        {
            var restored = folder.GetAccessControl();
            restored.RemoveAccessRule(rule);
            folder.SetAccessControl(restored);
        });
    }

    [UnsupportedOSPlatform("windows")]
    private static Restore RemovePermissions(string path)
    {
        var mode = File.GetUnixFileMode(path);
        File.SetUnixFileMode(path, UnixFileMode.None);
        return new Restore(() => File.SetUnixFileMode(path, mode));
    }

    private sealed class Restore(Action restore) : IDisposable
    {
        public void Dispose() => restore();
    }
}
