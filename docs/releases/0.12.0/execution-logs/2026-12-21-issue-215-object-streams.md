# #215 P4.1 Object streams: execution log

Issue [#215](https://github.com/Maviray/pdf/issues/215). Plan: [2026-12-21-issue-215-object-streams.md](../plans/2026-12-21-issue-215-object-streams.md).

- **Approval:** the maintainer approved the plan on 2026-12-21 ("yes").
- **The branch:** `feature/215-object-streams`, cut from `develop` at `183b487`, the merge of [#214](https://github.com/Maviray/pdf/pull/214).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `183b487`, in Release: 4,359 tests, 4,357 passed and 2 skipped on Windows, `FontCatalogTests`' `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The fourteen gate files match 0.11.0's hashes.

## 2026-12-21

- **Task 1, object streams and the cross-reference stream** (`97c5a30`):
  - **Red:** the build failed, because there is no `PdfWriterOptions.ObjectStreams`, `ObjectStreamBuffer` or `PdfOutput.HashSoFar(ReadOnlySpan<byte>)`.
  - **What was built:**
    - `PdfWriterOptions.ObjectStreams`, off by default;
    - `CrossReferenceEntry`, each object's place: unwritten, at an offset, or at an index in an object stream;
    - `ObjectStreamBuffer`, the pending object stream: it serialises each object into memory as it comes, holds at most 100, and gives the stream, with `/Type /ObjStm`, `/N` and `/First`;
    - `PdfFileWriter`: with the option on, an object that isn't a stream goes into the buffer, which is written as a stream when it holds 100 objects, and once more at close if it holds any. Streams are written at the top level, as before. At close, a cross-reference stream takes the place of the table and the trailer. It lists every object, itself included, with `/W [1 n 2]`, where `n` is as narrow as the largest offset allows, and names `/Size`, `/Root`, `/Info` and `/ID`;
    - `PdfOutput.HashSoFar(ReadOnlySpan<byte>)`, so a hashed file ID covers the bytes written before the cross-reference stream and its entries.
  - **Green:** `PdfFileWriterObjectStreamsTests`' 20 tests, `ObjectStreamBufferTests`, `PdfOutputTests` and `PdfFileWriterTests`: 58 of 58. The first green run failed `QpdfReadsAFileWithObjectStreams` alone: the test's page had no `/Resources`, and qpdf warned of it. The page gained an empty one.
  - **The plan's Review Focus,** each with its test: a file whose objects fill object streams exactly (`NoEmptyObjectStreamIsWritten`); objects written out of number order (`ObjectsWrittenOutOfNumberOrderAreFound`); a stream written while an object stream fills (`AStreamWrittenWhileAnObjectStreamFillsKeepsItsOffset`); a write that fails inside the object stream (`AFailedWriteIntoAnObjectStreamFaultsTheWriter`); and a destination that can't seek (`TheEntriesAreRightWithANonSeekableDestination`).
  - **The mutants,** each restored from a copy and touched before the next:

    | Mutant | Failed |
    | --- | --- |
    | An object stream holds 101 objects | `AnObjectStreamHoldsAtMost100Objects`, and 2 more |
    | The cross-reference stream leaves out its own entry | `TheCrossReferenceStreamListsEveryObject`, and 3 more |
    | The offset field is a byte wider | `TheOffsetFieldIsAsNarrowAsItCanBe`, and 2 more |
    | The hashed ID leaves out the entries | `TheHashedIdCoversTheBytesBeforeAndTheEntries` |
    | The pending object stream isn't written at close | `TheLastObjectStreamIsWrittenAtClose`, and 10 more |
    | An empty object stream is written at close | `NoEmptyObjectStreamIsWritten` |
    | `Clear` keeps the buffer's data | `AClearedBufferHoldsOnlyWhatIsAddedAfterIt`, and 1 more |
  - **Rulings:**
    - **`CrossReferenceEntry` keeps its state in one `long`:** -1 is unwritten, 0 and above an offset, and below -1 an object stream's number and an index. Each object costs 8 bytes, as the `List<long>` of offsets did, so neither the object-limit tests nor the allocation guard grow. Cost if wrong: only the memory per object.
    - **An object in the pending object stream is recorded with the stream number 0** until the stream is written and numbered. OS-01 reserves the stream's number when it is written, and the entries must count the object as written for `Close`'s check of unwritten objects. Cost if wrong: an entry with stream 0 could reach the file only if writing the object stream failed, which faults the writer.
    - **`ObjectStreamsCountTowardsTheObjectLimit` reserves 600 objects to keep, then 8,388,000 more,** rather than holding 8,388,600 references: the same count, in a fraction of the memory. Cost if wrong: none.
  - **The suite:** 4,381 in Release, 4,379 passed and 2 skipped. The solution builds with no warning, and the fourteen gate files keep their hashes.

- **Task 2, the setting** (`c9e03d3`):
  - **Red:** the build failed, because `SettingsBuilder` has no `ObjectStreams`.
  - **What was built:** `SettingsBuilder.ObjectStreams(bool value = true)`, which `Document` passes to `PdfWriterOptions.ObjectStreams`. Its docs say: "Packs every object that isn't a stream into object streams, compressed at the document's level and indexed by a cross-reference stream, which often makes the file smaller. Readers older than PDF 1.5 can't open such a file. Off unless set." The API listing gains that one method, and nothing else.
  - **Green:** `ObjectStreamsSettingTests` and `PublicApiTests`, 10 of 10. A document with the setting passes veraPDF as PDF/A-2b and as PDF/A-3b, and a deterministic one is the same every time.
  - **The mutant:** `Document` leaves the option unset. `ObjectStreamsPackADocument` and `ADeterministicDocumentWithObjectStreamsIsTheSameEveryTime` failed.
  - **Rulings:**
    - **`ObjectStreamsPackADocument` reads the file with Task 1's test parser,** which checks that every object at the top level is a stream and every other one is in an object stream, not with `Qpdf.CrossReference`, which Task 3 adds. qpdf still checks the file. Cost if wrong: none; Task 3 gives qpdf's view for every gate file.
    - **The docs say the object streams are "compressed at the document's level",** not just "compressed": with `Compression(CompressionLevel.NoCompression)`, they are written unfiltered (OS-02). Cost if wrong: none.
  - **The suite:** 4,387 in Release, 4,385 passed and 2 skipped. The fourteen gate files keep their hashes.

- **Task 3, every gate file with object streams on** (`d3a31bf`):
  - **Red:** the build failed, because there is no `ObjectStreamsCheck`. The check had been drafted outside the worktree while Task 2's suite ran. It stayed out for the red run, and was copied in after.
  - **What was built:**
    - `Qpdf.CrossReference`, from `qpdf --show-xref`, and `Qpdf.StreamObjects`, the objects qpdf's JSON lists as streams;
    - `ObjectStreamsCheck.Check`, which saves the file and fails unless qpdf checks it; every object at the top level is a stream; there is at least one object stream, each of at most 100 objects, with `/Type /ObjStm`; veraPDF passes it, where its plain file is PDF/A; and it has its plain file's page count, renders each page pixel-equal to the plain file's in each renderer it is given, and gives poppler and PDFium the plain file's text;
    - three self-tests in `ValidatorSelfTests`: the check passes a file with object streams; it fails a plain file, naming an object at the top level that isn't a stream; and it fails a file whose page has one word changed, naming page 1 in poppler and in PDFium;
    - a last parameter, `bool objectStreams = false`, for each gate file's builder, and sixteen tests: one for each of the fourteen gate files, and one more for each of the canvas and image samplers' PDF/A-2b copies. Each saves its plain file as `<test>-without.pdf`, beside the file with object streams, so the `generated-pdfs` artifact holds both.
  - **Green:** `ValidatorSelfTests`, 22 of 22, and the tests named `*WithObjectStreams*`, 21 of 21: the sixteen, the self-test, `QpdfReadsAFileWithObjectStreams` and three of `ObjectStreamsSettingTests`. Every page rendered pixel-equal in poppler and PDFium. Seven of the plain files, compared with their gate files, were byte-equal to them. The first green run of the self-tests failed: PDFium couldn't write a render whose path reached 260 characters (the first ruling below).
  - **The mutant:** the catalog stays at the top level. All sixteen tests and `TheObjectStreamsCheckPassesAFileWithObjectStreams` failed, each naming the catalog's object.
  - **Rulings:**
    - **The check renders, and reads the text, from copies in a short temporary folder.** Beside the generated files, a PDFium render's path reached 260 characters, and the typography sampler's would reach 267, which Windows refuses. Cost if wrong: the renders of these files aren't left beside them, and none is approved from them.
    - **Each new test saves its plain file as `<test>-without.pdf`,** instead of reusing its gate test's file, so each test stands alone and only the gate tests write the gate files. Cost if wrong: the artifact holds sixteen more files.
    - **Hello world's builder moved from its test into `Write(bool objectStreams = false)`,** with its body unchanged, so both tests build the same document. The gate file keeps its hash. Cost if wrong: none.
  - **The sizes,** in bytes:

    | Test | Without | With | Smaller by |
    | --- | ---: | ---: | ---: |
    | `CanvasSamplerTests.ItsPdfA2bCopyWithObjectStreamsPassesVeraPdf` | 14,530 | 13,643 | 6.1% |
    | `CanvasSamplerTests.TheCanvasSamplerWithObjectStreamsPassesItsChecks` | 11,764 | 11,008 | 6.4% |
    | `CompositionSamplerTests.TheCompositionSamplerWithObjectStreamsPassesItsChecks` | 19,143 | 17,522 | 8.5% |
    | `EInvoiceGateTests.EInvoiceGateWithObjectStreamsPassesEveryCheck` | 69,843 | 65,877 | 5.7% |
    | `FontSamplerTests.TheFontSamplerWithObjectStreamsPassesItsChecks` | 43,376 | 38,995 | 10.1% |
    | `FontsGateTests.FontsGateWithObjectStreamsPassesEveryValidator` | 49,576 | 46,762 | 5.7% |
    | `HelloWorldTests.HelloWorldWithObjectStreamsPassesEveryValidator` | 1,331 | 1,228 | 7.7% |
    | `ImageSamplerTests.EachImageWithObjectStreamsRendersAsWithout` | 29,802 | 27,642 | 7.2% |
    | `ImageSamplerTests.ItsPdfA2bCopyWithObjectStreamsPassesVeraPdf` | 31,181 | 28,966 | 7.1% |
    | `InvoiceGateTests.InvoiceGateWithObjectStreamsPassesEveryCheck` | 57,005 | 53,325 | 6.5% |
    | `LayoutSamplerTests.TheLayoutSamplerWithObjectStreamsPassesItsChecks` | 110,991 | 105,946 | 4.5% |
    | `NavigationSamplerTests.TheNavigationSamplerWithObjectStreamsPassesItsChecks` | 50,808 | 32,160 | 36.7% |
    | `ParagraphSamplerTests.TheParagraphSamplerWithObjectStreamsPassesItsChecks` | 33,573 | 31,531 | 6.1% |
    | `ShapingSamplerTests.TheShapingSamplerWithObjectStreamsPassesItsChecks` | 18,290 | 16,934 | 7.4% |
    | `TextGateTests.TextGateWithObjectStreamsPassesEveryCheck` | 27,685 | 25,813 | 6.8% |
    | `TypographySamplerTests.TheTypographySamplerWithObjectStreamsPassesItsChecks` | 39,497 | 35,858 | 9.2% |

    The navigation sampler's file shrinks most: 158 of its objects are in object streams, and 22 at the top level, against 62 and 29 in the layout sampler's.
  - **The suite:** 4,406 in Release, 4,404 passed and 2 skipped: the baseline's 4,359, and 47 new cases. The solution builds with no warning, and the fourteen gate files keep their hashes.

- **Task 4, the records:** this log; and the release index, whose spec row says #214 merged, with the run on its CI record, and which gains a row for #215.
