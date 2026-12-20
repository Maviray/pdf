namespace Maviray.Pdf;

/// <summary>
/// The fonts in folders: each face of their font files that registers, by family, weight and style, and what was left
/// out and why (spec SF-02, SF-03). <see cref="Installed"/> lists the fonts installed on this machine, and
/// <see cref="Scan(IEnumerable{string})"/> the fonts in folders of the caller's.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Installed"/> searches the platform's standard folders, the user's before the system's: on Windows
/// <c>%LOCALAPPDATA%\Microsoft\Windows\Fonts</c>, then the Windows fonts folder; on macOS <c>~/Library/Fonts</c>,
/// <c>/Library/Fonts</c>, then <c>/System/Library/Fonts</c>; on Linux and FreeBSD <c>$XDG_DATA_HOME/fonts</c> (by
/// default <c>~/.local/share/fonts</c>), <c>~/.fonts</c>, then <c>fonts</c> in each folder of <c>$XDG_DATA_DIRS</c>
/// (by default <c>/usr/local/share</c> and <c>/usr/share</c>). On any other platform, such as a browser, it is empty.
/// A standard folder that doesn't exist is left out.
/// </para>
/// <para>
/// Every folder is searched with its subfolders, each folder's entries in ordinal order of their names, hidden ones
/// included. Links to files are read; links to folders aren't followed, so no loop searches a folder twice. Files with
/// the extensions .ttf, .otf, .ttc and .otc, in any case, are read with <see cref="FontRegistry.ReadFaces(string)"/>,
/// each once; other files are passed over.
/// </para>
/// <para>
/// A face is listed when <c>ReadFaces</c> reports it usable and it names a family. Of the faces with the same family,
/// weight and style, the one whose width is nearest the normal width is listed, and the first found between equals.
/// Every folder, file and face left out is in <see cref="Skipped"/>, with the reason.
/// </para>
/// <para>
/// <see cref="Installed"/> is searched on its first use, once in the process, and is safe to use from many threads.
/// <see cref="Scan(IEnumerable{string})"/> searches again each time.
/// </para>
/// </remarks>
public sealed class FontCatalog
{
    private const string NoFolder = "No folder exists at this path.";
    private const string NoFamily = "The font names no family.";

    private static readonly string[] FontExtensions = [".ttf", ".otf", ".ttc", ".otc"];

    // Hidden and system entries are read too, and an entry that can't be read fails its folder's listing, which skips
    // the folder with the reason.
    private static readonly EnumerationOptions Listing = new()
    {
        AttributesToSkip = 0,
        IgnoreInaccessible = false,
        RecurseSubdirectories = false,
    };

    // Windows' and macOS's file systems ignore case by default.
    private static readonly StringComparer PathComparer =
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static readonly Lazy<FontCatalog> InstalledCatalog =
        new(() => Search(FontFolders.Standard(), standard: true), LazyThreadSafetyMode.ExecutionAndPublication);

    private FontCatalog(string[] families, FontCatalogFace[] faces, SkippedFontFile[] skipped, string[] folders)
    {
        // Read-only wrappers, so a caller who casts a list can't change what the others see.
        Families = Array.AsReadOnly(families);
        Faces = Array.AsReadOnly(faces);
        Skipped = Array.AsReadOnly(skipped);
        Folders = Array.AsReadOnly(folders);
    }

    /// <summary>
    /// The fonts installed on this machine, in the platform's standard folders, searched on first use, once in the
    /// process.
    /// </summary>
    public static FontCatalog Installed => InstalledCatalog.Value;

    /// <summary>The families of <see cref="Faces"/>, each once, spelled as its first face found spells it, sorted by
    /// ordinal order ignoring case.</summary>
    public IReadOnlyList<string> Families { get; }

    /// <summary>The faces listed, in the order found: by folder, by path, then by index.</summary>
    public IReadOnlyList<FontCatalogFace> Faces { get; }

    /// <summary>The folders, files and faces left out, in the order found, each with the reason.</summary>
    public IReadOnlyList<SkippedFontFile> Skipped { get; }

    /// <summary>The folders searched, as full paths, in order: each folder given or standard that exists, once.</summary>
    public IReadOnlyList<string> Folders { get; }

    /// <summary>
    /// Searches <paramref name="folders"/>, in order, by the rules of <see cref="Installed"/>. A folder that doesn't
    /// exist is in <see cref="Skipped"/>, with no index. A folder given again is searched once, and a file found again,
    /// such as in a folder given inside another, is read once.
    /// </summary>
    /// <param name="folders">The folders, as full paths or relative to the current folder.</param>
    /// <returns>The catalog of the fonts in the folders.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="folders"/> or one of them is null.</exception>
    /// <exception cref="ArgumentException">A folder is empty.</exception>
    public static FontCatalog Scan(IEnumerable<string> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);

        // A copy, checked whole before any folder is read.
        var given = folders.ToArray();
        foreach (var folder in given)
        {
            if (folder is null)
            {
                throw new ArgumentNullException(nameof(folders), "A folder is null.");
            }

            if (folder.Length == 0)
            {
                throw new ArgumentException("A folder is empty.", nameof(folders));
            }
        }

        return Search(given, standard: false);
    }

    /// <summary>
    /// Searches the folders. A standard folder that doesn't exist is left out; another is skipped.
    /// </summary>
    internal static FontCatalog Search(IReadOnlyList<string> folders, bool standard)
    {
        var roots = folders.Select(folder => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder))).ToArray();
        var searched = new HashSet<string>(PathComparer);
        var read = new HashSet<string>(PathComparer);
        var found = new List<object>();
        var listedFolders = new List<string>();
        foreach (var root in roots)
        {
            if (!searched.Add(root))
            {
                continue;
            }

            if (!Directory.Exists(root))
            {
                if (!standard)
                {
                    found.Add(new SkippedFontFile(root, null, NoFolder));
                }

                continue;
            }

            listedFolders.Add(root);
            Walk(new DirectoryInfo(root), read, found);
        }

        return Build(found, listedFolders);
    }

    // Depth first, with a stack of each open folder's entries still to visit, so a deep tree can't overflow the call
    // stack. A folder's entries are visited in order, and a subfolder's at its place among them. The folder given is
    // searched even when it is a link.
    private static void Walk(DirectoryInfo root, HashSet<string> read, List<object> found)
    {
        var open = new Stack<Queue<FileSystemInfo>>();
        if (Entries(root, followLink: true, found) is { } rootEntries)
        {
            open.Push(rootEntries);
        }

        while (open.Count > 0)
        {
            if (!open.Peek().TryDequeue(out var entry))
            {
                open.Pop();
            }
            else if (entry is DirectoryInfo folder)
            {
                if (Entries(folder, followLink: false, found) is { } entries)
                {
                    open.Push(entries);
                }
            }
            else if (FontExtensions.Contains(Path.GetExtension(entry.Name), StringComparer.OrdinalIgnoreCase)
                && read.Add(entry.FullName))
            {
                // A link to a file is read as the file, under the link's path.
                Read(entry.FullName, found);
            }
        }
    }

    // The folder's entries, in ordinal order of their names; or null for a link not followed, or for a folder whose
    // entries can't be listed, which is skipped.
    private static Queue<FileSystemInfo>? Entries(DirectoryInfo folder, bool followLink, List<object> found)
    {
        try
        {
            if (!followLink && folder.LinkTarget is not null)
            {
                return null;
            }

            var entries = folder.EnumerateFileSystemInfos("*", Listing).ToArray();
            Array.Sort(entries, static (a, b) => string.CompareOrdinal(a.Name, b.Name));
            return new Queue<FileSystemInfo>(entries);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            found.Add(new SkippedFontFile(folder.FullName, null, exception.Message));
            return null;
        }
    }

    private static void Read(string path, List<object> found)
    {
        IReadOnlyList<FontFaceInfo> faces;
        try
        {
            faces = FontRegistry.ReadFaces(path);
        }
        catch (Exception exception) when (
            exception is InvalidDataException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            found.Add(new SkippedFontFile(path, null, exception.Message));
            return;
        }

        foreach (var face in faces)
        {
            // A blank family is skipped too, since Register refuses one.
            var reason = face.NotSupportedReason ?? face.DamageReason ?? (string.IsNullOrWhiteSpace(face.Family) ? NoFamily : null);
            found.Add(reason is null
                ? new Candidate(path, face.Index, face.Family!, face.Weight, face.Italic, Math.Abs(face.WidthClass - 5))
                : new SkippedFontFile(path, face.Index, reason));
        }
    }

    // Of each family, weight and style, the face listed is the one nearest the normal width, the first found between
    // equals; each other is skipped at its own place.
    private static FontCatalog Build(List<object> found, List<string> folders)
    {
        var alike = new Dictionary<string, List<Candidate>>(StringComparer.OrdinalIgnoreCase);
        foreach (var candidate in found.OfType<Candidate>())
        {
            if (!alike.TryGetValue(candidate.Family, out var listed))
            {
                listed = [];
                alike.Add(candidate.Family, listed);
            }

            var same = listed.FindIndex(other => other.Weight == candidate.Weight && other.Italic == candidate.Italic);
            if (same < 0)
            {
                listed.Add(candidate);
            }
            else if (candidate.Distance < listed[same].Distance)
            {
                listed[same] = candidate;
            }
        }

        var spellings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var faces = new List<FontCatalogFace>();
        var skipped = new List<SkippedFontFile>();
        foreach (var item in found)
        {
            if (item is SkippedFontFile skip)
            {
                skipped.Add(skip);
                continue;
            }

            var candidate = (Candidate)item;
            var kept = alike[candidate.Family].Find(other => other.Weight == candidate.Weight && other.Italic == candidate.Italic)!;
            if (!ReferenceEquals(kept, candidate))
            {
                skipped.Add(new SkippedFontFile(
                    candidate.Path,
                    candidate.Index,
                    $"The catalog lists face {kept.Index} of {kept.Path}, which has the same family, weight and style."));
                continue;
            }

            if (!spellings.TryGetValue(candidate.Family, out var family))
            {
                family = candidate.Family;
                spellings.Add(family, family);
            }

            faces.Add(new FontCatalogFace(candidate.Path, candidate.Index, family, candidate.Weight, candidate.Italic));
        }

        return new FontCatalog(
            [.. spellings.Values.Order(StringComparer.OrdinalIgnoreCase)], [.. faces], [.. skipped], [.. folders]);
    }

    // A face that registers and names a family, and its width's distance from the normal width, 5.
    private sealed record Candidate(string Path, int Index, string Family, FontWeight Weight, bool Italic, int Distance);
}
