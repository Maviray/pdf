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

- **The final review,** by one fresh reviewer on the whole branch, `0f5e89f..9d13d33`. It read the diff and the core's `FontRegistry`, `FontFaceInfo` and `FontFaceReader`, ran the package's five test classes and `PublicApiTests` in a worktree of its own, 42 passed and `LinksToFilesAreRead` skipped, and probed the real Windows folders: `Installed` took 32 ms, and every one of the 188 listed families registers through `RegisterSystemFamily`, in 1,079 ms. Its verdict: ready to merge.
  - **Critical:** none.
  - **Important:** none.
  - **Rulings on what the reviewer set aside:**
    - **Links to folders aren't followed,** as SF-02 decides. The spec amendment below raises it with the maintainer.
    - **Faces that lose to the normal width, or declare the wrong weight, can't be registered by name,** as FC-02 and SF-03 decide. The amendment below raises it too.
    - **Registering reads a whole file,** which the spec's risks accept, as the core's `Register(path)` does.
    - **Fonts the Windows registry lists elsewhere, fontconfig's configuration, and `.dfont`, `.pfb` and WOFF files** are outside the spec: SF-01 reads no registry and no configuration.
    - **Mac Catalyst, Android and iOS** have no folders, as SF-02's "any other platform" has it.
    - **A file reached by two spellings of its path,** such as a short name or a link, is read twice, and the second is skipped as alike. Ruling 5 tells files apart by path, and nothing wrong is registered.
    - **Family names with stray spaces or NUL characters, and their Unicode normalization,** are the core's reading of names (FC-02).
    - **Fonts installed or removed while the process runs:** `Installed` is read once, as SF-03 decides, and `Scan` reads again. Minor 4 is the one case graded.
    - **`TestFontFolder.Unreadable` needs a user who isn't root on Linux.** CI runs as `runner`. A move into a root container would fail `EveryKindOfSkipHasItsReason` at once, so it can't pass unnoticed.
    - **The root README doesn't name the package yet;** RG-04 has it named when 0.11.0 is released.
  - **Minors, for the maintainer:**
    1. **A search that throws stays thrown.** `Installed` is a `Lazy` that keeps its factory's exception, and `Read` catches only the four exceptions `ReadFaces` documents. Another one, which only a bug in the core could raise, would make `Installed` and the two methods without a catalog throw until the process restarts, where it would otherwise skip one file.
    2. **A named pipe with a font's extension stops the search on Linux and macOS.** Opening it waits for a writer, and every thread that asks for `Installed` waits behind it. Skipping an entry of length 0 before opening it would avoid that. Minors 1 and 2 can share one change.
    3. **"isn't installed" is said of families that Windows shows as installed,** when the catalog skipped all their faces: Segoe UI Emoji, Bahnschrift, Cascadia Code, Arial Narrow and about nine more on Windows 11. SF-04 gives the wording; the message could add that `FontCatalog.Skipped` lists what was left out, and why.
    4. **A catalog gone stale with fewer faces,** such as a collection replaced by a single font after the search, throws `Register`'s `ArgumentOutOfRangeException`, with the parameter `faceIndex` and no file name, from both methods. It isn't documented. Nothing is registered.
    5. **`Scan` lets `Path.GetFullPath`'s argument errors through,** with the parameter `path`: a folder of spaces on Windows, and one with a NUL character. Nothing has been read when they throw.
    6. **`FontCatalog`'s summary says it lists each face "that registers".** A listed face can still be refused by `Register`; its remarks say "reports usable".
    7. **`InstalledIsReadOnce` shows that one instance is published,** not that the search ran once.
    8. **`Build` works on a list of objects with casts,** and finds alike faces by a linear search within a family.
    9. **The real-folders test registers only the first family.** Registering every listed family, about a second here, would give CI's Linux run the same evidence, and keep one font that can't load from failing the test alone.
  - **For a later spec amendment, the maintainer's to decide:**
    - **Links to folders aren't followed** (SF-02). A Linux user who links a folder of fonts into `~/.local/share/fonts` gets none of them, nor do NixOS and Guix, whose font folders are links; fontconfig follows such links. Following them, with a set of the folders reached, would still end loops.
    - **Some faces can't be registered by name.** The narrow Arial and condensed Bodoni faces lose to the normal width under their typographic family, and Candara Light's `OS/2` declares the weight 400, so it loses to Candara. Listing such faces under their legacy family too would need the core's `FontFaceInfo` to give it.

- **CI** on pull request [#208](https://github.com/Maviray/pdf/pull/208). It changes nothing under the parsers, the fuzz harness or its corpus, so Fuzz doesn't run and Build is the only check:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [50628650398](https://github.com/Maviray/pdf/actions/runs/50628650398) | `2159b55` | Build passed, restoring veraPDF and Mustang from the cache: 4,351 of 4,351, none skipped, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,807,584, table 322,536,368, catalogue 617,827,064. The thirteen gate files in its `generated-pdfs` artifact keep 0.10.0's hashes |

- **The real folders on Linux,** from that artifact's summary: the search looked in `/usr/local/share/fonts` and `/usr/share/fonts`, read 53 files in 13 ms, and listed 44 faces from 44 files, in 8 families: DejaVu Math TeX Gyre, DejaVu Sans, DejaVu Sans Mono, DejaVu Serif, Lato, Liberation Mono, Liberation Sans and Liberation Serif. It skipped no folder, no file and 9 faces: the 8 condensed faces of DejaVu Sans and DejaVu Serif, alike to their normal widths, and Noto Color Emoji, a colour font. `LinksToFilesAreRead`, skipped on Windows, ran and passed there.
