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
  | [50629680859](https://github.com/Maviray/pdf/actions/runs/50629680859) | `39f0e2c` | Build passed, on the CI record: 4,351 of 4,351, none skipped, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,818,320, table 322,536,272, catalogue 617,815,936 |

- **The real folders on Linux,** from that artifact's summary: the search looked in `/usr/local/share/fonts` and `/usr/share/fonts`, read 53 files in 13 ms, and listed 44 faces from 44 files, in 8 families: DejaVu Math TeX Gyre, DejaVu Sans, DejaVu Sans Mono, DejaVu Serif, Lato, Liberation Mono, Liberation Sans and Liberation Serif. It skipped no folder, no file and 9 faces: the 8 condensed faces of DejaVu Sans and DejaVu Serif, alike to their normal widths, and Noto Color Emoji, a colour font. `LinksToFilesAreRead`, skipped on Windows, ran and passed there.

- **The review's minors, fixed** at the maintainer's request ("yes push and raise a pr. lets fix minors in a follow up"), after [#208](https://github.com/Maviray/pdf/pull/208) merged as `b165a3c`, on `feature/200-review-minors`, cut from that merge. The maintainer chose minor 1's fix, skipping a file whatever its reading throws, and minor 3's, a message that says the family's faces were skipped. The baseline is #208's: the tree of `b165a3c` differs from that of `2159b55` only in this log and the index, and on `2159b55` the suite gave 4,325 in Release, 1 skipped, with the thirteen gate files keeping their hashes.
  - **The catalog's build** (minor 8, `a7095a6`). Each thing the search finds is one record, `Found`: its path, the face `ReadFaces` gave, if any, and the reason it is skipped, which a face to list has none of. The face kept for a family, weight and style is found by one look-up, in a dictionary of each family's faces by weight and style. Nothing else changes: the package's tests, 38 of 39 and 1 skipped, as before.
  - **Reading a file** (minors 1 and 2, `680ef7d`).
    - A file of length 0, or a link whose last target has length 0, is skipped before it is opened, with "The file is empty." A named pipe has length 0, so a search can no longer wait on one for a writer, on Linux and macOS.
    - Any failure to read a file but running out of memory skips the file, so a bug in the core can't make `Installed`, a `Lazy` that keeps its factory's exception, throw until the process ends. A failure `ReadFaces` documents gives its message as the reason, as before; another gives its type's full name, then its message.
    - The search takes its reader as an internal argument, so a test can make reading fail as only a bug could.
    - **Red:** `AnEmptyFileIsSkippedUnopened`, whose empty file is held open with no sharing, failed with the lock's message as the reason, since the search opened the file. `AnyFailureReadingAFileSkipsIt` failed with its `IndexOutOfRangeException` thrown out of the search. `RunningOutOfMemoryStopsTheSearch` passed before and after: it holds the line the fix mustn't cross.
    - **Green:** the package's tests, 41 of 43, with 2 skipped on Windows: `LinksToFilesAreRead`, and `ANamedPipeDoesntHoldUpTheSearch`, which makes its pipe with `mkfifo` and runs on CI's Linux runner.
    - **Rulings:**
      - **A file is empty when the file system says its length is 0.** It's read without opening the file. A named pipe, a socket and a device say 0 too, and an empty file is no font anyway, so its reason only gets clearer. Cost if wrong: a file system that reports 0 for a real font file would have it skipped; none is known.
      - **A link's length is its last target's,** since on Windows a symbolic link to a file reports length 0 itself. No test here can make that link: `LinksToFilesAreRead` is skipped on a Windows machine without Developer Mode, and on Linux a link's own length isn't 0. So the mutant that drops the look-up passes both runs (below). Cost if wrong: on Windows, a font reached by a symbolic link would be skipped as empty.
      - **Running out of memory still stops the search.** It says nothing about the file, and the process may not survive it. Cost if wrong: a file whose reading runs out of memory stops the search, and `Installed` keeps the exception, as before.
    - **The mutants,** each restored from a copy before the next:

      | Mutant | Failed |
      | --- | --- |
      | Running out of memory is caught too | `RunningOutOfMemoryStopsTheSearch` |
      | A failure `ReadFaces` doesn't document gives only its message | `AnyFailureReadingAFileSkipsIt` |
      | Every failure gives its type's name | `EveryKindOfSkipHasItsReason` |
      | A link's own length is taken, not its target's | none, as the ruling above says |
  - **Registering** (minors 3 and 4, `62f9dae`).
    - A family the catalog lists no face of, but skipped faces of, such as Bahnschrift or Segoe UI Emoji on Windows 11, throws "The family '...' is installed, but the catalog skipped each of its faces: FontCatalog.Skipped gives the reasons." A family with no face at all keeps "isn't installed: the catalog lists no face of it." `TryRegisterSystemFamily` returns false for both. The catalog keeps its skipped faces' families internally, so the public API doesn't change.
    - A face the catalog lists that its file no longer has, as when a collection is replaced by a single font after the search, throws `IOException`: "Face 1 of ...: the file has changed since the search, and has no such face now.", with `Register`'s `ArgumentOutOfRangeException` inside. Nothing is registered, and the four methods' docs say so.
    - **Red:** `AFamilyWhoseFacesWereAllSkippedSaysSo` failed with the "isn't installed" message, and `AFaceGoneSinceTheScanRegistersNothing` with `ArgumentOutOfRangeException`: "The file has 1 face, so the face index must be 0."
    - **Green:** the package's tests, 43 of 45, 2 skipped.
    - **Rulings:**
      - **A face gone since the search throws `IOException`,** as a file deleted since the search does: the catalog is older than the file, and no argument of the caller's is wrong. Cost if wrong: a caller who catches `InvalidDataException` for any trouble with the fonts misses it.
      - **The message names the family as the caller spelled it,** as "isn't installed" does. Cost if wrong: none; families compare ignoring case.
      - **A face whose font names no family counts for no family.** Cost if wrong: none; no name could find it.
  - **Scan's folders** (minor 5, `cbda863`). `Scan` checks each folder's path with the others, before any is read, and throws "A folder isn't a valid path." for the parameter `folders`, with `GetFullPath`'s exception inside: a folder with a NUL character, and on Windows one of spaces. **Red:** `ScanChecksItsArguments` failed with the parameter `path`. **Green:** the package's tests, 43 of 45, 2 skipped.
  - **The real folders, a test's name and the summary** (minors 6, 7 and 9, `574a3a3`).
    - `EveryInstalledFamilyRegisters`, formerly `TheInstalledFontsGiveAFamilyThatRegisters`, registers every family `Installed` lists, each in a registry of its own, and lists the families that fail together, in its assertion and in the summary it saves. On the maintainer's Windows machine it registered 188 of 188 families in 2,125 ms; its search took 63 ms in that run. CI's Linux run gets the same evidence.
    - `EveryThreadGetsTheOneInstalledCatalog`, formerly `InstalledIsReadOnce`, is named for what it shows, and says that the factory's single run is `Lazy`'s.
    - `FontCatalog`'s summary says it lists each usable face, not each face "that registers", which `Register` can still refuse.
  - **The spec** (`20d5600`): NA-01 refuses a folder that isn't a valid path; SF-03 skips a file of length 0 unopened, and a file for any failure but running out of memory; SF-04 says a family whose every face was skipped is installed, and names a face gone since the search. Each is an amendment dated 2026-12-20.
  - **The suite:** 4,331 in Release, 4,329 passed and 2 skipped on Windows, with no warnings: the baseline's 4,325, and 6 new cases. The thirteen gate files keep their hashes. The spec points S1 and S2 stay the maintainer's to decide.

- **CI** on pull request [#209](https://github.com/Maviray/pdf/pull/209). It changes nothing under the parsers, the fuzz harness or its corpus, so Fuzz doesn't run and Build is the only check:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [50632610488](https://github.com/Maviray/pdf/actions/runs/50632610488) | `18c5695` | Build passed, restoring veraPDF and Mustang from the cache: 4,357 of 4,357, none skipped, so `ANamedPipeDoesntHoldUpTheSearch` and `LinksToFilesAreRead` ran and passed; 555 of 555 without ICU; and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,817,032, table 322,540,288, catalogue 617,836,128. The thirteen gate files in its `generated-pdfs` artifact keep 0.10.0's hashes |
  | [50633363352](https://github.com/Maviray/pdf/actions/runs/50633363352) | `1754da0` | Build passed, on the CI record: 4,357 of 4,357, none skipped, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,812,272, table 322,505,712, catalogue 617,832,136 |

- **The real folders on Linux,** from that artifact's `EveryInstalledFamilyRegisters.txt`: the same 53 files, 44 faces, 8 families and 9 faces skipped as on #208's run, the search in 5 ms, and 8 of 8 families registered, in 118 ms.
