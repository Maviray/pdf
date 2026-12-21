# P4.1 Object streams: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** with `ObjectStreams()` on, every object that isn't a stream is written into object streams of up to 100 objects, a cross-reference stream indexes the file, and every gate file written so passes qpdf and veraPDF and draws and copies out as without (NA-01's setting, OS-01, OS-02, and RG-02's checks of the gate files with object streams on). Off, every file keeps its bytes.

**Architecture:**
- **`PdfFileWriter`** gains a second way to write: with `PdfWriterOptions.ObjectStreams`, a non-stream object goes into an `ObjectStreamBuffer`, which the writer writes as a stream when it holds 100 objects, and once more at close. Each object's place is a `CrossReferenceEntry`: unwritten, at an offset, or at an index in an object stream. At close, the entries become a cross-reference stream, in place of the table and the trailer.
- **`PdfOutput.HashSoFar`** gains an overload that hashes extra bytes as well, so deterministic mode's ID covers the entries (OS-02).
- **`SettingsBuilder.ObjectStreams(bool value = true)`** sets the option for `Document`.
- **The tests:**
  - read files with object streams back through a parser of their own, `ObjectStreamFile`;
  - check the gate files through `ObjectStreamsCheck`, which compares each with its twin written without object streams, through qpdf, veraPDF, poppler and PDFium.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, veraPDF, Mustang, poppler and PDFium, as the suite already runs them.

**Spec:** [P4 object streams, colour profiles and CMYK](../specs/2026-12-21-p4-object-streams-colour-design.md):
- NA-01's setting, OS-01 and OS-02;
- RG-01, and RG-02's paragraph on every gate file with object streams on;
- the work item's row, and the risks of old readers and of renders that differ.

Work item [#215](https://github.com/Maviray/pdf/issues/215). Branch `feature/215-object-streams`, cut from `develop` at `183b487`, the merge of the spec in [#214](https://github.com/Maviray/pdf/pull/214). Worktree `scratchpad/w215`.

## Global Constraints

- **Nothing changes with the setting off** (RG-01):
  - every file is written as on `183b487`, byte for byte;
  - the fourteen gate files keep the hashes in `scratchpad/p0110/expected.txt`;
  - the allocation guard keeps its ceilings.
- **The writer's promises hold with the setting on:**
  - memory holds at most one object stream's objects (D-05, goal 2);
  - every object is written once;
  - a reserved object left unwritten throws at close, with today's message;
  - a failed write faults the writer;
  - PDF/A's limit of 8,388,607 objects counts every object, object streams and the cross-reference stream among them (E-04).
- **The same bytes on every platform,** with object streams on or off: every number in an object stream's header and a cross-reference stream's entries is an integer.
- **`PublicApi.txt`** gains exactly one line, `ObjectStreams`, and the XML docs say readers older than PDF 1.5 can't open such a file.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - clean-room: ISO 32000-1, 7.5.7 (object streams) and 7.5.8 (cross-reference streams). qpdf is used only as an outside check, run as a program;
  - a test's source stays ASCII, checked with `git diff -- tests | grep '^+' | LC_ALL=C grep -c $'[\x80-\xff]'`.

  Each task ends with one commit, `#215 <summary>`, and the records are the last commit.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w215` and `LOGDIR` to `scratchpad/p215`. A class is picked with `--filter-class <full name>`. `scratchpad/p215/gate14.sh`, made from `p201m/gate14.sh` with the worktree `w215`, compares the fourteen gate files with `p0110/expected.txt`.
- **The baseline** on `183b487`, in Release, is expected to be the suite of the 0.11.0 minors' log: 4,359 tests, 4,357 passed and 2 skipped on Windows (`FontCatalogTests.LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`), with the fourteen gate files matching. Task 1 runs it first, and the count it finds is the one later tasks compare with.
- **Mutants** are restored from a saved copy, and the file touched, before the next.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

1. **The layout of a one-object file,** which `AOneObjectFileIsLaidOutAsOs01Says` pins, with `NoCompression`, a zero `FileId` and only a root dictionary written:
   - the header, 15 bytes, as now;
   - object 2, the object stream: `<</Type /ObjStm /N 1 /First 4 /Length 9>>`, whose data is `1 0\n<<>>\n`;
   - object 3, the cross-reference stream: `<</Type /XRef /Size 4 /W [1 1 2] /Root 1 0 R /ID [<000...0> <000...0>] /Length 16>>`, whose entries are `00 00 FF FF`, `02 02 00 00`, `01 0F 00 00` and `01 xx 00 00`, where `xx` is object 3's offset;
   - `startxref`, LF, object 3's offset, LF, `%%EOF`, LF.
2. **An object stream's data:** the pairs of object number and offset, each pair and each number in it separated by one space, then LF; `/First` is that header's length. Then each object as D-02 writes it, followed by LF. An object's offset counts from `/First`.
3. **The dictionaries' keys** come in the order of ruling 1: `/Type`, `/N`, `/First`; and `/Type`, `/Size`, `/W`, `/Root`, `/Info` when given, `/ID`. The writer adds `/Length` and `/Filter` after them, as it does for every stream (D-08).
4. **Internal types,** each in its own file under `src/Maviray.Pdf/Writer/`:
   - `ObjectStreamBuffer`, the pending object stream: `int Count`, `bool IsFull` (at 100), `int Add(int objectNumber, PdfObject value)`, which serialises the value and returns its index, `PdfStream ToStream()`, and `void Clear()`. It writes into a `MemoryStream` through a `PdfOutput` of its own, so `PdfOutput.Position` gives each object's offset;
   - `CrossReferenceEntry`, a `readonly struct`: `static Unwritten`, `static AtOffset(long offset)` and `static InObjectStream(int streamNumber, int index)`, with `bool IsWritten`, `bool IsInObjectStream`, `long Offset`, `int StreamNumber` and `int Index`. `PdfFileWriter._offsets` becomes `List<CrossReferenceEntry> _entries`.
5. **`PdfOutput.HashSoFar(ReadOnlySpan<byte> more)`:** writes the buffered bytes out, as `HashSoFar()` does, adds `more` to the hash but not to the output, and returns the hash. The writer calls it once, with the raw entries, before it writes the cross-reference stream; the hash isn't read again.
6. **Close, with the setting on,** in this order: the unwritten check; the root check; the pending object stream, if it holds any object, written; the cross-reference stream's number reserved; the entries built, its own as type 1 at the current position; the ID; the stream written through `Write`, so it is compressed as any stream; then `startxref`. Every reservation goes through `Reserve`, so the object limit counts them.
7. **No PNG predictor,** and no `/Index` (OS-02). The width `a` is 1, 2, 3 or 4 bytes, or more if an offset passes 4 GiB, whichever is fewest for the largest offset or object stream number.
8. **`PdfWriterOptions.ObjectStreams`,** an `init` property, false by default. `PdfDocumentWriter` passes it on unchanged.
9. **The files checked with object streams on** are the fourteen gate files and the two PDF/A copies that the gate tests check with veraPDF: the canvas sampler's (`ItsPdfA2bCopyPassesVeraPdf`) and the image sampler's version without CMYK JPEGs. The latter two are samples too, and the only PDF/A-2b files of canvas drawings and images.
10. **How a gate file is written with object streams on:** its builder gains a last parameter, `bool objectStreams = false`:
    - `PdfDocumentWriterTests.Write` sets `PdfWriterOptions.ObjectStreams`, for the hello-world, fonts and text gates;
    - `InvoiceDocument.Create`, and each sampler's `Sampler(...)`, add `.ObjectStreams(objectStreams)` to their settings.

    A gate test's own bytes don't change, since the parameter defaults to false.
11. **Where the checks live:** each gate test class gains one test, and the canvas and image samplers' classes a second for their PDF/A copies, named as Task 3's table names them, with `WithObjectStreams` after the subject, as `TheFontSamplerWithObjectStreamsPassesItsChecks`. The image sampler's PDF/A copy is the one `WithoutItsCmykImagesItPassesVeraPdfAsPdfA2b` checks. Each test builds both files, saves the plain one as its gate test does, and hands both to `ObjectStreamsCheck.Check`. The generated file takes the new test's name, so the `generated-pdfs` artifact holds both.
12. **`ObjectStreamsCheck.Check(string plainPath, byte[] withObjectStreams, Renderer[] renderers, string? veraPdfFlavour = null, [CallerFilePath] string file = "", [CallerMemberName] string name = "")`,** in `tests/Maviray.Pdf.Tests/Validation/`, returns the saved file's path. It fails unless:
    - `Qpdf.Check` passes the file;
    - `Qpdf.CrossReference(path)` lists as uncompressed exactly the objects that `Qpdf.StreamObjects(path)` lists, and every other object as compressed, in a stream with `/Type /ObjStm` that holds at most 100 objects;
    - `VeraPdf.Check(path, flavour)` passes, when a flavour is given;
    - for each renderer, every page renders the same, pixel for pixel (`PpmImage.IsSameAs`), as the plain file's, at `Renders.Resolution`, and has the same number of pages;
    - `Poppler.ExtractText` gives the same text for both, and so does `Pdfium.Text` for each page.
13. **Two helpers join `Qpdf`:**
    - `CrossReference(string path)`, from `qpdf --show-xref`, whose lines read `n/0: uncompressed; offset = o` and `n/0: compressed; stream = s, index = i`, as qpdf 12.4.2 prints them locally;
    - `StreamObjects(string path)`, the numbers of the stream objects, from `qpdf --json=2 --json-stream-data=none --decode-level=none`, as `CheckStructure` runs it.

    Both list the cross-reference stream: with qpdf 12.4.2, a copy of the hello-world gate file written with `--object-streams=generate` lists it as uncompressed in the first and as a stream in the second.
14. **The index** gains a row for #215 alone, as 0.11.0's did for its first item; the rows of #216 to #218 come with their own work.

## Review Focus

1. **A file whose objects fill object streams exactly,** so nothing is pending at close: no empty object stream is written (Task 1: `NoEmptyObjectStreamIsWritten`).
2. **Objects written out of number order,** as page dictionaries reserved up front and written later: each is found at its stream and index (Task 1: `ObjectsWrittenOutOfNumberOrderAreFound`).
3. **A stream written while an object stream fills:** the stream keeps its offset, and the object stream is written after it (Task 1: `AStreamWrittenWhileAnObjectStreamFillsKeepsItsOffset`).
4. **A write that fails while it serialises into the object stream** faults the writer, as one at the top level does (Task 1: `AFailedWriteIntoAnObjectStreamFaultsTheWriter`).
5. **A destination that can't seek:** every offset in the entries is right (Task 1: `TheEntriesAreRightWithANonSeekableDestination`).

---

### Task 1: Object streams and the cross-reference stream in the writer

**Files:**
- Create:
  - `src/Maviray.Pdf/Writer/ObjectStreamBuffer.cs` and `CrossReferenceEntry.cs`;
  - in `tests/Maviray.Pdf.Tests/Writer/`: `PdfFileWriterObjectStreamsTests.cs`, `ObjectStreamBufferTests.cs`, `ObjectStreamFile.cs` and `CrossReferenceStreamEntry.cs`.
- Modify:
  - `src/Maviray.Pdf/Writer/PdfFileWriter.cs`, `PdfWriterOptions.cs` and `PdfOutput.cs`;
  - `tests/Maviray.Pdf.Tests/Writer/PdfOutputTests.cs`.

**Interfaces:**
- Consumes: `PdfFileWriter`'s `Reserve`, `Write` and `Close`; `PdfStream`; `PdfOutput`.
- Produces:
  - `PdfWriterOptions.ObjectStreams`;
  - `PdfOutput.HashSoFar(ReadOnlySpan<byte> more)`;
  - in the tests, `ObjectStreamFile.Parse(byte[] file)`, with `long StartXref`, `string Dictionary` (the cross-reference stream's), `int[] Widths`, `IReadOnlyList<CrossReferenceStreamEntry> Entries`, `byte[] RawEntries`, and `(string Dictionary, byte[] Data, IReadOnlyList<(int Number, int Offset)> Pairs) ObjectStream(int number)`. It inflates data whose dictionary has `/Filter /FlateDecode`. `CrossReferenceStreamEntry` is a `readonly record struct (int Type, long Field2, int Field3)`.

- [ ] **Step 0: the baseline.** `t35.sh base -c Release`, then `gate14.sh`. Expected: 4,357 of 4,359 pass, two skipped, and fourteen of fourteen gate files match. The count is ledgered.

- [ ] **Step 1: the failing tests.**
  - **`PdfOutputTests.HashingMoreBytesHashesThemAfterTheOutput`:** an output that hashes, with `abc` written: `HashSoFar("de"u8)` is the SHA-256 of `abcde`, and the destination holds `abc`.
  - **`ObjectStreamBufferTests.AClearedBufferHoldsOnlyWhatIsAddedAfterIt`,** for the spec's "memory held to one object stream": 100 dictionaries added, `ToStream()`, then `Clear()`, then one dictionary added as object 7. `Count` is 1, `Add` returned 0, and `ToStream()` has `/N 1` and data `7 0\n<<>>\n`. With `AnObjectStreamIsWrittenWhenItFills`, this shows the writer holds at most one object stream's objects.
  - **`PdfFileWriterObjectStreamsTests`,** with `ObjectStreams = true`, `NoCompression` and a zero `FileId` unless the row says otherwise, each file read back by `ObjectStreamFile`:

    | Test | It checks |
    | --- | --- |
    | `ObjectStreamsAreOffByDefault` | Default options: the file has `xref\n` and `trailer\n`, and no `/ObjStm` or `/XRef` |
    | `AOneObjectFileIsLaidOutAsOs01Says` | Ruling 1, byte for byte |
    | `AnObjectStreamHoldsAtMost100Objects` | 250 dictionaries and a root: three object streams, with `/N` 100, 100 and 51, and indices 0 to N - 1 in write order |
    | `AnObjectStreamIsWrittenWhenItFills` | `Position` is 15 after 99 dictionaries, and larger after the 100th |
    | `TheLastObjectStreamIsWrittenAtClose` | 5 dictionaries and a root: one object stream, numbered after them, before the cross-reference stream |
    | `NoEmptyObjectStreamIsWritten` | 99 dictionaries and a root: one object stream, and no other |
    | `StreamsStayAtTheTopLevel` | A stream's entry is type 1, and its offset points at `n 0 obj`; no object stream lists it |
    | `AStreamWrittenWhileAnObjectStreamFillsKeepsItsOffset` | 3 dictionaries, a stream, 3 more and a root: the stream at its offset, before the one object stream, which holds the 7 dictionaries in write order |
    | `ObjectsWrittenOutOfNumberOrderAreFound` | Objects 1 to 3 reserved, then written 3, 1, 2 as dictionaries with `/K 3`, `/K 1`, `/K 2`: entries 1, 2 and 3 have indices 1, 2 and 0, and each pair's object holds its `/K` |
    | `TheCrossReferenceStreamListsEveryObject` | `/Size` is the count; entry 0 is `0 0 65535`; its own entry is type 1 at `StartXref`; no `/Index`; no `trailer`; the file ends `startxref\n<offset>\n%%EOF\n` |
    | `TheOffsetFieldIsAsNarrowAsItCanBe` | The one-object file has `/W [1 1 2]`. With a stream of 70,000 bytes written first, `/W [1 3 2]` |
    | `TheCrossReferenceStreamNamesRootInfoAndId` | With an info dictionary, `/Root 1 0 R /Info i 0 R /ID [<k> <k>]` in that order, k the `FileId`; without, no `/Info` |
    | `ObjectStreamsAreCompressedAtTheDocumentsLevel` | With `Optimal`, both kinds of stream have `/Filter /FlateDecode`; the object stream inflates to the `NoCompression` file's data, and the cross-reference stream to entries of the same types, stream numbers and indices |
    | `TheHashedIdCoversTheBytesBeforeAndTheEntries` | With `HashedFileId`, the ID is the first 16 bytes of the SHA-256 of the file up to `StartXref` and then `RawEntries`; a second write gives the same bytes |
    | `RandomIdsStillDiffer` | Two files with no `FileId` have different IDs |
    | `ClosingWithAnUnwrittenObjectStillNamesIt` | Object 2 reserved and not written: `Close` throws today's message, `Objects 2 were reserved but never written.` |
    | `ObjectStreamsCountTowardsTheObjectLimit` | PDF/A-2b: 8,388,600 objects reserved, and the first 600 written as dictionaries, which fills six object streams; one more `Reserve` succeeds, and the next throws today's message |
    | `AFailedWriteIntoAnObjectStreamFaultsTheWriter` | As `AFailedWriteFaultsTheWriter`, with the failing dictionary going into the object stream: the next `Write` throws the faulted message |
    | `TheEntriesAreRightWithANonSeekableDestination` | Through `NonSeekableStream`: every type 1 entry points at its `n 0 obj` |
    | `QpdfReadsAFileWithObjectStreams` | 120 dictionaries, two streams and a root, with `Optimal`: `Qpdf.Check` passes, and `qpdf --show-object` shows each dictionary's `/K` |

- [ ] **Step 2: run** the three classes. Expected: the build fails, because there is no `ObjectStreams` option and no `ObjectStreamBuffer`.

- [ ] **Step 3: build** rulings 1 to 8 in the writer: the option, the two types, `HashSoFar(more)`, and `PdfFileWriter`'s second way to write and close. The class's summary and `PdfWriterOptions.HashedFileId`'s docs name the cross-reference stream too.

- [ ] **Step 4: run** the three classes, `PdfOutputTests` and `PdfFileWriterTests`. Expected: all pass. Then `dotnet build -c Release` of the solution. Expected: no warning.

- [ ] **Step 5: show the tests catch faults:**
  - An object stream holds 101. Expected: `AnObjectStreamHoldsAtMost100Objects` fails.
  - The cross-reference stream leaves out its own entry. Expected: `TheCrossReferenceStreamListsEveryObject` fails.
  - `a` is one byte wider. Expected: `TheOffsetFieldIsAsNarrowAsItCanBe` fails.
  - The hash leaves out the entries. Expected: `TheHashedIdCoversTheBytesBeforeAndTheEntries` fails.
  - The pending object stream isn't written at close. Expected: `TheLastObjectStreamIsWrittenAtClose` fails.
  - An empty object stream is written at close. Expected: `NoEmptyObjectStreamIsWritten` fails.
  - `Clear` resets the count but keeps the data. Expected: `AClearedBufferHoldsOnlyWhatIsAddedAfterIt` fails.

- [ ] **Step 6: the suite and the gates.** `t35.sh task1 -c Release`, then `gate14.sh`. Expected: the baseline's count plus the new tests pass, and fourteen of fourteen gate files match.

- [ ] **Step 7: commit** `#215 write object streams and a cross-reference stream`.

### Task 2: The setting

**Files:**
- Modify: `src/Maviray.Pdf/Fluent/SettingsBuilder.cs`, `Document.cs` and `src/Maviray.Pdf/PublicApi.txt`.
- Create: `tests/Maviray.Pdf.Tests/Fluent/ObjectStreamsSettingTests.cs`.

**Interfaces:**
- Consumes: `PdfWriterOptions.ObjectStreams` (Task 1).
- Produces: `public SettingsBuilder ObjectStreams(bool value = true)`, and `internal bool UsesObjectStreams { get; private set; }`.

- [ ] **Step 1: the failing tests,** in `ObjectStreamsSettingTests`, each with a one-page document of a heading, a paragraph and a PNG from the image tests:

  | Test | It checks |
  | --- | --- |
  | `ObjectStreamsAreOffUnlessSet` | Without the setting: `xref\n` and `trailer\n`, no `/ObjStm`; the same bytes as with `.ObjectStreams(false)`, deterministic |
  | `ObjectStreamsPackADocument` | With `.ObjectStreams()`: `Qpdf.Check` passes, and `Qpdf.CrossReference` lists every object that isn't a stream as compressed |
  | `TheLastCallWins` | `.ObjectStreams().ObjectStreams(false)` gives the plain file's bytes |
  | `ADeterministicDocumentWithObjectStreamsIsTheSameEveryTime` | Two `ToBytes` of the deterministic document give the same bytes |
  | `PdfAWithObjectStreamsPassesVeraPdf` | A theory over PDF/A-2b and PDF/A-3b: `VeraPdf.Check` passes, with `2b` or `3b`. The e-invoice gate's test in Task 3 covers PDF/A-3b with an attachment |

  `PublicApiTests` fails until the listing has `Maviray.Pdf.SettingsBuilder ObjectStreams(bool value = true)`.

- [ ] **Step 2: run** the class and `PublicApiTests`. Expected: the build fails, because `SettingsBuilder` has no `ObjectStreams`.

- [ ] **Step 3: build** `ObjectStreams`, whose XML docs say: "Packs every object that isn't a stream into compressed object streams, indexed by a cross-reference stream, which often makes the file smaller. Readers older than PDF 1.5 can't open such a file. Off unless set." `Document` passes `UsesObjectStreams` to `PdfWriterOptions.ObjectStreams`. The listing is written with `MAVIRAY_PDF_WRITE_PUBLIC_API=true`, then checked to differ by that one line.

- [ ] **Step 4: run** the class and `PublicApiTests`. Expected: all pass. Then the solution's Release build. Expected: no warning.

- [ ] **Step 5: show the tests catch faults:** `Document` leaves the option unset. Expected: `ObjectStreamsPackADocument` fails.

- [ ] **Step 6: the suite and the gates,** as Task 1's step 6.

- [ ] **Step 7: commit** `#215 add the object streams setting`.

### Task 3: Every gate file with object streams on

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Validation/ObjectStreamsCheck.cs`.
- Modify:
  - `tests/Maviray.Pdf.Tests/Validation/Qpdf.cs`;
  - `tests/Maviray.Pdf.Tests/Writer/PdfDocumentWriterTests.cs`, `HelloWorldTests.cs` and `FontsGateTests.cs`;
  - `tests/Maviray.Pdf.Tests/Text/TextGateTests.cs`;
  - `tests/Maviray.Pdf.Tests/Invoice/InvoiceDocument.cs`, `InvoiceGateTests.cs` and `EInvoiceGateTests.cs`;
  - in `tests/Maviray.Pdf.Tests/Fluent/`, the image, composition, typography, canvas, shaping, navigation, paragraph, layout and font samplers' tests.

**Interfaces:**
- Consumes: `PdfWriterOptions.ObjectStreams` (Task 1) and `SettingsBuilder.ObjectStreams` (Task 2).
- Produces: `Qpdf.CrossReference`, `Qpdf.StreamObjects` and `ObjectStreamsCheck.Check` (rulings 12 and 13), and the builders' `objectStreams` parameters (ruling 10).

- [ ] **Step 1: the helpers' tests.** In `ValidatorSelfTests`:
  - `TheObjectStreamsCheckPassesAFileWithObjectStreams`: Task 2's document, plain and with object streams, passes, with both renderers;
  - `TheObjectStreamsCheckFailsAPlainFile`: the plain file given as the one with object streams fails, naming an object that isn't in an object stream;
  - `TheObjectStreamsCheckFailsADifferentPage`: a document whose paragraph differs by a word fails, naming the page and the renderer.

- [ ] **Step 2: run** them. Expected: the build fails, because there is no `ObjectStreamsCheck`.

- [ ] **Step 3: build** rulings 12 and 13. Run the three tests. Expected: all pass.

- [ ] **Step 4: the sixteen tests,** each beside its gate test, with ruling 10's parameter, and ruling 11's name and form. The renderers are poppler and PDFium, as RG-02 asks, and the veraPDF flavour is the gate test's own. *Amended after the final review: hello world's gate test compares its file with the approved renders in PDFium alone, since poppler's Helvetica differs from machine to machine, but here both files render on one machine.*

  | Test | Renderers | veraPDF |
  | --- | --- | --- |
  | `HelloWorldWithObjectStreamsPassesEveryValidator` | poppler, PDFium | |
  | `FontsGateWithObjectStreamsPassesEveryValidator` | poppler, PDFium | |
  | `TextGateWithObjectStreamsPassesEveryCheck` | poppler, PDFium | |
  | `InvoiceGateWithObjectStreamsPassesEveryCheck` | poppler, PDFium | |
  | `EInvoiceGateWithObjectStreamsPassesEveryCheck` | poppler, PDFium | `3b`, and `Mustang.Check` with the XML |
  | `EachImageWithObjectStreamsRendersAsWithout` | poppler, PDFium | |
  | `ItsPdfA2bCopyWithObjectStreamsPassesVeraPdf`, in the image sampler's tests | poppler, PDFium | `2b` |
  | `TheCompositionSamplerWithObjectStreamsPassesItsChecks` | poppler, PDFium | |
  | `TheTypographySamplerWithObjectStreamsPassesItsChecks` | poppler, PDFium | |
  | `TheCanvasSamplerWithObjectStreamsPassesItsChecks` | poppler, PDFium | |
  | `ItsPdfA2bCopyWithObjectStreamsPassesVeraPdf`, in the canvas sampler's tests | poppler, PDFium | `2b` |
  | `TheShapingSamplerWithObjectStreamsPassesItsChecks` | poppler, PDFium | |
  | `TheNavigationSamplerWithObjectStreamsPassesItsChecks` | poppler, PDFium | `2b` |
  | `TheParagraphSamplerWithObjectStreamsPassesItsChecks` | poppler, PDFium | `2b` |
  | `TheLayoutSamplerWithObjectStreamsPassesItsChecks` | poppler, PDFium | `2b` |
  | `TheFontSamplerWithObjectStreamsPassesItsChecks` | poppler, PDFium | `2b` |

  Each also asserts that its builder, run twice, gives the same bytes.

- [ ] **Step 5: run** the sixteen tests. Expected: all pass. A difference in a render, pixel for pixel, is a finding: the risk in the spec says the log finds out why before anything is decided.

- [ ] **Step 6: show the tests catch faults:** the writer leaves the catalog at the top level. Expected: all sixteen fail, naming the catalog's object.

- [ ] **Step 7: the suite and the gates.** `t35.sh task3 -c Release`, then `gate14.sh`. Expected: all pass, and fourteen of fourteen gate files match. `scratchpad/p215/sizes.sh` lists the sixteen files' sizes beside their plain twins', and `p215/expected-os.txt` keeps their SHA-256 values for the comparison with CI.

- [ ] **Step 8: commit** `#215 check every gate file with object streams on`.

### Task 4: The records

**Files:**
- Create: `docs/releases/0.12.0/execution-logs/<date>-issue-215-object-streams.md`, dated the day the work is done.
- Modify: `docs/releases/0.12.0/README.md`.

- [ ] **Step 1: the log,** in the P3.27 log's form:
  - each task's red and green runs;
  - the mutants;
  - each ruling made while building;
  - the sixteen files' sizes, with and without object streams, and how much smaller each is;
  - the suite's count, and the gate comparison.
- [ ] **Step 2: the index.**
  - The spec's row says "Approved, 2026-12-21, in [#214](https://github.com/Maviray/pdf/pull/214), merged as `183b487`. Its CI run [50704540631](https://github.com/Maviray/pdf/actions/runs/50704540631) passed, and the run on its CI record, [50705320591](https://github.com/Maviray/pdf/actions/runs/50705320591), on `bd07cb9`, passed too." where it says "In review", from `scratchpad/p214-ci-record.md`.
  - A row for [#215](https://github.com/Maviray/pdf/issues/215), "P4.1 Object streams", says "In review", with links to this plan and its log (ruling 14).
  - The status line keeps "in progress", updated to the day of the work.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: all pass. Then commit `#215 record object streams`, with this plan.
- [ ] **Step 4: CI.** The pull request changes no parser and no fuzz harness, so only Build runs. Expected: it passes, the sixteen tests included, and the sixteen files in its `generated-pdfs` artifact have the SHA-256 values of `p215/expected-os.txt`, which `p215/ciread.sh`, made from `p201m/ciread.sh`, compares with the fourteen gate files.
