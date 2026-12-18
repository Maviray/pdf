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
