# #199 P3.26 Collections: execution log

Issue [#199](https://github.com/Maviray/pdf/issues/199). Plan: [2026-12-18-issue-199-collections.md](../plans/2026-12-18-issue-199-collections.md).

- **Approval:** the maintainer approved the plan on 2026-12-18 ("yes").
- **The branch:** `feature/199-collections`, cut from `develop` at `0b43754`, the merge of [#205](https://github.com/Maviray/pdf/pull/205).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `0b43754`, in Release: 4,178 of 4,178, none skipped. The thirteen gate files match 0.10.0's hashes.

## 2026-12-18

- **Task 1, cutting a face out of a collection** (`7f924fb`):
  - **Red:** the build failed, because there is no `FontFileReader`.
  - **What was built:**
    - `FontFileReader`, which reads parts of a file from a seekable stream;
    - `FontCollection`: `FaceOffsets`, ruling 3's header and its five messages; `FaceDirectory`, a face's directory with the sum check, each message after "Face {i}: "; `FaceFile`, ruling 4's file of a face's own, and a single font's own bytes, untouched; and `CheckIndex`, ruling 5's two messages;
    - `TableDirectory.ReadFace`, a directory at an offset, with offsets from the file's start, the version check of ruling 4, and each record's checksum. `TableDirectory.Read` no longer knows collections;
    - `TrueTypeFont.Load(file, faceIndex)`, which `Load(file)` calls with 0;
    - `TestCollectionBuilder`, `TestFonts`' two collection paths, and `make_test_fonts.py --collections`, which wrote both collections with ruling 1's SHA-256s;
    - the two collections, and `*.otc binary` in `.gitattributes`.
  - **Green:** `FontCollectionTests`, `TrueTypeFontTests`, `TableDirectoryTests`, `TestFontsTests` and `FontRegistryTests`, 122 of 122.
  - **The mutants,** each restored and touched before the next:

    | Mutant | Failed |
    | --- | --- |
    | The tables aren't padded | `EachFaceIsCutIntoAFileOfItsOwn`, a table's offset 276 expected |
    | `entrySelector` is the log rounded up | `EachFaceIsCutIntoAFileOfItsOwn`, `entrySelector` 3 expected |
    | The sum check is gone | `AFacesDirectoryIsCheckedAsAFontsIs(sum)` |
    | Version 2.0 is refused | `AVersionTwoHeaderIsReadAsVersionOne` |
    | A single font is copied | `ASingleFontIsItsOwnOnlyFace` |
  - **The suite:** 4,208 of 4,208 in Release. The thirteen gate files keep their hashes.
- **Task 2, registering a face and listing a file's faces** (`f4044a6`):
  - **Red:** the build failed, because there is no `FontFaceInfo`, which `ReadFaces` returns.
  - **What was built:**
    - `FontRegistry`'s three `Register` overloads with a face index, which the three without one call with 0, and the three `ReadFaces`: a path through an unbuffered `FileStream`, bytes through a `MemoryStream` without a copy, and a stream copied from its position;
    - `FontFaceInfo`, built as `Diagnostic` is;
    - `FontFaceReader`, ruling 6's listing under ruling 7's budget and size check;
    - the shared refusals and fields: `TrueTypeFont.RefusalOf`, `WeightClassOf`, `ItalicOf` and `RegisteredWeight`; `CharacterMap.NoUnicodeSubtable`, `Preference`, and `FindSubtable`, which takes the table's length, so the listing searches the records alone; `EmbeddingPermissions.RefusalOf`; and `Os2Table.WidthClass`;
    - `FontFileReader`'s allowance, and `FontCollection.InFace`;
    - `PublicApi.txt`, which gains the three overloads, the three `ReadFaces` and `FontFaceInfo`, 14 lines, and nothing else. The write variable rewrote the other two packages' listings with other line endings only, and they were restored;
    - `RecordingStream`, and `TestFontBuilder.WidthClass`.
  - **Green:** `FontFaceReaderTests`, `FontRegistryTests`, `PublicApiTests`, `TrueTypeFontTests`, `CharacterMapTests` and `EmbeddingPermissionsTests`, 154 of 154.
  - **Rulings:**
    - **`RefusalOf` is shared** by `Register` and the listing, so comparing the two can't catch the plan's second mutant, colour before `fvar`. `EachReasonIsTheMessageRegisterThrows` also checks that each message names its reason.
    - **Running out of the budget isn't a face's damage,** so its message has no "Face {i}: " in front. `FontFileReader.Exhausted` tells `FaceDirectory` and the listing not to add it.
    - **A face without `cmap` gets no reason.** The font is damaged, which FC-02 leaves to `Register`, as `InvalidDataException`.
    - **The overloads without an index call those with one,** with 0, so the two can't drift.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | `WidthClass` is read at offset 4 | `EachFieldIsTheFontsOwn(width 3)` |
    | Colour is checked before `fvar` | `EachReasonIsTheMessageRegisterThrows(fvar COLR)` |
    | `cmap` is read whole | `ReadFacesReadsOnlyItsParts`, for both collections |
    | The budget is gone | `RepeatedFacesRunOutOfTheBudget` |
    | The overloads with an index load face 0 | `EachFaceOfACollectionRegisters`, six of six; `TheFaceIndexIsCheckedAtTheCall`, nine of nine; and `AStreamIsReadFromItsPosition` |
  - **The suite:** 4,255 of 4,255 in Release. The thirteen gate files keep their hashes.
- **Task 3, documents from collections** (`e11edaa`):
  - **What was built:** `CollectionDocumentTests`, no product code.
  - **Green:** 8 of 8. The first run passed 7: at 14 points, DejaVu Sans Bold wraps ruling 12's line before "2026" on the A5 page, so pdftotext gave the line with a break in it.
  - **Ruling:** `AWholeFaceEmbedsItsOwnFile` compares pdftotext's and PDFium's text with the break read as a space. The size and the page stay ruling 12's.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | A face's file leaves out the tables it shares with face 0 | `AFaceDrawsAsItsOwnFileDoes` and `TwoFacesOfOneCollectionDrawAsTheirFilesDo`, for face 1 of both collections, the `.ttc`'s for its shared `FFTM` and `gasp`; and `FacesFromCollectionsPassVeraPdf` |
    | A whole face's `FontFile2` holds the collection | `AWholeFaceEmbedsItsOwnFile` |
  - **The suite:** 4,263 of 4,263 in Release. The thirteen gate files keep their hashes.
- **Task 4, fuzzing and damage** (`232208f`):
  - **Red:** the build failed, because there is no `ExerciseFaces`, `CheckListing` or `CheckRefusal`.
  - **What was built:**
    - ruling 11 in the `font` target. It lists a file's faces with `FontRegistry.ReadFaces` first. A single font the listing refuses must not load (`CheckRefusal`); a collection's refusal isn't checked, since the listing refuses a collection for any face's damage, and a face loads without reading the others;
    - it then loads the first four faces (`MostFaces`) with `ExerciseFaces`. A face that loads must be what its listing says, by `CheckListing`: no reason to refuse it, and its family, PostScript name, registered weight and style. It is then exercised as any font. The file is accepted when one face loaded at least, and each that loaded was;
    - `DamagedCollectionTests.Collection`, of the damage tests' format 4 font and name-keyed CFF font, 1,344 bytes;
    - two seeds, `seed-collection`, that collection, and `seed-noto-serif.otc`, 680,900 bytes. `DejaVuSans.ttc`, 1,462,740 bytes, is larger than the driver's 1 MiB, so it isn't a seed. The `font` corpus has fifteen files;
    - the fuzzing guide: the font target's contract gains the faces, the seeds gain the two collections, and the status is 2026-12-18.
  - **Green:** `FuzzTargetsTests`, `FuzzCorpusTests`, `DamagedCollectionTests` and `DamagedFontTests`, 67 of 67. `FuzzCorpusTests` replays both new seeds, and the fuzz project builds without warnings.
  - **Ruling:** the plan's third mutant, `FaceOffsets` without its check that a face's directory fits, can't escape. `TableDirectory.ReadFace` checks the same, and throws `InvalidDataException`, so only the message changes, which Task 1's `TheHeaderIsChecked(directory)` pins. The run removed both checks instead. Cost if wrong: none; the plan's mutant stays covered by Task 1's test.
  - **The mutants,** each restored from a copy before the next:

    | Mutant | Failed |
    | --- | --- |
    | `CheckListing` compares nothing | `AListingThatDisagreesWithItsFaceIsAFinding` |
    | `MostFaces` is ignored | `OnlyTheFirstFourFacesAreLoaded` |
    | Neither `FaceOffsets` nor `ReadFace` checks that a face's directory fits | `EveryTruncationThrowsInvalidData`, `EveryByteChangeKeepsTheContract`, with 21 changes escaping as `ArgumentOutOfRangeException`, and `EachTargetRefusesTheStartOfAFile(font)` |
  - **The suite:** 4,271 of 4,271 in Release. The thirteen gate files keep their hashes.
- **The spec's risk of large collections:** `ReadFaces` read 32,349 bytes of `DejaVuSans.ttc`'s 1,462,740, 2.2%, and 3,572 of `NotoSerif.otc`'s 680,900, 0.5%, as the stream of `ReadFacesReadsOnlyItsParts` recorded its reads. The test allows a twentieth of each file. A path is read through an unbuffered `FileStream`, so only those parts leave the disk. `Register` reads the whole file, by ruling 5, and a loaded face keeps only its own tables.
- **Task 5, the records:** this log; the plan; #205's two CI runs on its CI record, in the #198 log; and the 0.11.0 index's rows for #198 and #199.
  - **The suite:** 4,271 of 4,271 in Release. The thirteen gate files keep their hashes.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `0b43754..3a17673`.
  - **What it verified,** in a worktree of its own:
    - the suite, 4,271 of 4,271 in Release, and the thirteen gate files' hashes. `make_test_fonts.py --collections` gave both collections' SHA-256s, and the fuzz project builds without warnings;
    - fontTools 4.68.0 on the four cut faces: every table decompiles, and the directories' fields and the tables' checksums are right;
    - 38 faces of 15 Windows `.ttc` files: each lists, from 0.02% to 0.68% of its file, loads, and agrees with its listing and with fontTools;
    - 60,000 random changes of `DamagedCollectionTests.Collection`, and 3,000 of the `.otc`'s header and directories, through the listing, each face's load and `CheckListing`: no escape, no face listed as usable and refused as unsupported, and no other reason;
    - a mutant and three probes, which found the two findings below and minors 1 and 3.
  - **Critical:** none.
  - **Important:**
    1. **Ruling 7's budget counted the bytes a listing reads, not its faces.** A collection of N faces, each at one empty table directory, costs 12 bytes a face against 16 of allowance, so it never runs out: 1 MB listed 262,000 faces, allocating 97 MB and keeping 17 MB, and 32 MB listed 8,000,000 in 17 seconds. P3.27's listing of installed fonts will read user-writable folders with it.
       - **Fixed** (`84e9c16`): each face of a collection costs the allowance 1,024 bytes besides its reads, charged in `FaceOffsets` before its offset is read. A file lists no more than about four faces a KiB, and 64 more. The message is now "Listing the faces reads more than {allowance:N0} bytes from a file of {length:N0}, counting 1,024 for each face, so the file lists more faces, or repeats more parts, than its size holds."
       - **Tests:** `AFileOfMoreFacesThanItsSizeAllowsIsRefusedFirst`, the reviewer's file of 262,000 faces: refused after reading the 12-byte header, with less than 64 KiB allocated. `RepeatedFacesRunOutOfTheBudget` now repeats a `name` table of 60 KB over ten faces, so it runs out on the reads, not on the faces.
    2. **Nothing tested that loading refuses a face as unsupported only as its listing says.** The reviewer's mutant, which counts a `cmap` subtable of any format, survived 157 tests: the reasons test had only a (1, 0) subtable, which the search never reaches, and the fuzz target skipped a face whose load threw `NotSupportedException`. Review Focus 5 names that case.
       - **Fixed** (`3d3c132`): `EachReasonIsTheMessageRegisterThrows` gains a (3, 1) subtable in format 6. The font target checks a face that loading refuses as unsupported with `CheckLoadRefusal`: the listing must give that message as its reason, save the `CFF ` table's own refusals, which it doesn't read (ruling 6). The fuzzing guide says so.
       - **Tests:** the new row, and `ALoadRefusalTheListingDidNotGiveIsAFinding`, which checks `CheckLoadRefusal` and that `ExerciseFaces` calls it.
  - **Red:** the two budget tests failed, one with the old message and one with no exception, as the 262,000 faces listed. The build failed without `CheckLoadRefusal`. The new `cmap` row passes on the code, which is right, and failed under the reviewer's mutant.
  - **Green:** `FontFaceReaderTests`, `FontCollectionTests`, `FontRegistryTests`, `FuzzTargetsTests` and `DamagedCollectionTests`, 121 of 121; then `FuzzTargetsTests`, `FontFaceReaderTests`, `DamagedCollectionTests`, `DamagedFontTests` and `FuzzCorpusTests`, 93 of 93, so the new check finds no disagreement in the damage tests or the corpus. The fuzz project builds without warnings.
  - **The mutants,** each restored from a copy before the next:

    | Mutant | Failed |
    | --- | --- |
    | A face costs nothing | `AFileOfMoreFacesThanItsSizeAllowsIsRefusedFirst` |
    | A read spends nothing | `RepeatedFacesRunOutOfTheBudget` |
    | A `cmap` subtable of any format counts | `EachReasonIsTheMessageRegisterThrows(cmap 3 1 format 6)` |
    | `ExerciseFaces` doesn't call `CheckLoadRefusal` | `ALoadRefusalTheListingDidNotGiveIsAFinding` |
  - **The suite:** 4,274 of 4,274 in Release, with no warnings. The thirteen gate files keep their hashes.
  - **Rulings on the fixes:**
    - **A face costs 1,024 bytes,** the reviewer's figure. A file lists at most about four faces a KiB, and 64 more, so the reviewer's file stops at its header, while real collections, of tens of faces at most, stay far inside. Cost if wrong: a collection of more than 64 faces of under 256 bytes each is refused, and none exists.
    - **The charge sits in `FaceOffsets`,** which loading shares. Loading's reader has no allowance, so it never runs out there, and one place charges each face before its offset is read. Cost if wrong: none.
    - **`CheckLoadRefusal` knows the `CFF ` table's two refusals by their start,** "The 'CFF ' table has ". They are the only refusals on loading that the listing can't give, and both start so. Cost if wrong: a new refusal worded otherwise becomes a fuzz finding, which a test run shows at once.
  - **Rulings on what the reviewer set aside:**
    - **A whole face's `FontFile2` keeps the collection's `head.checkSumAdjustment`,** which fontTools reports as wrong for the cut face. Ruling 4 copies tables unchanged, no PDF reader checks the field, and veraPDF passes.
    - **`Register` reads a whole collection and copies it before cutting a face.** Ruling 5 and the spec's risk of large collections accept that; the loaded face keeps only its own tables.
    - **`ReadFaces(Stream)` reads the whole stream** (ruling 7), as `Register(Stream)` does. Its summary's wording is minor 2.
    - **The listing doesn't predict the `CFF ` table's `CharstringType` and `SyntheticBase` refusals** (ruling 6). OpenType allows neither.
    - **A FIFO or a device passed as a path** throws the framework's `NotSupportedException` from `FileStream.Length`. No font is one.
    - **A file truncated while it is listed** throws `EndOfStreamException`, an `IOException`, which the path overloads document.
    - **The allocation guard's ceilings** run only in CI. A load's new overhead, a `MemoryStream`, a reader, a 4-byte array and a one-element list, is constant.
    - **Which language's `name` record gives the family** is F-03's, unchanged.
    - **The hour of fuzzing** runs in CI on the pull request, as Task 5 says.
  - **Minors, for the maintainer:**
    1. **Damage in a part the listing reads refuses the whole file.** Damage in one face's `name`, `OS/2`, `head` or `cmap` records hides its siblings, and turns a face that `Register` refuses as unsupported into `InvalidDataException`. Ruling 6 chose this; FC-02 names only header and directory damage. It matters for the listing of installed fonts.
    2. **`ReadFaces(Stream)`'s summary says only the parts that describe the faces are read,** but the stream is copied to its end. A stream over 2 GB throws `IOException` from the `MemoryStream`, as `Register(Stream)` does.
    3. **The new overloads change two odd calls.** `Register("F", data, 0)`, whose literal 0 was a weight and threw, now registers face 0, and `Register("F", data, default)` is now ambiguous.
    4. **A negative face index is checked only after the file is read** and its header parsed.
    5. **The three `ReadFaces` summaries** each have one unwrapped line of 158 to 176 characters.

## 2026-12-19

- **CI** on pull request [#206](https://github.com/Maviray/pdf/pull/206). It changes `src/Maviray.Pdf/Fonts/**` and the fuzz harness, so Fuzz runs beside Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [50452671409](https://github.com/Maviray/pdf/actions/runs/50452671409) | `b4461eb` | Build passed, restoring veraPDF and Mustang from the cache: 4,300 of 4,300, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,892,408, table 322,536,320, catalogue 617,823,136. The thirteen gate files in its `generated-pdfs` artifact keep 0.10.0's hashes |
  | [50452671480](https://github.com/Maviray/pdf/actions/runs/50452671480) | `b4461eb` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 06:09 to 07:10 UTC, with no finding. The `font` target started from its fifteen seeds and ran 1,154,333 inputs |
  | [50458567088](https://github.com/Maviray/pdf/actions/runs/50458567088) | `3268707` | Build passed, on the CI record: 4,300 of 4,300, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,812,272, table 322,485,024, catalogue 617,832,136 |
  | [50458566951](https://github.com/Maviray/pdf/actions/runs/50458566951) | `3268707` | Fuzz passed, on the CI record: `font`, `jpeg` and `png` each an hour, from 07:13 to 08:13 UTC, with no finding. The `font` target started from its fifteen seeds and ran 864,931 inputs |

- **The review's minors, fixed** at the maintainer's request ("merged. lets fix the minors"), after #206 merged as `bd8bc48`, on `feature/199-review-minors`, cut from that merge. The maintainer chose minor 1's fix, a reason for each damaged face, and minor 3's, a note in the docs. The baseline on `bd8bc48`, in Release: 4,274 of 4,274, and the thirteen gate files keep their hashes.
  - **A damaged face is listed with its damage** (minor 1, `233faa5`). `FontFaceInfo` gains `DamageReason`: the message of the `InvalidDataException` that registering the face throws, when a table every font needs is missing, or its `name`, `head` or `OS/2` table or `cmap`'s encoding records are damaged. The file's other faces are listed as usual, so damage in one face of a collection no longer hides the others.
    - **The order:** a face gets the first verdict `Register` meets, in its order: `name`; the directory's refusals, then its missing tables; `head`; `cmap`; `OS/2`; embedding. So a variable font with a damaged `OS/2` keeps its `NotSupportedReason`, and a face has at most one of the two. Damage gets the PostScript name in front, as `Register`'s message does.
    - **What still throws:** `ReadFaces` throws `InvalidDataException` only for a file that isn't a font, damage in its header or a face's directory, or a file that runs past the read budget.
    - **Shared code:** `TrueTypeFont.MissingTableOf`, the constructor's check of the tables every font needs, is shared with the listing, as `RefusalOf` is. The font fuzz target's `CheckListing` finds a face that loads with damage listed, and the fuzzing guide says so.
    - **Red:** the build failed, because `FontFaceInfo` has no `DamageReason`.
    - **Green:** `EachFaceGetsWhatRegisterMeetsFirst`, ten combinations of damage and refusal, each alone and as a collection's second face beside a usable one, and `AFaceListedAsDamagedThatLoadsIsAFinding`. The theory replaces `DamageInAPartItReadsNamesTheFace`, which wanted the whole file refused. The font, collection, damage, fuzz and public API tests, 189 of 189, and the fuzz project builds without warnings.
    - **Rulings:**
      - **A face missing a table every font needs gets that damage.** The listing reads the directory, and `Register` checks those tables right after its refusals, so the listing can give its message. This replaces Task 2's ruling that a face without `cmap` gets no reason. Cost if wrong: none; the face was listed as usable and refused by `Register`.
      - **A damaged table counts as missing for the face's other fields:** a damaged `name` gives no family, and a damaged `OS/2` the weight from `head.macStyle`. Cost if wrong: a wrong field on a face that can't be registered anyway.
    - **The mutants,** each restored from a copy before the next:

      | Mutant | Failed |
      | --- | --- |
      | `RefusalOf` comes before the `name` table's damage | `EachFaceGetsWhatRegisterMeetsFirst(name fvar)` |
      | The missing tables aren't checked | `EachFaceGetsWhatRegisterMeetsFirst(no maxp)` |
      | `cmap` comes before `head` | `EachFaceGetsWhatRegisterMeetsFirst(head cmap)` |
      | `OS/2`'s damage comes before `cmap` | `EachFaceGetsWhatRegisterMeetsFirst(cmap OS/2)` |
      | Damage has no PostScript name in front | five damage cases of `EachFaceGetsWhatRegisterMeetsFirst`, and `AFaceListedAsDamagedThatLoadsIsAFinding` |
      | `CheckListing` ignores `DamageReason` | `AFaceListedAsDamagedThatLoadsIsAFinding` |
  - **A negative face index is refused before the file is read** (minor 4, `8998e8c`). The three `Register` overloads with a face index check it after their other arguments, so a path isn't opened and a stream isn't read. The message, "A file's faces are counted from 0, so the face index can't be negative.", can't give the face count, which only the file holds.
    - **Red:** `ANegativeFaceIndexIsRefusedBeforeTheFileIsRead` failed with `FileNotFoundException`, and the three cases of -1 in `TheFaceIndexIsCheckedAtTheCall` with the old message.
    - **Green:** `FontRegistryTests` and `FontCollectionTests`, 71 of 71.
    - **The mutants:** without the check in the overload for bytes, `TheFaceIndexIsCheckedAtTheCall(bytes, ttc, -1)` failed. Without it in the overload for a stream, that test's stream case and `ANegativeFaceIndexIsRefusedBeforeTheFileIsRead` failed, and without it in the overload for a path, its path case and the same test.
  - **The docs** (minors 2, 3 and 5, `4abcae9`):
    - `ReadFaces(Stream)` says the stream is copied from its position to its end, as `Register` reads it, and documents the `IOException` of a stream larger than a `MemoryStream` holds.
    - The three `ReadFaces` summaries are wrapped and name `DamageReason`, and their `InvalidDataException` no longer names damage in a part the listing reads.
    - The overloads with a face index say that a third argument of `0` is face 0, and that one of `default` fits both overloads and doesn't compile, so a weight is passed as `null` or by name.
  - **The spec** (`6497522`): FC-02 gains `DamageReason`, NA-01 names it and refuses a negative face index before the file is read, and SF-03 skips a face with a `DamageReason`. Each is an amendment dated 2026-12-19.
  - **The suite:** 4,285 of 4,285 in Release, with no warnings: the baseline's 4,274, and 11 new cases. The thirteen gate files keep their hashes.

- **CI** on pull request [#207](https://github.com/Maviray/pdf/pull/207), for the fixed minors. It changes `src/Maviray.Pdf/Fonts/**` and the fuzz harness, so Fuzz runs beside Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [50470850786](https://github.com/Maviray/pdf/actions/runs/50470850786) | `eb0dfc0` | Build passed, restoring veraPDF and Mustang from the cache: 4,311 of 4,311, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,954,480, table 322,346,872, catalogue 617,831,776. The thirteen gate files in its `generated-pdfs` artifact keep 0.10.0's hashes |
  | [50470850664](https://github.com/Maviray/pdf/actions/runs/50470850664) | `eb0dfc0` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 09:28 to 10:29 UTC, with no finding. The `font` target started from its fifteen seeds and ran 1,229,267 inputs |
  | [50476608243](https://github.com/Maviray/pdf/actions/runs/50476608243) | `db8d6dd` | Build passed, on the CI record: 4,311 of 4,311, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,844,496, table 322,536,880, catalogue 617,823,136 |
  | [50476608402](https://github.com/Maviray/pdf/actions/runs/50476608402) | `db8d6dd` | Fuzz passed, on the CI record: `font`, `jpeg` and `png` each an hour, from 10:31 to 11:32 UTC, with no finding. The `font` target started from its fifteen seeds and ran 1,363,015 inputs |
