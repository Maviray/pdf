# P3.27 The system fonts package: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a new package, `Maviray.Pdf.Fonts.System`, finds the fonts installed on Windows, macOS, Linux and FreeBSD, lists them in a `FontCatalog`, and registers an installed family by its name, in managed code only (NA-01's catalog and registration; SF-01 to SF-04).

**Architecture:**
- **The package,** `src/Maviray.Pdf.Fonts.System`, references the core as `Maviray.Pdf.Fonts.Default` does. It uses only the core's public API, `FontRegistry.ReadFaces` and `FontRegistry.Register`, and reads files and folders, nothing else.
- **`FontFolders`** gives a platform's standard folders from the platform, its environment variables and its special folders. The tests pass those in, so each platform's list is tested on every machine.
- **`FontCatalog`:**
  - searches folders depth first, in ordinal order, without following links to folders;
  - lists each usable face of each font file, through `ReadFaces`;
  - keeps the face of normal width of two alike;
  - says why it left out each folder, file and face it did.

  `Installed` searches the standard folders once per process.
- **`SystemFontRegistration`** registers a family's listed faces. It loads them all into a registry of its own first, so a face that can't load registers none of them, then registers them from the same bytes.
- **The tests** scan folders they build from the repository's test fonts and the test font builder, with links and unreadable entries made per platform. One test reads the machine's real folders, on CI's Linux runner and on the maintainer's Windows machine, and saves what it found and how long the search took.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform. No new tool: the outside checks are those the suite already runs.

**Spec:** [P3 CFF fonts, collections and system fonts](../specs/2026-12-17-p3-cff-collections-system-fonts-design.md):
- NA-01's catalog and registration, and its argument checks;
- SF-01 to SF-04, with SF-03's amendment of 2026-12-19;
- RG-01, and RG-04's living files;
- the work item's row, and the risk that installed fonts differ from machine to machine.

Work item [#200](https://github.com/Maviray/pdf/issues/200). Branch `feature/200-system-fonts`, cut from `develop` at `0f5e89f`, the merge of [#207](https://github.com/Maviray/pdf/pull/207). Worktree `scratchpad/w327`.

## Global Constraints

- **Nothing in the core changes** (RG-01):
  - no file under `src/Maviray.Pdf/` changes, its `PublicApi.txt` included;
  - the thirteen gate files keep the hashes in `scratchpad/p0100/expected.txt`, and the allocation guard keeps its ceilings.
- **The package's `PublicApi.txt`** lists NA-01's names and nothing else:
  - `FontCatalog`, with `Installed`, `Scan`, `Families`, `Faces`, `Skipped` and `Folders`;
  - `FontCatalogFace`, with `Path`, `Index`, `Family`, `Weight` and `Italic`;
  - `SkippedFontFile`, with `Path`, `Index` and `Reason`;
  - `SystemFontRegistration`, with its four methods.
- **SF-01's rules:**
  - no native calls, no processes, no registry;
  - the only environment read is `XDG_DATA_HOME`, `XDG_DATA_DIRS`, and the special folders for `%LOCALAPPDATA%`, the Windows fonts folder and the home folder;
  - trimming- and AOT-safe, which `IsAotCompatible` checks with warnings as errors;
  - the core still never scans.
- **No public name** copies one that is distinctive to another library, and no type is called `SystemFonts`.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs on every public member, as the surrounding code has them;
  - clean-room: the XDG Base Directory Specification, the platforms' documented font folders and .NET's API docs. No other library's source is read;
  - a test's source stays ASCII, checked with `git diff -- tests | grep '^+' | LC_ALL=C grep -c $'[\x80-\xff]'`. A name with an accent is written as a `\u` escape by a script, because the editor turns typed escapes into the characters.

  Each task ends with one commit, `#200 <summary>`, and the records are the last commit.
- **No path in a committed file names the maintainer's user folder.** The tests use made-up homes, such as `/home/u`, and the log describes the real folders without naming the user.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w327` and `LOGDIR` to `scratchpad/p200`. A class is picked with `--filter-class <full name>`. `scratchpad/p200/gate13.sh` compares the gate files.
- **The baseline** on `0f5e89f`, in Release, is expected to pass every test, 4,285 as #207's last local run did, with all thirteen gate files matching. Task 1 runs it first, and the count it finds is the one later tasks compare with.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

The facts about Windows were read on the maintainer's machine on 2026-12-20:
- **The Windows fonts folder** (`Environment.SpecialFolder.Fonts`) holds 546 files: 338 `.ttf`, 15 `.ttc`, 192 `.fon` and 1 `.ini`. So the catalog reads 353 files, the spec's count.
- **The per-user folder** `%LOCALAPPDATA%\Microsoft\Windows\Fonts` exists and holds no file.
- **Cambria** is `cambria.ttc`, with `cambriab.ttf`, `cambriai.ttf` and `cambriaz.ttf`. Arial is `arial.ttf`.
- **Symbolic links:** creating one needs administrator rights there, since Developer Mode is off.

1. **The project** (SF-01):
   - **The project file,** `src/Maviray.Pdf.Fonts.System/Maviray.Pdf.Fonts.System.csproj`, written as `Maviray.Pdf.Fonts.Default`'s is:
     - `PackageId` `Maviray.Pdf.Fonts.System`;
     - `Description` "Finds the fonts installed on Windows, macOS and Linux for Maviray.Pdf, in managed code: call FontRegistry.Default.RegisterSystemFamily("Calibri"), and documents can use an installed family by its name.";
     - `PackageTags` `pdf;fonts;system-fonts;maviray`;
     - the project reference to the core, with Fonts.Default's comment on the exact version;
     - `InternalsVisibleTo` `Maviray.Pdf.Tests`, with a comment that the tests give `FontFolders` each platform's environment.
   - **The solution:** the project joins `Maviray.Pdf.slnx` under `/src/`, and `tests/Maviray.Pdf.Tests` references it.
   - **Namespaces:** every type, public or internal, is in the namespace `Maviray.Pdf`, as `DefaultFonts` is. No namespace ends in `.System`, because code inside one would find it in place of `System`. The tests live in `tests/Maviray.Pdf.Tests/FontsSystem/`, namespace `Maviray.Pdf.Tests.FontsSystem`.
   - **Files:**
     - public: `FontCatalog.cs`, `FontCatalogFace.cs`, `SkippedFontFile.cs` and `SystemFontRegistration.cs`;
     - internal: `FontPlatform.cs`, the enum `Windows`, `MacOS`, `Unix`, `None`, and `FontFolders.cs`.

     The core has no type of those names, so the tests, which see both assemblies' internals, find each name once.
2. **The package's rules,** checked by `SystemFontsAssemblyTests`:
   - it references only `Maviray.Pdf` and assemblies shipped with the .NET runtime, as `CoreAssemblyTests` checks the core's;
   - it references none of `Microsoft.Win32.Registry`, `System.Diagnostics.Process` and `System.Runtime.InteropServices`;
   - no method of any of its types, nested and compiler-made ones included, has `MethodAttributes.PinvokeImpl`;
   - it is marked trimmable;
   - the core's `InternalsVisibleTo` attributes name only `Maviray.Pdf.Tests` and `Maviray.Pdf.Fuzz`, so the package can reach the core's public API only.

   *Why so:* `IsAotCompatible`, from `src/Directory.Build.props`, turns any trimming or AOT warning into a failed build, and these tests pin the rest of SF-01.
3. **Packaging:**
   - **`PackageTests.ThePackagesPack`** packs the package too. It holds:
     - `lib/net10.0/Maviray.Pdf.Fonts.System.dll` and `.xml`;
     - `README.md`, `LICENSE` and `THIRD-PARTY-NOTICES.md`;
     - no font file.

     Its only dependency is `Maviray.Pdf` at `[9.9.9-pack]`.
   - **`PublicApiTests`'s theory** gains the package, in Task 2, once it has public types.
   - **The living files** (RG-04):
     - the build's XML docs check (`.github/workflows/build.yml`) loops over the package too;
     - the publish workflow's first comment names four packages;
     - `docs/versions-and-packages.md` says four packages, each add-on depending on exactly the core's version, with the status of the day of the work.
4. **The standard folders** (SF-02). `FontFolders.Standard(FontPlatform platform, Func<string, string?> variable, Func<Environment.SpecialFolder, string> specialFolder)` returns `IReadOnlyList<string>`. `FontFolders.Standard()` calls it with `FontFolders.Current`, `Environment.GetEnvironmentVariable` and `Environment.GetFolderPath`.
   - **`FontFolders.Current`** is:
     - `Windows` when `OperatingSystem.IsWindows()`;
     - `MacOS` when `IsMacOS()`;
     - `Unix` when `IsLinux()` or `IsFreeBSD()`;
     - `None` otherwise.
   - **Windows:**
     - `LocalApplicationData` + `\Microsoft\Windows\Fonts`. The special folder is the one `%LOCALAPPDATA%` names, and is known when the variable isn't set;
     - then `Fonts`.
   - **macOS:** `UserProfile` + `/Library/Fonts`, then `/Library/Fonts` and `/System/Library/Fonts`.
   - **Unix,** as the XDG Base Directory Specification has it:
     - `XDG_DATA_HOME` + `/fonts`, when the variable is an absolute path (starts with `/`); otherwise `UserProfile` + `/.local/share/fonts`;
     - then `UserProfile` + `/.fonts`;
     - then, for each entry of `XDG_DATA_DIRS`, split at `:`, that is an absolute path, the entry + `/fonts`. When the variable isn't set or is empty, the entries are `/usr/local/share` and `/usr/share`. Empty and relative entries are left out, as the specification says.
   - **`None`:** no folder.
   - **Joining:** each path is joined with its platform's separator, not the running system's, after dropping a trailing separator from its base. So a platform's list is the same strings on every machine.
   - **What is left out:**
     - the folders of a base that is empty, such as `UserProfile` without `HOME`;
     - a folder listed already.
5. **The search** (SF-02). `FontCatalog.Search(IReadOnlyList<string> folders, bool standard)`, internal, builds every catalog.
   - **The folders given:**
     - each is made full with `Path.GetFullPath`, and a trailing separator is dropped;
     - a folder given again is searched once;
     - a folder that doesn't exist is left out when `standard` is set. Otherwise it is skipped, with no index: "No folder exists at this path.";
     - every other folder is in `Folders`, in order.
   - **The walk:**
     - It goes depth first, with an explicit stack, so a deep tree can't overflow the call stack.
     - Each folder's entries are taken in ordinal order of their names, files and folders together.
     - Entries are read with `DirectoryInfo.EnumerateFileSystemInfos` and `EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false, RecurseSubdirectories = false }`. So hidden and system files are read too, including a Unix name that starts with a dot, which .NET calls hidden.
   - **A folder whose entries can't be listed,** given or met in the walk, is skipped with no index. The reason is the message of the `IOException` or `UnauthorizedAccessException`, and the walk goes on.
   - **Links:**
     - an entry is a link when its `LinkTarget` isn't null;
     - a link to a folder isn't followed, and isn't listed or skipped;
     - a link to a file is read as the file, under the link's path;
     - a folder given, or a standard folder, is searched even when it is itself a link.
   - **What is read:** a file whose extension is `.ttf`, `.otf`, `.ttc` or `.otc`, by ordinal comparison ignoring case. Other files are passed over, neither listed nor skipped.
   - **A file read already,** by its full path, isn't read again. So a folder given inside another lists its faces once. Paths compare by ordinal ignoring case on Windows and macOS, whose file systems ignore case by default, and by ordinal elsewhere. Files are told apart by path, not by what a link points to.
6. **The catalog** (SF-03):
   - **Reading a file:** each is read with `FontRegistry.ReadFaces(path)`. An `InvalidDataException`, `NotSupportedException`, `IOException` or `UnauthorizedAccessException` skips the file, with no index and the message as the reason.
   - **Each face,** in index order:
     - a `NotSupportedReason` skips it, as the reason;
     - so does a `DamageReason`;
     - a family that is null or white space skips it: "The font names no family." *Why white space too:* `Register` refuses a blank family, so such a face couldn't be registered;
     - otherwise it is a candidate.
   - **Two faces alike** share a family, by ordinal comparison ignoring case, a `Weight` and an `Italic`. Of all the candidates alike:
     - the one listed has the smallest distance of its `WidthClass` from 5, and is the first found among equals;
     - each other is skipped: "The catalog lists face {index} of {path}, which has the same family, weight and style.", with the listed face's index and path.
   - **The order:**
     - `Faces` lists the faces kept, in the order found;
     - `Skipped` lists folders, files and faces in the order found, a face that loses to a later one at its own place.
   - **`Families`:** the families of `Faces`, each once, spelled as the first of its faces found spells it, sorted by `StringComparer.OrdinalIgnoreCase`. Each `FontCatalogFace.Family` is that spelling, so a family's faces share one.
   - **`Installed`** is `Search(FontFolders.Standard(), standard: true)`, in a `Lazy<FontCatalog>` with `LazyThreadSafetyMode.ExecutionAndPublication`.
7. **The public types** (NA-01):
   - **`FontCatalog`:**
     - a sealed class, with no public constructor;
     - its four lists are `ReadOnlyCollection<T>` over arrays, so a caller who casts one to `IList<T>` can't change it. That matters most for `Installed`, which the whole process shares;
     - its summary says what SF-02 and SF-03 say: where it looks, what it reads, what it skips, and that `Installed` is read once, is safe to use from many threads, and that `Scan` reads again.
   - **`Scan(IEnumerable<string> folders)`** takes a copy of the folders, then checks them all before it reads any:

     | Argument | Throws |
     | --- | --- |
     | `folders` is null | `ArgumentNullException`, `ParamName` "folders" |
     | A folder is null | `ArgumentNullException("folders", "A folder is null.")` |
     | A folder is empty | `ArgumentException("A folder is empty.", "folders")` |
   - **`FontCatalogFace` and `SkippedFontFile`** are built as `FontFaceInfo` is: an internal constructor, and get-only properties with summaries. `SkippedFontFile.Index` is null for a folder or a whole file.
8. **Registering a family** (SF-04). `SystemFontRegistration`, a static class, has NA-01's four methods:
   - **The arguments** are checked first, so a bad call never reads `Installed`:
     - `ArgumentNullException.ThrowIfNull(registry)`;
     - `ArgumentException.ThrowIfNullOrWhiteSpace(family)`;
     - `ArgumentNullException.ThrowIfNull(catalog)`.
   - **The faces:** those of the catalog whose `Family` equals `family`, by ordinal comparison ignoring case, in the catalog's order. When there are none:
     - `RegisterSystemFamily` throws `ArgumentException`, `ParamName` "family": "The family '{family}' isn't installed: the catalog lists no face of it.";
     - `TryRegisterSystemFamily` returns false.
   - **Loading:**
     - each file is read once, with `File.ReadAllBytes`;
     - each face is registered into a `new FontRegistry()`, under the family as the catalog spells it, with its index, `Weight` and `Italic`;
     - an `InvalidDataException` or `NotSupportedException` from that is thrown again as a new exception of the same type, "Face {index} of {path}: {message}", with the first as its inner exception;
     - an `IOException` or `UnauthorizedAccessException` from reading escapes as it is, since it names the file.
   - **Registering:** then each face is registered into `registry`, in the same order, from the same bytes, with the same arguments. `Register`'s `ArgumentException` for a clash escapes, and the faces registered before it stay. `TryRegisterSystemFamily` throws as `RegisterSystemFamily` does for everything but a family that isn't listed.
   - **The returns:** `registry`, or true.
9. **Test helpers,** in `tests/Maviray.Pdf.Tests/FontsSystem/`:
   - **`TestFontFolder : IDisposable`** owns a folder from `Directory.CreateTempSubdirectory("maviray-fonts-")`, with:
     - `string Path`;
     - `string Write(string relativePath, byte[] data)`, which makes the folders on the way and returns the file's full path;
     - `string Folder(string relativePath)`;
     - `string LinkFolder(string relativePath, string target)`. On Linux and macOS it uses `Directory.CreateSymbolicLink`. On Windows, where a symbolic link needs rights the machine may lack, it always makes a junction, with `cmd /c mklink /J` through `ExternalTool.RunFile`; `LinkTarget` reads a junction as a link;
     - `string LinkFile(string relativePath, string target)`. It uses `File.CreateSymbolicLink`. Where Windows refuses, the test is skipped with `Assert.Skip`, so CI's Linux run covers the case;
     - `IDisposable Unreadable(string relativePath)`. On Linux and macOS it sets `UnixFileMode.None`. On Windows, a folder gets an access rule that denies the current user `FileSystemRights.ListDirectory`, and a file is held open with `FileShare.None`. Disposing it gives the access back;
     - disposing the folder deletes it.
   - **`static byte[] TestFontFolder.Face(string family, ushort weight = 400, bool italic = false, ushort width = 5)`** returns a `TestFontBuilder` font with:
     - `Names($"{family without spaces}-{weight}{(italic ? "i" : "")}w{width}", family, "Regular")`;
     - `Os2(4, weight, italic ? 0x0001 : 0x0040)`;
     - `WidthClass(width)`.
10. **The real folders** (the work item's row; the risk). `InstalledFontsTests`:
    - **`TheInstalledFontsGiveAFamilyThatRegisters`:**
      - when `FontFolders.Current` isn't `None`, `Installed.Families` isn't empty, and its first family registers into a new registry through `RegisterSystemFamily(family)`, with `Match(family, 400, false)` not null;
      - on Windows, `Families` holds "Arial" and "Cambria", and "Cambria" registers. Its face at 400, upright, is `Cambria`, not substituted, and the catalog lists it from `cambria.ttc`, face 0;
      - it searches the standard folders again with `Search(FontFolders.Standard(), standard: true)`, timed with a `Stopwatch`, since another test may have read `Installed` first. That search's faces are `Installed`'s, by path and index;
      - it saves what it found with `GeneratedFiles.SaveAs(bytes, ".txt")`, so CI's artifact carries Linux's. The file gives the platform, each folder, the counts of faces, files, families, and skipped folders, files and faces, the search's milliseconds, and the families;
      - the log records the Windows file's counts and time, without its paths.
    - **`InstalledIsReadOnce`:** eight threads, started together by a `Barrier`, get the same instance.
    - **`AFamilyNoFontHasIsntInstalled`:** `TryRegisterSystemFamily("Maviray No Such Family")` returns false and changes nothing. `RegisterSystemFamily` throws ruling 8's message.
11. **The documents' line** is P3.26's, written as escapes by a script: "Gr\u00FC\u00DFe aus K\u00F6ln: office affluent AVATAR 2026", in 14 points, in each weight, on a PDF/A-2b A5 page with `Deterministic()`, as `CollectionDocumentTests.Draw` sets it.

## Review Focus

1. **A caller who casts a list of `Installed` to `IList<T>`** can't change what every other caller sees (Task 2: `TheListsCantBeChanged`).
2. **A family asked for in another case,** such as "noto SERIF", registers under the catalog's spelling, and documents match it (Task 3: `AFamilyIsRegisteredAsTheCatalogSpellsIt`).
3. **A folder given twice, or given inside another,** lists each face once (Task 2: `AFileIsReadOnce`).
4. **A file deleted after the scan:** registering its family throws `FileNotFoundException`, and registers none of the family (Task 3: `AFileGoneSinceTheScanRegistersNothing`).
5. **A font whose family name is white space** is skipped, since `Register` would refuse it (Task 2: `EveryKindOfSkipHasItsReason`).

---

### Task 1: The package, its rules, and where it looks

**Files:**
- Create:
  - `src/Maviray.Pdf.Fonts.System/Maviray.Pdf.Fonts.System.csproj`, `FontPlatform.cs` and `FontFolders.cs`;
  - in `tests/Maviray.Pdf.Tests/FontsSystem/`: `FontFoldersTests.cs` and `SystemFontsAssemblyTests.cs`.
- Modify:
  - `Maviray.Pdf.slnx` and `tests/Maviray.Pdf.Tests/Maviray.Pdf.Tests.csproj`;
  - `tests/Maviray.Pdf.Tests/FontsDefault/PackageTests.cs`;
  - `.github/workflows/build.yml` and `publish-nuget.yml`;
  - `docs/versions-and-packages.md`.

**Interfaces:**
- Consumes: `CoreAssemblyTests`' check of runtime assemblies, and `PackageTests`' `Pack`.
- Produces: `FontPlatform`, `FontFolders.Current`, `FontFolders.Standard(platform, variable, specialFolder)` and `FontFolders.Standard()`.

- [ ] **Step 0: the baseline.** `t35.sh base -c Release`, then `gate13.sh`. Expected: every test passes, and thirteen of thirteen gate files match. The count is ledgered.

- [ ] **Step 1: the failing tests.**
  - **`FontFoldersTests`,** each through `Standard` with a dictionary of variables and one of special folders, a missing one read as null or "":

    | Test | It checks |
    | --- | --- |
    | `WindowsLooksInTheUsersFolderThenTheSystems` | `LocalApplicationData` `C:\Users\u\AppData\Local` and `Fonts` `C:\Windows\Fonts` give [`C:\Users\u\AppData\Local\Microsoft\Windows\Fonts`, `C:\Windows\Fonts`]. With `C:\Users\u\AppData\Local\`, the same. With `LocalApplicationData` "", [`C:\Windows\Fonts`] |
    | `MacOSLooksInTheUsersLibraryThenTheSystems` | `UserProfile` `/Users/u` gives [`/Users/u/Library/Fonts`, `/Library/Fonts`, `/System/Library/Fonts`]. With "", the last two |
    | `UnixLooksInTheXdgFoldersByDefault` | `UserProfile` `/home/u` and no variable give [`/home/u/.local/share/fonts`, `/home/u/.fonts`, `/usr/local/share/fonts`, `/usr/share/fonts`]. `XDG_DATA_DIRS` "" gives the same |
    | `UnixFollowsTheXdgVariables` | `XDG_DATA_HOME` `/x/data/` and `XDG_DATA_DIRS` `/a:/b/:rel::/a:/x/data` give [`/x/data/fonts`, `/home/u/.fonts`, `/a/fonts`, `/b/fonts`] |
    | `UnixIgnoresRelativePaths` | `XDG_DATA_HOME` `data` gives `/home/u/.local/share/fonts` first. `XDG_DATA_DIRS` `rel` gives only the two folders in the home |
    | `UnixWithoutAHomeLooksOnlyInTheSystemsFolders` | `UserProfile` "" and no variable give [`/usr/local/share/fonts`, `/usr/share/fonts`] |
    | `OtherPlatformsHaveNoFolders` | `None` gives an empty list |
    | `TheCurrentPlatformIsTheMachines` | `Current` is `Windows` where `OperatingSystem.IsWindows()`, and `Unix` where `IsLinux()` |
  - **`SystemFontsAssemblyTests`:** ruling 2's five checks, as `ReferencesOnlyTheCoreAndTheRuntime`, `ReferencesNoRegistryProcessOrInterop`, `CallsNoNativeCode`, `IsMarkedTrimmable` and `TheCoreSharesItsInternalsOnlyWithItsTests`.
  - **`PackageTests.ThePackagesPack`:** ruling 3's entries and dependency.

- [ ] **Step 2: run** the three classes. Expected: the build fails, because there is no `FontFolders`.

- [ ] **Step 3: build** rulings 1, 3 and 4: the project, the solution and test references, `FontPlatform`, `FontFolders`, the two workflows and the packages page.

- [ ] **Step 4: run** the three classes and `PublicApiTests`. Expected: all pass. Then `dotnet build -c Release` of the solution. Expected: no warning.

- [ ] **Step 5: show the tests catch faults.** Each mutant is restored by a reverse edit, and its file touched, before the next:
  - A relative `XDG_DATA_HOME` is used. Expected: `UnixIgnoresRelativePaths` fails.
  - Paths are joined with `Path.Join`. Expected: on Windows, `MacOSLooksInTheUsersLibraryThenTheSystems` fails.
  - A folder listed already is listed again. Expected: `UnixFollowsTheXdgVariables` fails.
  - A `[DllImport]` method is added to `FontFolders`. Expected: `CallsNoNativeCode` fails.

- [ ] **Step 6: the suite and the gates.** `t35.sh task1 -c Release`, then `gate13.sh`. Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#200 add the system fonts package and its folders`.

### Task 2: The catalog

**Files:**
- Create:
  - in `src/Maviray.Pdf.Fonts.System/`: `FontCatalog.cs`, `FontCatalogFace.cs`, `SkippedFontFile.cs` and `PublicApi.txt`, written by `MAVIRAY_PDF_WRITE_PUBLIC_API=true` and its diff read;
  - in `tests/Maviray.Pdf.Tests/FontsSystem/`: `FontCatalogTests.cs` and `TestFontFolder.cs`.
- Modify: `tests/Maviray.Pdf.Tests/Fluent/PublicApiTests.cs`.

**Interfaces:**
- Consumes: Task 1's `FontFolders`; `FontRegistry.ReadFaces`; `TestFontBuilder`, `TestCffBuilder` and `TestFonts`.
- Produces:
  - `FontCatalog.Installed`, `FontCatalog.Scan(folders)` and `FontCatalog.Search(folders, standard)`;
  - `FontCatalogFace` and `SkippedFontFile`;
  - `TestFontFolder`, with `Face(...)`.

- [ ] **Step 1: the failing tests.** Each scans a `TestFontFolder`, through `Scan([folder.Path])` unless it says otherwise.

  | Test | It checks |
  | --- | --- |
  | `FacesAreListedInTheOrderFound` | `Z.ttf`, `a.ttf`, `m/x.ttf`, `n.ttf` and `\u00FC.ttf`, each a `Face` of its own family, written in another order. `Faces`' paths are in that order, each the file's full path. `Families` is sorted ignoring case. `Folders` is [the folder's full path]. `Skipped` is empty |
  | `EachFaceOfACollectionIsListed` | `NotoSerif.otc` gives (its path, 0, "Noto Serif", `Normal`, false) and (its path, 1, "Noto Serif", `Bold`, false) |
  | `OnlyFontFilesAreRead` | `a.TTF`, `b.OtF`, `c.ttc` and `d.OTC` are read. `e.woff`, `f.pfb`, `g.txt` and `h`, each holding a font, are neither listed nor skipped. `.i.ttf` is read, and so is `j.ttf` with the hidden attribute set on Windows |
  | `TheFaceOfNormalWidthIsKept` | `Face("F", width: 3)` in `a.ttf`, `Face("F", width: 5)` in `b.ttf`, `Face("f", width: 7)` in `c.ttf`. `Faces` is `b.ttf`, spelled "F". `Skipped` is `a.ttf` then `c.ttf`, each with ruling 6's message naming `b.ttf`, face 0. An italic `Face("F", italic: true)` and a `Face("F", 700)` are listed beside it |
  | `OfEqualWidthsTheFirstIsKept` | Widths 4 in `a.ttf` and 6 in `b.ttf`: `a.ttf` is listed and `b.ttf` skipped |
  | `EveryKindOfSkipHasItsReason` | One folder, scanned with a missing folder after it. Each file's reason equals what `ReadFaces` gives or throws for the same file, and the folder's the message of the exception that listing its entries throws: <br>- `junk.ttf` of 16 bytes 0x12, not a font; <br>- `web.ttf`, starting `wOFF`; <br>- `locked.ttf`, through `Unreadable`; <br>- `shut/`, a folder, through `Unreadable`, with no index; <br>- `forbidden.ttf`, `FsType(0x0002)`, the `NotSupportedReason`; <br>- `damaged.ttf`, an `OS/2` of version 4 and 80 bytes, the `DamageReason`; <br>- `nameless.ttf`, `Names(null, null, null)`, and `blank.ttf`, family "   ", "The font names no family."; <br>- the missing folder, "No folder exists at this path." <br>Each skip's index is null for a folder or a file, and the face's for a face |
  | `LinksToFoldersArentFollowed` | `real/a.ttf`, `alias` a link to `real`, and `real/loop` a link to the folder itself: `a.ttf` is listed once, and nothing is skipped. `Scan([alias])` searches the link it is given, and lists `a.ttf` under the link's path |
  | `LinksToFilesAreRead` | `l.ttf`, a link to a font in another folder, is listed under its own path |
  | `AFileIsReadOnce` | `Scan([root, root/sub, root + separator])` with `sub/a.ttf`: `Folders` is [root, root/sub], and `a.ttf` is listed once, with nothing skipped |
  | `ScanChecksItsArguments` | Ruling 7's three exceptions, and the last two with a readable folder before the bad one |
  | `TheListsCantBeChanged` | Each list of a scan, and of `Installed`, cast to `IList<T>`: `Add`, `Clear` and setting item 0 throw `NotSupportedException` |
  | `InstalledIsTheStandardFoldersCatalog` | `Search(FontFolders.Standard(), standard: true)` has `Installed`'s `Folders`, and none of its skips is "No folder exists at this path." |

  `PublicApiTests`' theory gains `[InlineData("Maviray.Pdf.Fonts.System")]`.

- [ ] **Step 2: run** `FontCatalogTests` and `PublicApiTests`. Expected: the build fails, because there is no `FontCatalog`.

- [ ] **Step 3: build** rulings 5 to 7, `TestFontFolder`, and the API listing. Escape the `\u00FC` name by script.

- [ ] **Step 4: run** `FontCatalogTests`, `PublicApiTests`, `SystemFontsAssemblyTests` and `FontFoldersTests`. Expected: all pass, except that `LinksToFilesAreRead` is skipped on a Windows machine that can't make a symbolic link.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - Entries come in the file system's order. Expected: `FacesAreListedInTheOrderFound` fails.
  - `AttributesToSkip` keeps its default. Expected: `OnlyFontFilesAreRead` fails.
  - Links to folders are followed. Expected: `LinksToFoldersArentFollowed` fails.
  - Of equal widths, the last is kept. Expected: `OfEqualWidthsTheFirstIsKept` fails.
  - A blank family is listed. Expected: `EveryKindOfSkipHasItsReason` fails.
  - The lists are `List<T>`. Expected: `TheListsCantBeChanged` fails.
  - The set of files read is gone. Expected: `AFileIsReadOnce` fails.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#200 list the fonts in folders`.

### Task 3: Registering an installed family, and the real folders

**Files:**
- Create:
  - `src/Maviray.Pdf.Fonts.System/SystemFontRegistration.cs`;
  - in `tests/Maviray.Pdf.Tests/FontsSystem/`: `SystemFontRegistrationTests.cs` and `InstalledFontsTests.cs`.
- Modify: `src/Maviray.Pdf.Fonts.System/PublicApi.txt`, rewritten, and its diff read.

**Interfaces:**
- Consumes: Task 2's catalog and `TestFontFolder`; `FontRegistry.Register`, `Match` and `Families`; `GeneratedFiles`.
- Produces: `SystemFontRegistration`'s four methods.

- [ ] **Step 1: the failing tests.**
  - **`SystemFontRegistrationTests`.** Unless a test says otherwise, the catalog scans a folder of `NotoSerif.otc`, `DejaVuSans.ttf` and `DejaVuSans-Bold.ttf`.

    | Test | It checks |
    | --- | --- |
    | `EveryFaceOfTheFamilyRegisters` | `RegisterSystemFamily("Noto Serif", catalog)` returns the registry. Its families are ["Noto Serif"], and `Match` at 400 and 700, upright, gives NotoSerif-Regular and NotoSerif-Bold, unsubstituted |
    | `AFamilyIsRegisteredAsTheCatalogSpellsIt` | "noto SERIF" registers the family as "Noto Serif", and `Match("Noto Serif", 700, false)` gives NotoSerif-Bold |
    | `ARegisteredFamilyDrawsAsItsFilesDo` | Theory over "Noto Serif", from the collection's faces 0 and 1, and "DejaVu Sans", from its two files. Ruling 11's document, in regular and in bold, is the same bytes as with each face registered by `Register(family, path, index)` |
    | `AFaceThatCantLoadRegistersNoneOfItsFamily` | Theory. `a.ttf` is `Face("F")`, and `b.ttf` a face of "F" at 700 that the listing reads as usable: <br>- with an `hhea` of 10 bytes, `InvalidDataException`; <br>- with CFF outlines of `CharstringType` 1, `NotSupportedException`. <br>Each message starts "Face 0 of {b.ttf's path}: " and ends with the inner exception's message, which has the same type. The registry has no family |
    | `AClashKeepsTheFacesBeforeIt` | The registry has DejaVuSans-Bold as "Noto Serif" at 700. `RegisterSystemFamily("Noto Serif", catalog)` throws `Register`'s `ArgumentException`. Afterwards 400 matches NotoSerif-Regular, and 700 still DejaVuSans-Bold |
    | `TryRegistersAFamilyOrSaysItIsntListed` | It returns true for "DejaVu Sans", which then matches. It returns false for "Nope" and changes nothing. A clash, and a face that can't load, throw from it as from `RegisterSystemFamily` |
    | `AnUnlistedFamilyThrows` | "Nope": `ArgumentException`, `ParamName` "family", with ruling 8's message |
    | `TheArgumentsAreChecked` | For each of the four methods: a null registry throws `ArgumentNullException` "registry"; a null family `ArgumentNullException`; "  " `ArgumentException`. For the two with a catalog: a null catalog throws `ArgumentNullException` "catalog" |
    | `AFileGoneSinceTheScanRegistersNothing` | `DejaVuSans-Bold.ttf` is deleted after the scan. "DejaVu Sans" throws `FileNotFoundException`, and the registry has no family |
  - **`InstalledFontsTests`:** ruling 10's three tests.

- [ ] **Step 2: run** both classes. Expected: the build fails, because there is no `RegisterSystemFamily`.

- [ ] **Step 3: build** ruling 8, and rewrite the API listing.

- [ ] **Step 4: run** both classes, `FontCatalogTests` and `PublicApiTests`. Expected: all pass. Read the saved `.txt`: its counts and time go in the log, without its paths.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - Faces are registered straight into the registry. Expected: `AFaceThatCantLoadRegistersNoneOfItsFamily` fails.
  - The family is registered as the caller spells it. Expected: `AFamilyIsRegisteredAsTheCatalogSpellsIt` fails.
  - A loading failure isn't wrapped. Expected: `AFaceThatCantLoadRegistersNoneOfItsFamily` fails.
  - `TryRegisterSystemFamily` returns false for any `ArgumentException`. Expected: `TryRegistersAFamilyOrSaysItIsntListed` fails.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match. Then `dotnet pack -c Release` of the package into a scratch folder. Expected: no warning, and the `.nupkg` holds `lib/net10.0/Maviray.Pdf.Fonts.System.xml`.

- [ ] **Step 7: commit** `#200 register an installed family`.

### Task 4: The records

**Files:**
- Create: `docs/releases/0.11.0/execution-logs/<date>-issue-200-system-fonts.md`, dated the day the work is done.
- Modify:
  - `docs/releases/0.11.0/README.md`;
  - `docs/releases/0.11.0/execution-logs/2026-12-18-issue-199-collections.md`.

- [ ] **Step 1: the log,** in the P3.26 log's form:
  - each task's red and green runs;
  - the mutants;
  - each ruling made while building;
  - the real folders on the maintainer's Windows machine: the counts, the families, and how long the search took, which SF-03 asks for;
  - which tests were skipped there, and why;
  - the suite's count, and the gate comparison.
- [ ] **Step 2: carry #207's records.**
  - The #199 log's table for #207 gains the two rows of `scratchpad/p207-ci-record.md`, Build [50476608243](https://github.com/Maviray/pdf/actions/runs/50476608243) and Fuzz [50476608402](https://github.com/Maviray/pdf/actions/runs/50476608402), on `db8d6dd`.
  - The index's #199 row says "The review's minors merged, 2026-12-20, in [#207](https://github.com/Maviray/pdf/pull/207) as `0f5e89f`." where it says they are in review.
  - A row for [#200](https://github.com/Maviray/pdf/issues/200), "P3.27 The system fonts package", says "In review", with links to this plan and its log.
  - The status line keeps "in progress", updated to the day of the work.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: all pass. Then commit `#200 record the system fonts package`, with this plan.
- [ ] **Step 4: CI.** The pull request changes nothing under the parsers or the fuzz harness, so only Build runs. Expected: it passes, `ThePackagesPack` and the XML docs step included. The CI record gives the Linux runner's real folders, from the `.txt` in its `generated-pdfs` artifact.
