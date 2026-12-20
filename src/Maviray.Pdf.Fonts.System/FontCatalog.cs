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
/// each once; other files are passed over. A file of length 0 is skipped without being opened, so a named pipe, which
/// has no length either, can't hold up the search. Any failure to read a file but running out of memory skips the
/// file, so one file can't stop the search.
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
    private const string EmptyFile = "The file is empty.";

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

    private FontCatalog(
        string[] families, FontCatalogFace[] faces, SkippedFontFile[] skipped, string[] folders, HashSet<string> skippedFamilies)
    {
        SkippedFamilies = skippedFamilies;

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
    /// The families of the faces skipped, compared by ordinal, ignoring case, so a family whose every face was skipped
    /// can be told from one that isn't installed.
    /// </summary>
    internal IReadOnlySet<string> SkippedFamilies { get; }

    /// <summary>
    /// Searches <paramref name="folders"/>, in order, by the rules of <see cref="Installed"/>. A folder that doesn't
    /// exist is in <see cref="Skipped"/>, with no index. A folder given again is searched once, and a file found again,
    /// such as in a folder given inside another, is read once.
    /// </summary>
    /// <param name="folders">The folders, as full paths or relative to the current folder.</param>
    /// <returns>The catalog of the fonts in the folders.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="folders"/> or one of them is null.</exception>
    /// <exception cref="ArgumentException">A folder is empty, or isn't a valid path.</exception>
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

            try
            {
                Path.GetFullPath(folder);
            }
            catch (ArgumentException exception)
            {
                throw new ArgumentException("A folder isn't a valid path.", nameof(folders), exception);
            }
        }

        return Search(given, standard: false);
    }

    /// <summary>
    /// Searches the folders. A standard folder that doesn't exist is left out; another is skipped.
    /// </summary>
    internal static FontCatalog Search(IReadOnlyList<string> folders, bool standard) =>
        Search(folders, standard, FontRegistry.ReadFaces);

    /// <summary>
    /// Searches the folders, reading each font file with <paramref name="readFaces"/>, which a test gives to fail as
    /// only a bug could.
    /// </summary>
    internal static FontCatalog Search(
        IReadOnlyList<string> folders, bool standard, Func<string, IReadOnlyList<FontFaceInfo>> readFaces)
    {
        var roots = folders.Select(folder => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder))).ToArray();
        var searched = new HashSet<string>(PathComparer);
        var read = new HashSet<string>(PathComparer);
        var found = new List<Found>();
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
                    found.Add(new Found(root, null, NoFolder));
                }

                continue;
            }

            listedFolders.Add(root);
            Walk(new DirectoryInfo(root), read, found, readFaces);
        }

        return Build(found, listedFolders);
    }

    // Depth first, with a stack of each open folder's entries still to visit, so a deep tree can't overflow the call
    // stack. A folder's entries are visited in order, and a subfolder's at its place among them. The folder given is
    // searched even when it is a link.
    private static void Walk(
        DirectoryInfo root, HashSet<string> read, List<Found> found, Func<string, IReadOnlyList<FontFaceInfo>> readFaces)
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
                Read(entry, found, readFaces);
            }
        }
    }

    // The folder's entries, in ordinal order of their names; or null for a link not followed, or for a folder whose
    // entries can't be listed, which is skipped.
    private static Queue<FileSystemInfo>? Entries(DirectoryInfo folder, bool followLink, List<Found> found)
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
            found.Add(new Found(folder.FullName, null, exception.Message));
            return null;
        }
    }

    // Opening a named pipe waits for a writer, so a file of length 0 isn't opened: it would be no font anyway. A
    // failure that ReadFaces documents gives its message as the reason; another, which only a bug could cause, is named
    // by its type too.
    private static void Read(FileSystemInfo entry, List<Found> found, Func<string, IReadOnlyList<FontFaceInfo>> readFaces)
    {
        var path = entry.FullName;
        IReadOnlyList<FontFaceInfo> faces;
        try
        {
            if (IsEmpty(entry))
            {
                found.Add(new Found(path, null, EmptyFile));
                return;
            }

            faces = readFaces(path);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            var documented = exception is InvalidDataException or NotSupportedException or IOException or UnauthorizedAccessException;
            found.Add(new Found(path, null, documented ? exception.Message : $"{exception.GetType().FullName}: {exception.Message}"));
            return;
        }

        foreach (var face in faces)
        {
            // A blank family is skipped too, since Register refuses one.
            var reason = face.NotSupportedReason ?? face.DamageReason ?? (string.IsNullOrWhiteSpace(face.Family) ? NoFamily : null);
            found.Add(new Found(path, face, reason));
        }
    }

    // Of each family, weight and style, the face listed is the one nearest the normal width, the first found between
    // equals; each other is skipped at its own place.
    private static FontCatalog Build(List<Found> found, List<string> folders)
    {
        // Each family's faces by weight and style, so finding the face alike to another takes one look-up.
        var kept = new Dictionary<string, Dictionary<(FontWeight Weight, bool Italic), Found>>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in found)
        {
            if (item.Listed is { } face)
            {
                if (!kept.TryGetValue(face.Family!, out var styles))
                {
                    styles = [];
                    kept.Add(face.Family!, styles);
                }

                if (!styles.TryGetValue((face.Weight, face.Italic), out var other) || Distance(face) < Distance(other.Face!))
                {
                    styles[(face.Weight, face.Italic)] = item;
                }
            }
        }

        var spellings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var faces = new List<FontCatalogFace>();
        var skipped = new List<SkippedFontFile>();
        var skippedFamilies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in found)
        {
            if (item.Listed is not { } face)
            {
                skipped.Add(new SkippedFontFile(item.Path, item.Face?.Index, item.Reason!));
                if (!string.IsNullOrWhiteSpace(item.Face?.Family))
                {
                    skippedFamilies.Add(item.Face.Family);
                }

                continue;
            }

            var listed = kept[face.Family!][(face.Weight, face.Italic)];
            if (!ReferenceEquals(listed, item))
            {
                skipped.Add(new SkippedFontFile(
                    item.Path,
                    face.Index,
                    $"The catalog lists face {listed.Face!.Index} of {listed.Path}, which has the same family, weight and style."));
                continue;
            }

            if (!spellings.TryGetValue(face.Family!, out var family))
            {
                family = face.Family!;
                spellings.Add(family, family);
            }

            faces.Add(new FontCatalogFace(item.Path, face.Index, family, face.Weight, face.Italic));
        }

        return new FontCatalog(
            [.. spellings.Values.Order(StringComparer.OrdinalIgnoreCase)], [.. faces], [.. skipped], [.. folders], skippedFamilies);
    }

    // A link's length is its last target's. A link that leads to no file isn't empty, so reading it gives the reason.
    private static bool IsEmpty(FileSystemInfo entry)
    {
        var file = entry.Attributes.HasFlag(FileAttributes.ReparsePoint) && entry.LinkTarget is not null
            ? entry.ResolveLinkTarget(returnFinalTarget: true)
            : entry;
        return file is FileInfo { Exists: true, Length: 0 };
    }

    // How far a face's width is from the normal width, 5.
    private static int Distance(FontFaceInfo face) => Math.Abs(face.WidthClass - 5);

    // What the search found, in order: a folder or file skipped, with no face; a face skipped, with the reason; or a face
    // to list, with no reason, which names a family.
    private sealed record Found(string Path, FontFaceInfo? Face, string? Reason)
    {
        public FontFaceInfo? Listed => Reason is null ? Face : null;
    }
}
