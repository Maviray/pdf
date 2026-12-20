# P3.26 Collections: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a face of a TrueType or OpenType collection (`.ttc`, `.otc`) registers by its index and draws as its own file would, and `FontRegistry.ReadFaces` lists a file's faces from only the parts it needs (NA-01's `faceIndex`, `ReadFaces` and `FontFaceInfo`; FC-01, FC-02).

**Architecture:**
- **`FontCollection`,** new in `src/Maviray.Pdf/Fonts/`, reads a file's header. A single font is its own face 0, and its bytes pass through untouched, so nothing changes for it (RG-01). A face of a collection is cut out into a font file of its own, which `TrueTypeFont.Load` then reads as any font.
- **`FontFaceReader`** lists the faces through `FontFileReader`, over a seekable stream. It reads only:
  - the header and each face's directory;
  - the parts of `name`, `OS/2`, `head` and `cmap` it needs.

  It works under a read budget. Its reasons come from the same code that throws them when a face is registered.
- **The tests:**
  - cut each test collection's faces, and compare them with the faces' own files;
  - check that a document from a face is the same document as from its file;
  - check a whole face with qpdf, pdffonts, pdftotext, PDFium and veraPDF.

  The fuzz target `font` lists every file's faces, then loads the first four and checks them against their listing.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; fontTools 4.68.0, locally, to make the collections; qpdf, poppler, pypdfium2 and veraPDF, as the suite already runs them; SharpFuzz and libFuzzer, through the existing harness.

**Spec:** [P3 CFF fonts, collections and system fonts](../specs/2026-12-17-p3-cff-collections-system-fonts-design.md):
- NA-01's `faceIndex`, `ReadFaces` and `FontFaceInfo`;
- FC-01 and FC-02;
- RG-01;
- the work item's row, the test fonts, and the risk of large collections.

Work item [#199](https://github.com/Maviray/pdf/issues/199). Branch `feature/199-collections`, cut from `develop` at `0b43754`, the merge of [#205](https://github.com/Maviray/pdf/pull/205). Worktree `scratchpad/w326`.

## Global Constraints

- **Nothing changes for a single font** (RG-01):
  - its bytes, how it loads, and every message stay as on `0b43754`;
  - the one refusal that goes is the collection's, with its message;
  - the thirteen gate files keep the hashes in `scratchpad/p0100/expected.txt`, and the allocation guard keeps its ceilings.
- **`PublicApi.txt`** gains NA-01's names and nothing else:
  - three `Register` overloads with `int faceIndex`;
  - three `ReadFaces`;
  - `FontFaceInfo`.

  No existing signature changes.
- **The parsers' contract** (F-02, IM-09):
  - Loading a face, and listing a file's faces, throw `InvalidDataException` or `NotSupportedException` for the file, and `ArgumentOutOfRangeException` for a face index the file doesn't have.
  - From a path, they also throw what `File` throws.
  - Listing is bounded by ruling 7's budget, and loading a face by the size of its tables (ruling 4).
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs on every public member, as the surrounding code has them;
  - clean-room: the OpenType specification's font collections and table directory, and ISO 32000-2 (9.9). fontTools, qpdf, poppler, PDFium and veraPDF are run only as outside checks, and no other library's source is read;
  - a test's source stays ASCII, checked with `git diff -- tests | grep '^+' | LC_ALL=C grep -c $'[\x80-\xff]'`. Accented text is written as `\u` escapes by a script, because the editor turns typed escapes into the characters.

  Each task ends with one commit, `#199 <summary>`, and the records are the last commit.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w326` and `LOGDIR` to `scratchpad/p199`. A class is picked with `--filter-class <full name>`. `scratchpad/p199/gate13.sh`, made from `p198m/gate13.sh` with the worktree `w326`, compares the gate files.
- **The baseline** on `0b43754`, in Release, is expected to pass every test, 4,178 as #205's last local run did, with all thirteen gate files matching. Task 1 runs it first, and the count it finds is the one later tasks compare with.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

The facts below were measured with fontTools 4.68.0, through throwaway scripts in `scratchpad/p199/s`.

1. **The test collections** (F-12):
   - **How they're made:**
     - each source opens with `TTFont(path, lazy=True, recalcTimestamp=False, recalcBBoxes=False)`, so its tables are copied, not rebuilt;
     - `TTCollection.save(path, shareTables=True)` writes them, at header version 1.0;
     - two builds gave the same bytes.

   - **The files:**

     | File | Bytes | SHA-256 | Faces at | Tables shared by both faces |
     | --- | --- | --- | --- | --- |
     | `tests/Maviray.Pdf.Tests/Fonts/DejaVu/DejaVuSans.ttc`, of `DejaVuSans.ttf` and `DejaVuSans-Bold.ttf` | 1,462,740 | `d8b79cba1fb6b372730291147d8425307e5ad7bc2a3de193778c15fef6b4f828` | 20 and 757,096 | `FFTM`, `gasp` |
     | `tests/Maviray.Pdf.Tests/Fonts/NotoSerif/NotoSerif.otc`, of `NotoSerif-Regular.otf` and `NotoSerif-Bold.otf` | 680,900 | `d3fc97fa002fcb44e35aa830680240a77e61f149709f39cb63566c4214229595` | 20 and 343,936 | `GSUB`, `cmap`, `maxp`, `post` |

   - **Each face holds its file's tables,** byte for byte, except bytes 8 to 11 of `head`, `checkSumAdjustment`, which fontTools sets per face. `FontFileAssembler` rewrites that field in every subset, so a subset of a face is the subset of its file.
   - **What each face holds:**
     - DejaVu Sans has 20 tables and DejaVu Sans Bold 19, with no `MATH`. Each of the two Noto Serif faces has 12, and `OTTO` outlines.
     - Every face has `OS/2`, with `usWidthClass` 5 and `fsType` 0.
     - Their `name` tables give:

     | Face | Family (16, else 1) | PostScript name | `usWeightClass` | Italic |
     | --- | --- | --- | --- | --- |
     | `.ttc` 0 | DejaVu Sans | DejaVuSans | 400 | no |
     | `.ttc` 1 | DejaVu Sans | DejaVuSans-Bold | 700 | no |
     | `.otc` 0 | Noto Serif | NotoSerif-Regular | 400 | no |
     | `.otc` 1 | Noto Serif | NotoSerif-Bold | 700 | no |
   - **Licences:** each collection lives beside its sources' licence, DejaVu's `LICENSE` and Noto Serif's `OFL.txt`.
   - **Fuzz seeds:** the `.ttc` is larger than the fuzz driver's 1 MiB, so only the `.otc` is a seed (ruling 11).
   - **`.gitattributes`** marks `*.ttc` binary, but not `*.otc`. It gains `*.otc binary` under "Fonts".
2. **Where it lives:**
   - in `src/Maviray.Pdf/Fonts/`, namespace `Maviray.Pdf.Fonts`: `FontFileReader`, `FontCollection` and `FontFaceReader`;
   - beside `FontRegistry`, in `src/Maviray.Pdf/Fluent/`, namespace `Maviray.Pdf`: `FontFaceInfo`;
   - the tests:
     - in `tests/Maviray.Pdf.Tests/Fonts/`: `FontCollectionTests`, `FontFaceReaderTests`, `DamagedCollectionTests`, `TestCollectionBuilder` and `RecordingStream`;
     - in `tests/Maviray.Pdf.Tests/Fluent/`: `CollectionDocumentTests`.
3. **A file's header** (`FontCollection.FaceOffsets(FontFileReader file)`, which returns `IReadOnlyList<long>`):
   - **A single font:** a file of fewer than 4 bytes, a web font, and an unknown version throw today's messages. A TrueType, `true` or `OTTO` version is a single font, whose one face starts at 0.
   - **A collection,** `ttcf`, throws `InvalidDataException`:

     | When | Message |
     | --- | --- |
     | It has fewer than 12 bytes | "The collection's header is too short: it needs 12 bytes and the file has {n}." |
     | Its version isn't `0x00010000` or `0x00020000` | "The collection's version is 0x{v:X8}; collections have versions 1.0 and 2.0." |
     | It lists no faces | "The collection has no faces." |
     | Its offsets run past the file | "The collection lists {n} faces, whose offsets need {12 + 4n} bytes; the file has {length}." |
     | A face's directory can't hold its 12-byte header, checked for every face | "Face {i}'s table directory starts at {offset}, and the file has {length} bytes." |

   - **Version 2.0's signature fields** (`ulDsigTag`, `ulDsigLength`, `ulDsigOffset`) are neither read nor checked.
   - **`TableDirectory.Read`** no longer knows collections. A `ttcf` given to it throws today's "The file isn't a TrueType or OpenType font: its version is 0x74746366.", and only an internal caller could give it one.
4. **A face's own file** (`FontCollection.FaceFile(byte[] file, int faceIndex)`, which returns `byte[]`):
   - **A single font** returns `file` itself, after the index check of ruling 5, so its bytes are never copied or changed.
   - **A face's directory** is read by `TableDirectory.ReadFace(FontFileReader file, long offset)`, new. It reads as `Read` does, with offsets from the file's start, and the same checks and messages, except:
     - its version must be TrueType, `true` or `OTTO`, else "The table directory's version is 0x{v:X8}, which isn't a TrueType or OpenType font's.";
     - it keeps each record's checksum, `ChecksumOf(string tag)`.
   - **Its tables can't add up past the file:** "Its tables add up to {sum} bytes, more than the file's {length}." *Why:* every table lies in the file, but the 65,535 records a directory can hold may each cover the whole file, and the face's file would copy each.
   - **Every message** from a face's directory, and the sum's, starts "Face {i}: ", and is an `InvalidDataException`.
   - **The file it writes:**
     - the face's sfnt version, its table count `n`, `searchRange` (16 times the largest power of 2 not above `n`), `entrySelector` (that power's log 2), and `rangeShift` (16n less `searchRange`); all three are 0 when `n` is 0;
     - then the records, in the directory's order, with the collection's checksums;
     - then each table's bytes, in that order, from 12 + 16n on, each starting on a multiple of 4, with zeros between.

     No table changes, `head`'s `checkSumAdjustment` included.
5. **Loading a face** (`TrueTypeFont.Load(ReadOnlySpan<byte> file, int faceIndex)`):
   - **How it loads:** it copies the file, as `Load` does today, then takes `FaceFile` of the copy, then reads the face as `Load` reads a font. `Load(file)` is `Load(file, 0)`.
   - **The index** is checked after the header, before the face's directory. A face index the file doesn't have throws `ArgumentOutOfRangeException`, with `paramName` `faceIndex`, the value, and:
     - "The file has {n} faces, so the face index must be from 0 to {n - 1}.";
     - "The file has 1 face, so the face index must be 0.", for a single font and for a collection of one face.
   - **`Register` reads the whole file,** as it does today, and the face's tables are copied out of it, the spec's choice left to the builder. *Cost if wrong:* while a face of a 20 MB CJK collection loads, the file, its copy and the face are held at once; the loaded face then keeps only its own tables.
6. **Listing a file's faces** (`FontFaceReader.Read(Stream file)`, which returns `IReadOnlyList<FontFaceInfo>`, from a seekable stream's start):
   - **What it reads:**
     - the header, as ruling 3 reads it, and each face's directory, as ruling 4 reads it, with the same messages;
     - then, for each face:
       - `name` whole;
       - the first 100 bytes of `OS/2`, at most;
       - the first 54 of `head`;
       - the first 4 + 8 times `numTables` of `cmap`, and 2 bytes, the format, at each subtable that `CharacterMap.Parse`'s preference reaches.

     Nothing else is read.
   - **How it parses them:** with the parsers loading uses, `NamingTable`, `Os2Table` and `HeaderTable`, and `cmap`'s search as `CharacterMap.Parse` runs it. So damage in them throws loading's message, after "Face {i}: " in a collection.
   - **The fields** (FC-02):
     - `Family`: `NamingTable.FamilyName`;
     - `PostScriptName`: `NamingTable.PostScriptName`;
     - `Weight` and `Italic`: what `Register` gives the face when it isn't given them. The expressions move into `TrueTypeFont`'s static `WeightClassOf(Os2Table? os2, ushort macStyle)`, `ItalicOf(Os2Table? os2, ushort macStyle)` and `RegisteredWeight(int weightClass)`, which its constructor, `FontRegistry.Add` and the reader all call;
     - `WidthClass`: `Os2Table` gains `WidthClass`, `usWidthClass` at offset 6. Values 1 to 9 are kept; another value, or no `OS/2`, gives 5.
   - **`NotSupportedReason`** is the first refusal `Register` would throw, in its order:
     - CFF2 outlines (`OTTO` with `CFF2` and no `CFF `);
     - a variable font (`fvar`);
     - a colour font (`COLR`, `CBDT`, `sbix`, `SVG `, in that order);
     - no Unicode `cmap`;
     - embedding that `fsType` forbids, from `OS/2`, or 0 without it.

     It has the PostScript name in front, as `Load` writes it. The texts come from the code that throws them:
     - `TrueTypeFont.RefusalOf(TableDirectory directory)`, which returns `string?`, for the first three;
     - `CharacterMap.NoUnicodeSubtable`, a constant, and its `Preference`, made internal;
     - `EmbeddingPermissions.RefusalOf(ushort fsType)`, which returns `string?`.

     The constructor, `CharacterMap.Parse` and `EmbeddingPermissions.Resolve` throw those texts, so nothing they say changes.
   - **Not read, so never a reason:** the `CFF ` table's `CharstringType` and `SyntheticBase`, which `Register` refuses (CF-01). FC-02 names what it reads, and `CFF ` isn't among them. *Cost if wrong:* such a face, which OpenType doesn't allow, is listed as usable and refused by `Register`.
7. **Listing's bounds:**
   - **The budget:** it may read four bytes for each byte of the file, and 65,536 more, and each read spends its length first. Past that, it throws `InvalidDataException`: "Listing the faces reads more than {allowance:N0} bytes from a file of {length:N0}, so its faces must repeat their parts." *Why:* a collection may point many faces at one large `name` table. A single font reads each part once, at most three times its length and 200 bytes more, so the budget never refuses one that loads.
   - **Size:** a stream longer than 2,147,483,647 bytes throws `InvalidDataException`, before any read: "The file has {length:N0} bytes, more than the 2,147,483,647 a font file can have."
   - **The three sources:**
     - **a path** opens a `FileStream`, shared for reading, with a buffer size of 0, so it reads only what the reader asks;
     - **`byte[]`** reads through a `MemoryStream` over the array, not writable, without a copy;
     - **a `Stream`** is copied from its position to its end, as `Register(Stream)` does, and isn't disposed. *Cost if wrong:* a `FileStream` passed as a stream is read whole; the path overload reads only the parts.
8. **The public names** (NA-01):
   - **`FontFaceInfo`** is built as `Diagnostic` is: an internal constructor, and get-only properties with summaries: `Index`, `Family`, `Weight`, `Italic`, `WidthClass`, `PostScriptName` and `NotSupportedReason`.
   - **`Register(string family, byte[] data, int faceIndex, FontWeight? weight = null, bool? italic = null)`,** and the same with `Stream data` and `string path`:
     - they check their arguments as the overloads without an index do, then load through ruling 5;
     - their summaries say they register "face <paramref name="faceIndex"/> of a TrueType or OpenType collection (.ttc or .otc), or of a single font, whose only face is 0";
     - their `ArgumentOutOfRangeException` docs name the face index beside the weight.
   - **The three `Register` overloads without an index:** their summaries add "or face 0 of a collection (.ttc or .otc)".
   - **`static IReadOnlyList<FontFaceInfo> ReadFaces(string path)`,** and the same with `byte[] data` and `Stream data`:
     - their docs say what FC-02 says: every face, in index order, none registered, only the parts named, and damage elsewhere found only by `Register`;
     - their exceptions are NA-01's, and, for a path, `IOException` and `UnauthorizedAccessException`, as `Register`'s are.
9. **Test helpers:**
   - **`TestCollectionBuilder`:**
     - `Face(byte[] font, int times = 1)` adds a single font's file as a face, listed `times` times, every entry pointing at its one directory;
     - `Version(uint version)` sets the header's version; `0x00010000` is the default, and `0x00020000` adds the three signature fields, as zeros;
     - `FaceCount(uint count)` writes that count in place of the faces';
     - `Build()` writes the header and the offsets, then each face's directory, then each table once, by tag and bytes, in order of first use, from 4-byte boundaries, with offsets from the file's start.
   - **`RecordingStream(byte[] data, long? length = null)`:** a seekable, read-only stream that keeps each read's offset and count in `Reads`, and reports `length` as its length when it is given.
   - **`TestFontBuilder.WidthClass(ushort value)`** sets `usWidthClass`, which is 5 now.
   - **`TestFonts`:** `DejaVuSansCollectionPath()` and `NotoSerifCollectionPath()`.
10. **The script:** `make_test_fonts.py` keeps its usage for the cut, and gains `python -I make_test_fonts.py --collections <output folder>`. It writes both collections as ruling 1 makes them, from the fonts beside it, checks fontTools 4.68.0 and each source's SHA-256, which `TestFontsTests` pins, and prints each collection's SHA-256. It exits with 1 when one isn't ruling 1's. Its docstring gives both usages.
11. **The fuzz target** (IM-09):
    - **Listing first:** `Font(data)` lists the faces with `FontRegistry.ReadFaces(data)`, and a documented exception refuses the file.
      - If the file isn't a collection, and it loads, the refusal is a finding: `InvalidOperationException`, "the listing refused the file ({message}), and it loads".
      - `internal static void CheckRefusal(byte[] file, Exception refusal)` makes that check.
    - **Then the faces:** `internal static (int Loaded, bool Accepted) ExerciseFaces(byte[] file, IReadOnlyList<FontFaceInfo> faces)` loads the first `MostFaces`, 4, of the listed faces. *Why:* a collection may list one face many times, and each face's exercise is a whole font's.
      - A face whose load throws a documented exception is refused.
      - A face that loads is checked by `internal static void CheckListing(FontFaceInfo face, TrueTypeFont font)`, then exercised by `ExerciseFont`.
      - `Font` returns whether every face it loaded was accepted, and it loaded one at least.
    - **`CheckListing`'s finding** is an `InvalidOperationException`, "the listing of face {i} {problem}", when the listing:
      - gives a reason, and the face loads;
      - gives another family, PostScript name, registered weight or style than the font.
12. **The documents' line,** written as escapes by a script: "Gr\u00FC\u00DFe aus K\u00F6ln: office affluent AVATAR 2026", in 14 points, on a PDF/A-2b A5 page with `Deterministic()`.

## Review Focus

1. **Two faces of one collection in one document,** as one family, whose faces share tables, as Noto Serif's share `GSUB`, `cmap`, `maxp` and `post`. They give the same bytes as the two files (Task 3: `TwoFacesOfOneCollectionDrawAsTheirFilesDo`).
2. **A stream not at its start,** as a font inside an archive is. `Register(Stream, faceIndex)` and `ReadFaces(Stream)` read from its position, so the collection's offsets count from there (Task 2: `AStreamIsReadFromItsPosition`).
3. **A collection given to the overloads without an index** registers face 0, where it was refused (Task 2: `TheOldOverloadsRegisterFaceZero`).
4. **A collection that mixes TrueType and CFF faces** loads each face with its own outlines (Task 1: `AMixedCollectionLoadsEachFaceWithItsOutlines`).
5. **A face listed as usable** loads with the listed names, weight and style, for every face the damage tests and the fuzz target reach (Task 4: `CheckListing`, through `EveryByteChangeKeepsTheContract`).

---

### Task 1: Cutting a face out of a collection

**Files:**
- Create:
  - `src/Maviray.Pdf/Fonts/FontFileReader.cs` and `FontCollection.cs`;
  - in `tests/Maviray.Pdf.Tests/Fonts/`: `FontCollectionTests.cs` and `TestCollectionBuilder.cs`;
  - `tests/Maviray.Pdf.Tests/Fonts/DejaVu/DejaVuSans.ttc` and `tests/Maviray.Pdf.Tests/Fonts/NotoSerif/NotoSerif.otc`, from the script.
- Modify:
  - `src/Maviray.Pdf/Fonts/TableDirectory.cs` (rulings 3 and 4) and `TrueTypeFont.cs` (ruling 5);
  - in `tests/Maviray.Pdf.Tests/Fonts/`: `TableDirectoryTests.cs`, `TrueTypeFontTests.cs`, `TestFonts.cs`, `TestFontsTests.cs` and `make_test_fonts.py`;
  - `.gitattributes`.

**Interfaces:**
- Consumes: `TableDirectory`, `TrueTypeFont`, `TestFontBuilder`, `TestCffBuilder` and `TestFonts`.
- Produces:
  - `FontFileReader(Stream stream)`, with `long Length` and `byte[] Read(long offset, int count)`;
  - `FontCollection.FaceOffsets(FontFileReader file)` and `FontCollection.FaceFile(byte[] file, int faceIndex)`;
  - `TableDirectory.ReadFace(FontFileReader file, long offset)` and `TableDirectory.ChecksumOf(string tag)`;
  - `TrueTypeFont.Load(ReadOnlySpan<byte> file, int faceIndex)`;
  - `TestCollectionBuilder`, and the two `TestFonts` paths.

- [ ] **Step 0: the baseline.** Make `p199/gate13.sh`, then `t35.sh base -c Release` and `gate13.sh`. Expected: every test passes, and thirteen of thirteen gate files match. The count is ledgered.

- [ ] **Step 1: the failing tests.** Unless a test says otherwise, the collection is `TestCollectionBuilder` of face A, `TestFontBuilder` with `Names("Face-A", "Face A", "Regular")`, and face B, `CffOutlines` of the default `TestCffBuilder` with `Names("Face-B", "Face B", "Regular")`. Their `post` and `hhea` are the same bytes, so the two faces share them.
  - **`FontCollectionTests`:**

    | Test | It checks |
    | --- | --- |
    | `ASingleFontIsItsOwnOnlyFace` | For Noto Sans Regular's bytes, `FaceOffsets` is `[0]`, and `FaceFile(bytes, 0)` returns the same array (`Assert.Same`) |
    | `EachFaceIsCutIntoAFileOfItsOwn` | `FaceFile(collection, 1)`: <br>- the version is `OTTO`; <br>- `TableDirectory.Read` gives B's tags, in B's order, and each table's bytes are B's; <br>- the records have B's checksums; <br>- `searchRange`, `entrySelector` and `rangeShift` are ruling 4's for B's count; <br>- the tables start at 12 + 16n, in record order, each on a multiple of 4, with zeros between; <br>- the file ends at the last table's end, rounded up to 4 |
    | `TheTestCollectionsFacesHoldTheirFilesTables` | Theory over `.ttc` 0 and DejaVuSans.ttf, `.ttc` 1 and DejaVuSans-Bold.ttf, `.otc` 0 and NotoSerif-Regular.otf, `.otc` 1 and NotoSerif-Bold.otf: `FaceFile` has the file's tags, and each table is the file's, except bytes 8 to 11 of `head` |
    | `AVersionTwoHeaderIsReadAsVersionOne` | With `Version(0x00020000)`, the first face is at 32, and each face's file equals the version 1.0 collection's |
    | `TheHeaderIsChecked` | Theory, each `InvalidDataException` with ruling 3's message: a `ttcf` cut to 11 bytes; version `0x00030000`; `FaceCount(0)`; `FaceCount(1000)`; face 1's offset set to the file's length less 4 |
    | `AFacesDirectoryIsCheckedAsAFontsIs` | Each in face 1's directory, with its message after "Face 1: ": <br>- its version set to `ttcf`; <br>- its table count raised past the file; <br>- a table's length past the file; <br>- a tag written twice; <br>- three records, each covering the whole file, which add up past it |
    | `TheFaceIndexIsChecked` | `ArgumentOutOfRangeException`, with `ParamName` "faceIndex" and ruling 5's text, for: <br>- index -1 and index 2 of the collection; <br>- index 1 of Noto Sans; <br>- index 1 of a collection of one face. <br>A damaged header with index 2 throws `InvalidDataException`, the header's |
    | `WebFontsAndOtherFilesKeepTheirMessages` | `wOFF`, `wOF2`, `0x12345678` and 3 bytes: today's message from `FaceOffsets` and from `TrueTypeFont.Load` |
  - **`TrueTypeFontTests`:**

    | Test | It checks |
    | --- | --- |
    | `AFaceOfACollectionLoadsAsItsFileDoes` | `Load` of the `.ttc` with index 1: PostScript name DejaVuSans-Bold, weight class 700, DejaVuSans-Bold's glyph count, and `FileData` equal to `FaceFile(ttc, 1)`. `Load` of the `.otc` with index 1: CFF outlines, NotoSerif-Bold. `Load(ttc)`: DejaVuSans |
    | `AMixedCollectionLoadsEachFaceWithItsOutlines` | The default collection: face 0 has TrueType outlines and face 1 CFF, each with its font's glyph count |
  - **`TableDirectoryTests`:** `RefusesACollection` becomes `ACollectionIsntOneFontsDirectory`: `InvalidDataException`, "The file isn't a TrueType or OpenType font: its version is 0x74746366.".
  - **`TestFontsTests.CollectionsAreTheRecordedBuild`:** the two SHA-256 values of ruling 1.

- [ ] **Step 2: run** the four classes. Expected: the build fails, because there is no `FontCollection`.

- [ ] **Step 3: build** rulings 3 to 5, `TestCollectionBuilder`, and the paths. Run `make_test_fonts.py --collections` into a scratch folder, and copy the collections in. Add the `.gitattributes` line.

- [ ] **Step 4: run** the four classes, and `FontRegistryTests`. Expected: all pass.

- [ ] **Step 5: show the tests catch faults.** Each mutant is restored by a reverse edit, and its file touched, before the next:
  - The tables aren't padded. Expected: `EachFaceIsCutIntoAFileOfItsOwn` fails.
  - `entrySelector` is the log rounded up. Expected: it fails too.
  - The sum check is gone. Expected: `AFacesDirectoryIsCheckedAsAFontsIs` fails.
  - Version 2.0 is refused. Expected: `AVersionTwoHeaderIsReadAsVersionOne` fails.
  - A single font is copied. Expected: `ASingleFontIsItsOwnOnlyFace` fails.

- [ ] **Step 6: the suite and the gates.** `t35.sh task1 -c Release`, then `gate13.sh`. Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#199 cut a face out of a collection`.

### Task 2: Registering a face and listing a file's faces

**Files:**
- Create:
  - `src/Maviray.Pdf/Fonts/FontFaceReader.cs` and `src/Maviray.Pdf/Fluent/FontFaceInfo.cs`;
  - in `tests/Maviray.Pdf.Tests/Fonts/`: `FontFaceReaderTests.cs` and `RecordingStream.cs`.
- Modify:
  - `src/Maviray.Pdf/Fluent/FontRegistry.cs` (ruling 8);
  - in `src/Maviray.Pdf/Fonts/`: `TrueTypeFont.cs`, `CharacterMap.cs`, `EmbeddingPermissions.cs` and `Os2Table.cs` (ruling 6);
  - `src/Maviray.Pdf/PublicApi.txt`, rewritten by `MAVIRAY_PDF_WRITE_PUBLIC_API=true`, and its diff read;
  - in `tests/Maviray.Pdf.Tests/`: `Fluent/FontRegistryTests.cs` and `Fonts/TestFontBuilder.cs`.

**Interfaces:**
- Consumes: Task 1's `FontFileReader`, `FontCollection`, `TableDirectory.ReadFace`, `TrueTypeFont.Load(file, faceIndex)` and `TestCollectionBuilder`.
- Produces:
  - `FontFaceReader.Read(Stream file)`;
  - NA-01's `Register` overloads, `ReadFaces` and `FontFaceInfo`;
  - `TrueTypeFont.RefusalOf`, `WeightClassOf`, `ItalicOf` and `RegisteredWeight`;
  - `CharacterMap.Preference` and `NoUnicodeSubtable`;
  - `EmbeddingPermissions.RefusalOf`;
  - `Os2Table.WidthClass`;
  - `RecordingStream`.

- [ ] **Step 1: the failing tests.**
  - **`FontRegistryTests`:**

    | Test | It checks |
    | --- | --- |
    | `EachFaceOfACollectionRegisters` | Theory over bytes, a stream and a path, for each collection. `Register("F", source, 0)` and `Register("F", source, 1)`, then `Match("F", 400, false)` and `Match("F", 700, false)` give face 0's and face 1's PostScript names, neither substituted |
    | `TheOldOverloadsRegisterFaceZero` | `Register("F", ttcPath)` matches DejaVuSans at 400, as index 0 does |
    | `TheFaceIndexIsCheckedAtTheCall` | Theory over the three sources: index -1 and 2 of the `.ttc`, and 1 of DejaVuSans.ttf. Each throws `ArgumentOutOfRangeException` with `ParamName` "faceIndex" and ruling 5's text, and the registry has no family |
    | `AStreamIsReadFromItsPosition` | A stream of 7 bytes, then the `.otc`, at position 7. `Register("F", stream, 1)` matches NotoSerif-Bold. The same stream, at 7 again, gives `ReadFaces` two faces, and neither call disposes it |
    | `ReadFacesListsEachFace` | Theory over the three sources. The `.ttc` gives (0, "DejaVu Sans", `Normal`, false, 5, "DejaVuSans", null) and (1, "DejaVu Sans", `Bold`, false, 5, "DejaVuSans-Bold", null). The `.otc` gives the same with "Noto Serif", NotoSerif-Regular and NotoSerif-Bold. DejaVuSans.ttf gives one face, index 0 |
    | `ReadFacesChecksItsArguments` | A null path, data or stream throws `ArgumentNullException`; "" `ArgumentException`; a missing path `FileNotFoundException` |
    | `ReadFacesRefusesWhatIsntAFont` | `wOFF`: `NotSupportedException`, today's message. `0x12345678`: `InvalidDataException`. A `ttcf` of no faces: "The collection has no faces." |
  - **`FontFaceReaderTests`,** through `FontFaceReader.Read` over a `MemoryStream` unless a test says otherwise:

    | Test | It checks |
    | --- | --- |
    | `EachFieldIsTheFontsOwn` | Theory over `TestFontBuilder` variants. Each face's family, PostScript name, weight and style equal what the font loads with, and the registry matches the face, unsubstituted, at that weight and style. The variants and their fields: <br>- `Os2(4, 300, 0x01)`: 300, italic; <br>- weight class 0: 400; <br>- weight class 1,001: 400; <br>- `Without("OS/2")` and `MacStyle(0x0003)`: 700, italic, width 5; <br>- `WidthClass(3)`: 3; <br>- `WidthClass(0)`: 5; <br>- `WidthClass(10)`: 5; <br>- `Names(null, null, null)`: a null family and PostScript name |
    | `EachReasonIsTheMessageRegisterThrows` | Theory: <br>- `Table("fvar", ...)`; <br>- `COLR`, `CBDT`, `sbix` and `SVG `, each; <br>- `fvar` and `COLR` together; <br>- `OTTO` with `CFF2` and no `CFF `; <br>- a `cmap` of only a (1, 0) format 6 subtable; <br>- `FsType(0x0200)`; <br>- `FsType(0x0002)`. <br>Each reason equals the message of `Register`'s `NotSupportedException`. In a collection after a usable face, face 0's reason is null and face 1's the same |
    | `ReadFacesReadsOnlyItsParts` | Theory over both collections, through a `RecordingStream`: every byte read lies in ruling 6's parts, and less than a twentieth of the file is read. The path overload gives the same faces |
    | `AFileOfMoreThanTwoGigabytesIsRefused` | A `RecordingStream` of the `.otc`'s first 12 bytes, claiming 2,147,483,648: ruling 7's message, and no read |
    | `RepeatedFacesRunOutOfTheBudget` | `Face(default font, times: 5000)`: ruling 7's budget message |
    | `DamageInAPartItReadsNamesTheFace` | Face 1 with an `OS/2` of version 4 and 80 bytes: "Face 1: The 'OS/2' table is version 4, which needs 96 bytes, and it has 80." The same font alone: the message without "Face 1: " |

- [ ] **Step 2: run** the two classes. Expected: the build fails, because there is no `FontRegistry.ReadFaces`.

- [ ] **Step 3: build** rulings 6 to 8, `WidthClass`, `RecordingStream`, and the API listing.

- [ ] **Step 4: run** the two classes, `PublicApiTests`, `TrueTypeFontTests`, `CharacterMapTests` and `EmbeddingPermissionsTests`. Expected: all pass.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - `WidthClass` is read at offset 4. Expected: `EachFieldIsTheFontsOwn` fails.
  - Colour is checked before `fvar`. Expected: `EachReasonIsTheMessageRegisterThrows` fails for `fvar` and `COLR`.
  - `cmap` is read whole. Expected: `ReadFacesReadsOnlyItsParts` fails.
  - The budget is gone. Expected: `RepeatedFacesRunOutOfTheBudget` fails.
  - The overloads with an index load face 0. Expected: `EachFaceOfACollectionRegisters` fails.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#199 register a face of a collection and list a file's faces`.

### Task 3: Documents from collections, checked by outside tools

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Fluent/CollectionDocumentTests.cs`.

**Interfaces:**
- Consumes: Tasks 1 and 2; `Qpdf.FontFiles`, `Poppler`, `Pdfium`, `VeraPdf` and `TestCollectionBuilder`.

- [ ] **Step 1: the tests,** each a document of ruling 12's line:

  | Test | It checks |
  | --- | --- |
  | `AFaceDrawsAsItsOwnFileDoes` | Theory over the four faces of ruling 1's table: the document from the face, registered by path and index, equals, byte for byte, the document from its file |
  | `TwoFacesOfOneCollectionDrawAsTheirFilesDo` | Theory over both collections: a family of faces 0 and 1, and the line in regular and in bold, give the same bytes as the family of the two files |
  | `AWholeFaceEmbedsItsOwnFile` | A collection of DejaVuSans.ttf, and DejaVuSans-Bold.ttf with `fsType` set to `0x0100` in a copy. Face 1, registered from bytes: <br>- `Qpdf.FontFiles` gives one `FontFile2`, whose data is `FaceFile(collection, 1)`, which `TableDirectory.Read` reads with the Bold's 19 tags; <br>- pdffonts lists one font, `CID TrueType`, embedded, not subset, Unicode-mapped, named DejaVuSans-Bold; <br>- pdftotext and PDFium give the line; <br>- veraPDF passes it as 2b |
  | `FacesFromCollectionsPassVeraPdf` | The line from face 1 of each collection on one page: veraPDF passes it as 2b, and pdffonts lists `CID TrueType` and `CID Type 0C`, each embedded, subset and Unicode-mapped |

- [ ] **Step 2: run** the class. Expected: all pass. *Why no product code:* the tests are the outside checks of what Tasks 1 and 2 built. Step 3's mutants show each can fail.

- [ ] **Step 3: show the tests catch faults,** as in Task 1:
  - A face's file leaves out the tables it shares with an earlier face. Expected: both document tests fail for the `.otc`'s face 1, whose `GSUB` is shared.
  - A whole face's `FontFile2` holds the collection. Expected: `AWholeFaceEmbedsItsOwnFile` fails.

- [ ] **Step 4: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 5: commit** `#199 check documents from collections with outside tools`.

### Task 4: Fuzzing and damage

**Files:**
- Create:
  - `tests/Maviray.Pdf.Tests/Fonts/DamagedCollectionTests.cs`;
  - in `tests/Maviray.Pdf.Tests/Fuzz/Corpus/font/`: `seed-collection` and `seed-noto-serif.otc`, written by `FuzzCorpusTests` with its write variable.
- Modify:
  - `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`, ruling 11, with its XML docs;
  - in `tests/Maviray.Pdf.Tests/Fuzz/`: `FuzzTargetsTests.cs` and `FuzzCorpusTests.cs`;
  - `docs/qa/guides/fuzzing.md`:
    - the font target's contract gains ruling 11;
    - the seeds gain the two collections, and say why the `.ttc` isn't one;
    - the status is the day of the work.

**Interfaces:**
- Consumes: Tasks 1 and 2.
- Produces:
  - `FuzzTargets.ExerciseFaces`, `CheckListing`, `CheckRefusal` and `MostFaces`;
  - `DamagedCollectionTests.Collection`: `TestCollectionBuilder` of `DamagedFontTests.FontOf("format 4")` and `FontOf("cff name-keyed")`, at version 1.0.

- [ ] **Step 1: the failing tests.**
  - **`FuzzTargetsTests`:**

    | Test | It checks |
    | --- | --- |
    | `TheFontTargetLoadsEachFaceOfACollection` | `ExerciseFaces` of the `.otc` gives (2, true), and `Run("font", otc)` is true |
    | `OnlyTheFirstFourFacesAreLoaded` | `Face(default font, times: 6)`: `Loaded` is 4 |
    | `AListingThatDisagreesWithItsFaceIsAFinding` | `CheckListing` of the `.ttc`'s face 0 listing with face 1's font throws `InvalidOperationException`, starting "the listing of face 0" |
    | `ARefusalOfAFontThatLoadsIsAFinding` | `CheckRefusal` of Noto Sans Regular's bytes with an `InvalidDataException` throws `InvalidOperationException`, starting "the listing refused the file". With the `.ttc`, which is a collection, it returns |
  - **`DamagedCollectionTests`:**

    | Test | It checks |
    | --- | --- |
    | `EveryTruncationThrowsInvalidData` | Every length below the last table's end: `ReadFaces` throws `InvalidDataException`, and `Run("font")` returns false. From that end on, `Run` returns true |
    | `EveryByteChangeKeepsTheContract` | Each byte set to 0x00, 0x7F, 0x80 and 0xFF: `Run("font")` throws nothing. Escapes are collected and reported as `DamagedFontTests` reports them |
  - **`FuzzCorpusTests`'s seeds** gain `seed-collection`, `DamagedCollectionTests.Collection`, and `seed-noto-serif.otc`.

- [ ] **Step 2: run** `FuzzTargetsTests` and `DamagedCollectionTests`. Expected: the build fails, because there is no `ExerciseFaces`.

- [ ] **Step 3: build** ruling 11, write the seeds, and update the guide.

- [ ] **Step 4: run** `FuzzTargetsTests`, `FuzzCorpusTests`, `DamagedCollectionTests` and `DamagedFontTests`. Expected: all pass.

- [ ] **Step 5: show the tests catch faults,** as in Task 1:
  - `CheckListing` compares nothing. Expected: `AListingThatDisagreesWithItsFaceIsAFinding` fails.
  - `MostFaces` is ignored. Expected: `OnlyTheFirstFourFacesAreLoaded` fails.
  - `FaceOffsets` doesn't check that a face's directory fits. Expected: the damage tests report an escape.

- [ ] **Step 6: the suite and the gates.** Expected: every test passes, and thirteen of thirteen gate files match.

- [ ] **Step 7: commit** `#199 fuzz collections`.

### Task 5: The records

**Files:**
- Create: `docs/releases/0.11.0/execution-logs/<date>-issue-199-collections.md`, dated the day the work is done.
- Modify:
  - `docs/releases/0.11.0/README.md`;
  - `docs/releases/0.11.0/execution-logs/2026-12-17-issue-198-embedding-cff-fonts.md`.

- [ ] **Step 1: the log,** in the P3.25 log's form:
  - each task's red and green runs;
  - the mutants;
  - each ruling made while building;
  - how many bytes `ReadFaces` read of each collection;
  - the suite's count, and the gate comparison.
- [ ] **Step 2: carry #205's records.**
  - The #198 log's table for #205 gains the two rows of `scratchpad/p205-ci-record.md`, Build [50262991841](https://github.com/Maviray/pdf/actions/runs/50262991841) and Fuzz [50262991812](https://github.com/Maviray/pdf/actions/runs/50262991812), on `f6ff935`.
  - The index's #198 row says "The review's minors merged, 2026-12-18, in [#205](https://github.com/Maviray/pdf/pull/205) as `0b43754`." where it says they are in review.
  - A row for [#199](https://github.com/Maviray/pdf/issues/199), "P3.26 Collections", says "In review", with links to this plan and its log.
  - The status line keeps "in progress", updated to the day of the work.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: all pass. Then commit `#199 record collections`, with this plan.
- [ ] **Step 4: the fuzz run.** The pull request changes `src/Maviray.Pdf/Fonts/**` and the fuzz harness, so the fuzz workflow runs each target for an hour. Expected: the `font` target passes, which the work item's "done when" asks for. Its run goes in the CI record with the build's.
