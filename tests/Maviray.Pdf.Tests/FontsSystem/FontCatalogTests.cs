using Maviray.Pdf.Tests.Fonts;

namespace Maviray.Pdf.Tests.FontsSystem;

// The catalog (SF-02, SF-03): what a scan of folders lists, in what order, and what it skips and why. Each test scans
// a folder of its own, built from the test fonts and the test font builder.
public sealed class FontCatalogTests
{
    private const string NoFolder = "No folder exists at this path.";
    private const string NoFamily = "The font names no family.";
    private const string Empty = "The file is empty.";

    [Fact]
    public void FacesAreListedInTheOrderFound()
    {
        using var folder = new TestFontFolder();
        var n = folder.Write("n.ttf", TestFontFolder.Face("nu"));
        var u = folder.Write("\u00FC.ttf", TestFontFolder.Face("Umlaut"));
        var a = folder.Write("a.ttf", TestFontFolder.Face("alpha"));
        var x = folder.Write(Path.Combine("m", "x.ttf"), TestFontFolder.Face("Mu"));
        var z = folder.Write("Z.ttf", TestFontFolder.Face("Zeta"));

        var catalog = FontCatalog.Scan([folder.Path]);

        Assert.Equal([z, a, x, n, u], catalog.Faces.Select(face => face.Path));
        Assert.Equal(["alpha", "Mu", "nu", "Umlaut", "Zeta"], catalog.Families);
        Assert.Equal([folder.Path], catalog.Folders);
        Assert.Empty(catalog.Skipped);
    }

    [Fact]
    public void EachFaceOfACollectionIsListed()
    {
        using var folder = new TestFontFolder();
        var path = folder.Write("NotoSerif.otc", File.ReadAllBytes(TestFonts.NotoSerifCollectionPath()));

        var catalog = FontCatalog.Scan([folder.Path]);

        Assert.Equal(
            [(path, 0, "Noto Serif", FontWeight.Normal, false), (path, 1, "Noto Serif", FontWeight.Bold, false)],
            catalog.Faces.Select(Describe));
        Assert.Equal(["Noto Serif"], catalog.Families);
        Assert.Empty(catalog.Skipped);
    }

    // Hidden files are read too: a name that starts with a dot, which .NET calls hidden on Linux and macOS, and on
    // Windows a file with the hidden attribute.
    [Fact]
    public void OnlyFontFilesAreRead()
    {
        using var folder = new TestFontFolder();
        foreach (var name in new[] { "a.TTF", "b.OtF", "c.ttc", "d.OTC", "e.woff", "f.pfb", "g.txt", "h", ".i.ttf", "j.ttf" })
        {
            folder.Write(name, TestFontFolder.Face("Family " + name));
        }

        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(Path.Combine(folder.Path, "j.ttf"), FileAttributes.Hidden);
        }

        var catalog = FontCatalog.Scan([folder.Path]);

        Assert.Equal([".i.ttf", "a.TTF", "b.OtF", "c.ttc", "d.OTC", "j.ttf"], catalog.Faces.Select(face => Path.GetFileName(face.Path)));
        Assert.Empty(catalog.Skipped);
    }

    // Of the faces alike, the one nearest the normal width, 5, is listed, wherever it is found. Each face of a family
    // is spelled as the first listed face of the family spells it.
    [Fact]
    public void TheFaceOfNormalWidthIsKept()
    {
        using var folder = new TestFontFolder();
        var a = folder.Write("a.ttf", TestFontFolder.Face("F", width: 3));
        var b = folder.Write("b.ttf", TestFontFolder.Face("F", width: 5));
        var c = folder.Write("c.ttf", TestFontFolder.Face("f", width: 7));
        var d = folder.Write("d.ttf", TestFontFolder.Face("f", italic: true));
        var e = folder.Write("e.ttf", TestFontFolder.Face("F", 700));

        var catalog = FontCatalog.Scan([folder.Path]);

        Assert.Equal(
            [(b, 0, "F", FontWeight.Normal, false), (d, 0, "F", FontWeight.Normal, true), (e, 0, "F", FontWeight.Bold, false)],
            catalog.Faces.Select(Describe));
        (string, int?, string)[] skipped = [(a, 0, Same(b, 0)), (c, 0, Same(b, 0))];
        Assert.Equal(skipped, catalog.Skipped.Select(Describe));
        Assert.Equal(["F"], catalog.Families);
    }

    [Fact]
    public void OfEqualWidthsTheFirstIsKept()
    {
        using var folder = new TestFontFolder();
        var a = folder.Write("a.ttf", TestFontFolder.Face("F", width: 4));
        var b = folder.Write("b.ttf", TestFontFolder.Face("F", width: 6));

        var catalog = FontCatalog.Scan([folder.Path]);

        Assert.Equal([a], catalog.Faces.Select(face => face.Path));
        (string, int?, string)[] skipped = [(b, 0, Same(a, 0))];
        Assert.Equal(skipped, catalog.Skipped.Select(Describe));
    }

    // Each reason is what ReadFaces gives or throws for the same file, or what listing the folder throws.
    [Fact]
    public void EveryKindOfSkipHasItsReason()
    {
        using var folder = new TestFontFolder();
        var junk = folder.Write("junk.ttf", Enumerable.Repeat((byte)0x12, 16).ToArray());
        var web = folder.Write("web.ttf", [.. "wOFF"u8, .. new byte[44]]);
        var locked = folder.Write("locked.ttf", TestFontFolder.Face("Locked"));
        folder.Write(Path.Combine("shut", "inner.ttf"), TestFontFolder.Face("Inner"));
        var shut = Path.Combine(folder.Path, "shut");
        var forbidden = folder.Write("forbidden.ttf", new TestFontBuilder().Names("Forbidden", "Forbidden", "Regular").FsType(0x0002).Build());
        var os2 = new byte[80];
        os2[1] = 4;
        var damaged = folder.Write("damaged.ttf", new TestFontBuilder().Names("Damaged", "Damaged", "Regular").Table("OS/2", os2).Build());
        var nameless = folder.Write("nameless.ttf", new TestFontBuilder().Names(null, null, null).Build());
        var blank = folder.Write("blank.ttf", TestFontFolder.Face("   "));
        var missing = Path.Combine(folder.Path, "missing");
        using var lockedFile = folder.Unreadable("locked.ttf");
        using var shutFolder = folder.Unreadable("shut");

        var catalog = FontCatalog.Scan([folder.Path, missing]);

        (string, int?, string)[] expected =
        [
            (blank, 0, NoFamily),
            (damaged, 0, FontRegistry.ReadFaces(damaged)[0].DamageReason!),
            (forbidden, 0, FontRegistry.ReadFaces(forbidden)[0].NotSupportedReason!),
            (junk, null, ThrownBy(() => FontRegistry.ReadFaces(junk))),
            (locked, null, ThrownBy(() => FontRegistry.ReadFaces(locked))),
            (nameless, 0, NoFamily),
            (shut, null, ThrownBy(() => Directory.GetFileSystemEntries(shut))),
            (web, null, ThrownBy(() => FontRegistry.ReadFaces(web))),
            (missing, null, NoFolder),
        ];
        Assert.Equal(expected, catalog.Skipped.Select(Describe));
        Assert.Empty(catalog.Faces);
        Assert.Equal([folder.Path], catalog.Folders);
    }

    // An empty file is skipped before it is opened, as the lock on it shows, so a named pipe, which has no length
    // either, can't hold up the search (the review's minor 2).
    [Fact]
    public void AnEmptyFileIsSkippedUnopened()
    {
        using var folder = new TestFontFolder();
        var empty = folder.Write("empty.ttf", []);
        folder.Write("regular.ttf", TestFontFolder.Face("Regular"));
        using var locked = folder.Unreadable("empty.ttf");

        var catalog = FontCatalog.Scan([folder.Path]);

        Assert.Equal([(empty, (int?)null, Empty)], catalog.Skipped.Select(Describe));
        Assert.Equal(["Regular"], catalog.Families);
    }

    // Opening a named pipe waits for a writer, so a search that opened one would wait until the test gave it one.
    [Fact]
    public async Task ANamedPipeDoesntHoldUpTheSearch()
    {
        using var folder = new TestFontFolder();
        var pipe = folder.Pipe("pipe.ttf");
        folder.Write("regular.ttf", TestFontFolder.Face("Regular"));
        var token = TestContext.Current.CancellationToken;

        var search = Task.Run(() => FontCatalog.Scan([folder.Path]), token);
        try
        {
            var catalog = await search.WaitAsync(TimeSpan.FromSeconds(30), token);
            Assert.Equal([(pipe, (int?)null, Empty)], catalog.Skipped.Select(Describe));
            Assert.Equal(["Regular"], catalog.Families);
        }
        catch (TimeoutException)
        {
            // A writer lets the search's open return, so the search ends before the folder is deleted.
            await using (new FileStream(pipe, FileMode.Open, FileAccess.Write))
            {
            }

            await search;
            Assert.Fail("The search waited for a writer to the named pipe.");
        }
    }

    // A failure ReadFaces doesn't document, which only a bug could cause, skips its file with the exception's type and
    // message, and the search goes on, so the installed catalog can't keep a thrown search (the review's minor 1).
    [Fact]
    public void AnyFailureReadingAFileSkipsIt()
    {
        using var folder = new TestFontFolder();
        var faulty = folder.Write("faulty.ttf", TestFontFolder.Face("Faulty"));
        folder.Write("regular.ttf", TestFontFolder.Face("Regular"));

        var catalog = FontCatalog.Search([folder.Path], standard: false, path =>
            path == faulty ? throw new IndexOutOfRangeException("A bug.") : FontRegistry.ReadFaces(path));

        Assert.Equal([(faulty, (int?)null, "System.IndexOutOfRangeException: A bug.")], catalog.Skipped.Select(Describe));
        Assert.Equal(["Regular"], catalog.Families);
    }

    [Fact]
    public void RunningOutOfMemoryStopsTheSearch()
    {
        using var folder = new TestFontFolder();
        folder.Write("regular.ttf", TestFontFolder.Face("Regular"));

        Assert.Throws<OutOfMemoryException>(
            () => FontCatalog.Search([folder.Path], standard: false, _ => throw new OutOfMemoryException()));
    }

    // A link to a folder isn't followed, so a loop can't search a folder twice; a folder given that is a link is
    // searched.
    [Fact]
    public void LinksToFoldersArentFollowed()
    {
        using var folder = new TestFontFolder();
        var real = folder.Folder("real");
        var a = folder.Write(Path.Combine("real", "a.ttf"), TestFontFolder.Face("A"));
        var alias = folder.LinkFolder("alias", real);
        folder.LinkFolder(Path.Combine("real", "loop"), real);

        var catalog = FontCatalog.Scan([folder.Path]);
        var throughLink = FontCatalog.Scan([alias]);

        Assert.Equal([a], catalog.Faces.Select(face => face.Path));
        Assert.Empty(catalog.Skipped);
        Assert.Equal([Path.Combine(alias, "a.ttf")], throughLink.Faces.Select(face => face.Path));
        Assert.Equal([alias], throughLink.Folders);
        Assert.Empty(throughLink.Skipped);
    }

    [Fact]
    public void LinksToFilesAreRead()
    {
        using var folder = new TestFontFolder();
        using var elsewhere = new TestFontFolder();
        var target = elsewhere.Write("target.ttf", TestFontFolder.Face("Linked"));
        var link = folder.LinkFile("l.ttf", target);

        var catalog = FontCatalog.Scan([folder.Path]);

        Assert.Equal([(link, 0, "Linked", FontWeight.Normal, false)], catalog.Faces.Select(Describe));
        Assert.Empty(catalog.Skipped);
    }

    // A folder given again, with a trailing separator or, where paths ignore case, in another case, is searched once,
    // and a folder given inside another lists its faces once.
    [Fact]
    public void AFileIsReadOnce()
    {
        using var folder = new TestFontFolder();
        var a = folder.Write(Path.Combine("sub", "a.ttf"), TestFontFolder.Face("A"));
        var sub = Path.Combine(folder.Path, "sub");
        List<string> folders = [folder.Path, sub, folder.Path + Path.DirectorySeparatorChar];
        if (OperatingSystem.IsWindows())
        {
            folders.Add(folder.Path.ToUpperInvariant());
        }

        var catalog = FontCatalog.Scan(folders);

        Assert.Equal([folder.Path, sub], catalog.Folders);
        Assert.Equal([a], catalog.Faces.Select(face => face.Path));
        Assert.Empty(catalog.Skipped);
    }

    [Fact]
    public void ScanChecksItsArguments()
    {
        using var folder = new TestFontFolder();

        Assert.Equal("folders", Assert.Throws<ArgumentNullException>(() => FontCatalog.Scan(null!)).ParamName);
        foreach (var folders in new[] { new string?[] { null }, [folder.Path, null] })
        {
            var exception = Assert.Throws<ArgumentNullException>(() => FontCatalog.Scan(folders!));
            Assert.Equal("folders", exception.ParamName);
            Assert.StartsWith("A folder is null.", exception.Message, StringComparison.Ordinal);
        }

        foreach (var folders in new[] { new[] { "" }, [folder.Path, ""] })
        {
            var exception = Assert.Throws<ArgumentException>(() => FontCatalog.Scan(folders));
            Assert.Equal("folders", exception.ParamName);
            Assert.StartsWith("A folder is empty.", exception.Message, StringComparison.Ordinal);
        }

        // A folder that is no path is refused by the argument's name, before any folder is read (the review's minor 5).
        // Windows also refuses a path of spaces.
        List<string> notPaths = ["a\0b"];
        if (OperatingSystem.IsWindows())
        {
            notPaths.Add("   ");
        }

        foreach (var notPath in notPaths)
        {
            var exception = Assert.Throws<ArgumentException>(() => FontCatalog.Scan([folder.Path, notPath]));
            Assert.Equal("folders", exception.ParamName);
            Assert.StartsWith("A folder isn't a valid path.", exception.Message, StringComparison.Ordinal);
            Assert.IsType<ArgumentException>(exception.InnerException);
        }

        // The folders are read once, so a sequence that can be read only once works.
        var reads = 0;
        IEnumerable<string> Once()
        {
            reads++;
            yield return folder.Path;
        }

        Assert.Equal([folder.Path], FontCatalog.Scan(Once()).Folders);
        Assert.Equal(1, reads);
    }

    // The installed catalog is shared by the whole process, so a caller who casts a list can't change what the others
    // see.
    [Fact]
    public void TheListsCantBeChanged()
    {
        using var folder = new TestFontFolder();
        folder.Write("a.ttf", TestFontFolder.Face("A"));
        folder.Write("junk.ttf", new byte[16]);
        var scanned = FontCatalog.Scan([folder.Path]);

        foreach (var catalog in new[] { scanned, FontCatalog.Installed })
        {
            Unchangeable(catalog.Families, "X");
            Unchangeable(catalog.Faces, scanned.Faces[0]);
            Unchangeable(catalog.Skipped, scanned.Skipped[0]);
            Unchangeable(catalog.Folders, "X");
        }
    }

    // A standard folder that doesn't exist is left out, where a folder given is skipped.
    [Fact]
    public void InstalledIsTheStandardFoldersCatalog()
    {
        using var folder = new TestFontFolder();
        var again = FontCatalog.Search(FontFolders.Standard(), standard: true);
        var missing = FontCatalog.Search([Path.Combine(folder.Path, "missing")], standard: true);

        Assert.Equal(FontCatalog.Installed.Folders, again.Folders);
        Assert.DoesNotContain(again.Skipped, skip => skip.Reason == NoFolder);
        Assert.DoesNotContain(FontCatalog.Installed.Skipped, skip => skip.Reason == NoFolder);
        Assert.Empty(missing.Folders);
        Assert.Empty(missing.Skipped);
    }

    private static (string, int, string, FontWeight, bool) Describe(FontCatalogFace face) =>
        (face.Path, face.Index, face.Family, face.Weight, face.Italic);

    private static (string, int?, string) Describe(SkippedFontFile skip) => (skip.Path, skip.Index, skip.Reason);

    private static string Same(string path, int index) =>
        $"The catalog lists face {index} of {path}, which has the same family, weight and style.";

    private static string ThrownBy(Func<object> read) => Assert.IsAssignableFrom<Exception>(Record.Exception(read)).Message;

    private static void Unchangeable<T>(IReadOnlyList<T> list, T item)
    {
        var changeable = Assert.IsAssignableFrom<IList<T>>(list);
        Assert.Throws<NotSupportedException>(() => changeable.Add(item));
        Assert.Throws<NotSupportedException>(changeable.Clear);
        Assert.Throws<NotSupportedException>(() => changeable[0] = item);
    }
}
