# #200 P3.27 The system fonts package: execution log

Issue [#200](https://github.com/Maviray/pdf/issues/200). Plan: [2026-12-20-issue-200-system-fonts.md](../plans/2026-12-20-issue-200-system-fonts.md).

- **Approval:** the maintainer approved the plan on 2026-12-20 ("approved").
- **The branch:** `feature/200-system-fonts`, cut from `develop` at `0f5e89f`, the merge of [#207](https://github.com/Maviray/pdf/pull/207).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `0f5e89f`, in Release: 4,285 of 4,285, none skipped. The thirteen gate files match 0.10.0's hashes.

## 2026-12-20

- **Task 1, the package, its rules and where it looks** (`b706d1d`):
  - **Red:** the build failed, because there is no `FontPlatform`.
  - **What was built:**
    - `src/Maviray.Pdf.Fonts.System`, with ruling 1's package ID, description and tags, the reference to the core, and `InternalsVisibleTo` for the tests. It joins the solution, and the tests reference it;
    - `FontPlatform`, and `FontFolders`: `Current`, and `Standard`, which gives ruling 4's folders from the platform, its variables and its special folders. The tests' delegates also check that only `XDG_DATA_HOME`, `XDG_DATA_DIRS` and the three special folders are asked for;
    - `SystemFontsAssemblyTests`, ruling 2's five checks;
    - `PackageTests.ThePackagesPack` packs the package: its DLL and XML docs, the README, licence and notices, no font, and `Maviray.Pdf` at `[9.9.9-pack]` as its only dependency;
    - the build's XML docs check, the publish workflow's first comment and `docs/versions-and-packages.md` name four packages.
  - **Green:** `FontFoldersTests`, `SystemFontsAssemblyTests`, `PackageTests` and `PublicApiTests`, 17 of 17. The solution builds in Release with no warning.
  - **The mutants,** each restored from a copy and touched before the next:

    | Mutant | Failed |
    | --- | --- |
    | A relative `XDG_DATA_HOME` is used | `UnixIgnoresRelativePaths` |
    | Paths are joined with `Path.Join` | `MacOSLooksInTheUsersLibraryThenTheSystems`, and the four Unix tests |
    | A folder listed already is listed again | `UnixFollowsTheXdgVariables` |
    | A `[DllImport]` method is added to `FontFolders` | `CallsNoNativeCode` |
  - **The suite:** 4,298 of 4,298 in Release. The thirteen gate files keep their hashes.

- **Task 2, the catalog** (`6cfbe2e`):
  - **Red:** the build failed, because there is no `FontCatalogFace` or `SkippedFontFile`.
  - **What was built:**
    - `FontCatalog`, with `Installed`, `Scan` and the internal `Search` of rulings 5 and 6: a walk, depth first, with a stack of each open folder's entries in ordinal order; links to folders not followed; each font file read once; every skip with its reason; and of faces alike, the one nearest the normal width;
    - `FontCatalogFace` and `SkippedFontFile`, with internal constructors;
    - the package's `PublicApi.txt`, written by the test and read: the three types and their members, and nothing else;
    - `TestFontFolder`, with ruling 9's helpers, and `PublicApiTests`' row for the package.
  - **Green:** `FontCatalogTests`, `PublicApiTests`, `SystemFontsAssemblyTests` and `FontFoldersTests`: 28 passed, and `LinksToFilesAreRead` skipped. Windows refuses a symbolic link on the maintainer's machine, which has no Developer Mode, so CI's Linux run covers the case.
  - **The mutants,** each restored from a copy and touched before the next:

    | Mutant | Failed |
    | --- | --- |
    | Entries come in the file system's order | `FacesAreListedInTheOrderFound` |
    | `AttributesToSkip` keeps its default | `OnlyFontFilesAreRead` |
    | Links to folders are followed | `LinksToFoldersArentFollowed` |
    | Of equal widths, the last is kept | `OfEqualWidthsTheFirstIsKept` |
    | A blank family is listed | `EveryKindOfSkipHasItsReason` |
    | The lists are `List<T>` | `TheListsCantBeChanged` |
    | The set of files read is gone | `AFileIsReadOnce` |
  - **Rulings:**
    - **`TestFontFolder` removes each junction by itself before it deletes its folder.** Windows' recursive delete throws `UnauthorizedAccessException` on a junction without administrator rights: the first run of `LinksToFoldersArentFollowed` passed every assertion, then failed in `Dispose`. Cost if wrong: none to the package.
    - **The file-link test's skip message names the exception's type, not its message,** which carries the temporary folder's path. Cost if wrong: a less specific message.
    - **Four tests check more than the plan's table:** `TheFaceOfNormalWidthIsKept`'s italic face is spelled "f" and listed as "F", so a family's faces share the first listed face's spelling; `AFileIsReadOnce` also gives the folder in capitals on Windows; `ScanChecksItsArguments` reads a sequence that can be read only once; and `InstalledIsTheStandardFoldersCatalog` checks that a standard folder that doesn't exist is neither in `Folders` nor skipped. Cost if wrong: none.
  - **The suite:** 4,311 in Release: 4,310 passed, and `LinksToFilesAreRead` skipped. The thirteen gate files keep their hashes.

- **Task 3, registering an installed family, and the real folders** (`5472753`):
  - **Red:** the build failed, because `FontRegistry` has no `RegisterSystemFamily` or `TryRegisterSystemFamily`.
  - **What was built:** `SystemFontRegistration`, ruling 8's four methods. The arguments are checked before the installed fonts are read. Each file is read once, every face loads into a registry of its own, and only then are the faces registered, from the same bytes. A loading failure is thrown again as its own type, "Face {index} of {path}: {message}", with the first as its inner exception. The API listing gains the four methods, and nothing else.
  - **Green:** `SystemFontRegistrationTests`, `InstalledFontsTests`, `FontCatalogTests` and `PublicApiTests`: 29 passed, and `LinksToFilesAreRead` skipped, as in Task 2.
  - **The real folders on the maintainer's Windows machine,** from the summary that `TheInstalledFontsGiveAFamilyThatRegisters` saved:
    - two folders: the user's fonts folder, which exists and holds no file, and the Windows fonts folder;
    - 353 font files read, the spec's count. 352 faces are listed, from 326 files, in 188 families;
    - 27 faces skipped, and no folder or file:
      - 10 alike to a face nearer the normal width: the four Arial Narrow faces, whose family is "Arial", the four condensed Bodoni MT faces, and two Candara Light faces;
      - 10 without a Unicode `cmap` subtable: Bookshelf Symbol 7, Marlett, MS Outlook, MS Reference Specialty, MT Extra, Symbol, Webdings, and Wingdings 1 to 3;
      - 6 variable fonts: Bahnschrift, Cascadia Code, Cascadia Mono, Segoe UI Variable, and Sitka's two;
      - 1 colour font, Segoe UI Emoji;
    - Arial and Cambria are listed. Cambria registers, and its face at 400, upright, is `Cambria`, from `cambria.ttc`, face 0;
    - **the time** (SF-03): the search took 33 ms. It ran just after `Installed` had read the same files, so the file system's cache held them; a first search after a restart reads them from the disk.
  - **The mutants,** each restored from a copy and touched before the next:

    | Mutant | Failed |
    | --- | --- |
    | Faces are registered straight into the registry | both cases of `AFaceThatCantLoadRegistersNoneOfItsFamily`, and `AFileGoneSinceTheScanRegistersNothing` |
    | The family is registered as the caller spells it | `AFamilyIsRegisteredAsTheCatalogSpellsIt` |
    | A loading failure isn't wrapped | both cases of `AFaceThatCantLoadRegistersNoneOfItsFamily` |
    | `TryRegisterSystemFamily` returns false for any `ArgumentException` | `TryRegistersAFamilyOrSaysItIsntListed` |
  - **Ruling:** `AFileGoneSinceTheScanRegistersNothing` deletes `DejaVuSans.ttf`, not `DejaVuSans-Bold.ttf` as the plan's table has it. The catalog lists the bold file first, since "-" sorts before ".", so deleting it would fail before any face loaded. Deleting the regular file, listed second, lets the bold face load first, so the test shows that a loaded face doesn't reach the registry; the first mutant fails it too. Cost if wrong: none.
  - **The suite:** 4,325 in Release: 4,324 passed, and `LinksToFilesAreRead` skipped. The thirteen gate files keep their hashes. `dotnet pack` of the package in Release gives no warning, and the package holds `lib/net10.0/Maviray.Pdf.Fonts.System.xml`.

- **Task 4, the records:** this log; the #199 log's table for [#207](https://github.com/Maviray/pdf/pull/207) gains the two runs on its CI record, on `db8d6dd`; and the release index's #199 row says the minors merged, with a row for #200.
