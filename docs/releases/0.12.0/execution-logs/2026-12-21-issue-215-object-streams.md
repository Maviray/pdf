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
  - **Green:** `ValidatorSelfTests`, 22 of 22, and the tests named `*WithObjectStreams*`, 21 of 21: the sixteen, the self-test, `QpdfReadsAFileWithObjectStreams` and three of `ObjectStreamsSettingTests`. Every page rendered pixel-equal, in poppler and PDFium, and hello world's in PDFium alone, as the plan's table had it (fixed after the final review, below). Seven of the plain files, compared with their gate files, were byte-equal to them. The first green run of the self-tests failed: PDFium couldn't write a render whose path reached 260 characters (the first ruling below).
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

    The navigation sampler's file shrinks most: 136 of its objects are in object streams, and 22 at the top level, against 33 and 29 in the layout sampler's.
  - **The suite:** 4,406 in Release, 4,404 passed and 2 skipped: the baseline's 4,359, and 47 new cases. The solution builds with no warning, and the fourteen gate files keep their hashes.

- **Task 4, the records:** this log; and the release index, whose spec row says #214 merged, with the run on its CI record, and which gains a row for #215.

- **The final review,** by one fresh reviewer on the whole branch, `183b487..0a02d62`. It read the diff against ISO 32000-1's sections on object streams and cross-reference streams, and ran `PdfFileWriterObjectStreamsTests` and `ObjectStreamBufferTests` with two probes of its own, 23 of 23. In the first, the catalog is the 100th object that isn't a stream, so it fills its object stream exactly: qpdf passes the file, which has one object stream. The second is a PDF/A-2b document of 300 pages written with `ObjectStreams()`, which qpdf and veraPDF pass. The allocation guard stayed within its ceilings: invoice 1,226,160 bytes, catalogue 617,815,032. Each of the sixteen plain files is byte-equal to its gate file. Its verdict: ready to merge, with one fix.
  - **Critical:** none.
  - **Important, fixed:** hello world's check with object streams rendered in PDFium alone, as the plan's table had it from the gate test, where RG-02 asks for poppler and PDFium. The gate test compares its file with the approved renders in PDFium alone, since poppler's Helvetica differs from machine to machine, but here both files render on one machine. The test now gives both renderers, and the plan's table says so.
    - **Red:** with a mutant that adds "!" to the greeting in the file with object streams, the check's failure named "page 1, Pdfium" alone.
    - **Green:** under the same mutant, it names "page 1, Poppler; page 1, Pdfium". Without the mutant, `HelloWorldTests` passes, 2 of 2.
    - **Corrected in this log, with it:** Task 3's sentence on the renders, and the navigation and layout samplers' counts of objects in object streams, which had counted the objects at the top level too.
    - **The suite after the fix:** 4,406 in Release, 4,404 passed and 2 skipped, and the solution builds with no warning. The fourteen gate files keep their hashes, and the sixteen files with object streams theirs.
  - **Rulings on what the reviewer set aside:**
    - **That the sixteen files have the same SHA-256 on Windows and Linux** is for CI to show: `expected-os.txt` keeps their hashes for the comparison with its artifact.
    - **The viewer check of the e-invoice with object streams** is P4.4's gate.
    - **Linearization, hybrid cross-reference files, a PNG predictor for the cross-reference stream, and object streams on by default** are outside the spec.
    - **The cross-reference stream's entries are held in memory at close,** 3 or more bytes an object, where the table was written out as it went. It is the order of the 8 bytes an object `_entries` already holds (D-05), and the allocation guard, which writes with the setting off, stays within its ceilings.
    - **The entries' length is a `checked` product,** which would overflow only at about 300 million objects; it throws rather than write a wrong file.
    - **The cross-reference stream's number reaching PDF/A's object limit at close** has no test of its own, which would need about 8.4 million writes. It is reserved through `Reserve()`, as each object stream's number is, and `ObjectStreamsCountTowardsTheObjectLimit` covers that path.
    - **A failed write into an object stream faults the writer,** although the file's bytes are intact, as the plan asks: the writer can't know what the failed object left in the buffer.
    - **`ObjectStreamsCheck` deletes its renders,** so a failed comparison leaves no images; both files stay in the `generated-pdfs` artifact, to render again.
    - **The index names #219 before it exists;** the number is checked again just before the pull request is opened.
    - **The index gains #215's row alone,** as the plan's ruling 14 has it, and as 0.11.0's first item did.
  - **Minors, for the maintainer:**
    1. **Six new tests split a doc comment from its method.** In the canvas, composition, navigation, paragraph, shaping and typography samplers' tests, the new test sits between `Sampler`'s `<summary>` and `Sampler`, so the summary documents the test, with `<paramref>`s to parameters it doesn't have. The test project doesn't generate docs, so no warning shows it. The plan put each test beside its gate test; in those classes and in `FontsGateTests` and `TextGateTests`, they sit among the helpers at the end.
    2. **`ObjectStreams`' docs say "compressed at the document's level",** the spec's words, where a reference to `Compression` would tell a user what that is; and `Compression`'s summary, "the content, the fonts and the attachments", doesn't say it now covers object streams and the cross-reference stream too.
    3. **`PdfFileWriter`'s `<exception>` docs don't say that, with object streams on, `Write` can throw PDF/A's object-limit `InvalidOperationException`** when the object it adds fills an object stream, nor that `Close` can when it numbers the last object stream or the cross-reference stream. Both fault the writer.
    4. **`CrossReferenceEntry.Offset` returns the packed value whatever the state,** a negative number for an unwritten object or one in an object stream. Every caller checks `IsInObjectStream` first; a remark or a `Debug.Assert` would show misuse.

- **CI** on pull request [#219](https://github.com/Maviray/pdf/pull/219). It changes nothing under the parsers, the fuzz harness or its corpus, so Fuzz doesn't run and Build is the only check:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [50778733698](https://github.com/Maviray/pdf/actions/runs/50778733698) | `6d5c711` | Build passed, restoring veraPDF and Mustang from the cache: 4,432 of 4,432, none skipped, so `ANamedPipeDoesntHoldUpTheSearch` and `LinksToFilesAreRead` ran and passed; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,226,128 bytes, report 141,847,208, table 322,279,624, catalogue 617,827,144. The fourteen gate files in its `generated-pdfs` artifact keep 0.11.0's hashes, and the sixteen files with object streams have the SHA-256 values they have on Windows (RG-02) |
  | [50779974177](https://github.com/Maviray/pdf/actions/runs/50779974177) | `783d013` | Build passed, on the CI record: 4,432 of 4,432, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,226,128 bytes, report 141,815,848, table 322,258,824, catalogue 617,832,080 |

- **The review's minors, fixed** at the maintainer's request ("merged. lets fix minors"), after [#219](https://github.com/Maviray/pdf/pull/219) merged as `53ef146`, on `feature/215-review-minors`, cut from that merge. The baseline is #219's: the tree of `53ef146` is that of `783d013`, which differs from the tree the fix's suite ran on, `6d5c711`'s, only in this log, and there the suite gave 4,406 in Release, 2 skipped.
  - **`CrossReferenceEntry`'s accessors** (minor 4, `9bd3506`). `Offset` throws `InvalidOperationException`, "The object isn't written at the top level, so it has no offset.", for an entry that is unwritten or in an object stream. `StreamNumber` and `Index` throw "The object isn't in an object stream." for one that isn't. Each returned a value read from the packed state.
    - **Red:** `AnUnwrittenEntryHasNoOffset`, `AnEntryInAnObjectStreamHasNoOffset`, `AnUnwrittenEntryHasNoStreamOrIndex` and `AnEntryAtAnOffsetHasNoStreamOrIndex` failed: no exception was thrown. `AnEntryAtAnOffsetGivesItsOffset` and `AnEntryInAnObjectStreamGivesItsStreamAndIndex` passed before and after: they pin what the accessors give.
    - **Green:** the entry's tests and the writer's, `CrossReferenceEntryTests`, `PdfFileWriterObjectStreamsTests`, `PdfFileWriterTests` and `ObjectStreamBufferTests`, 51 of 51.
    - **The mutants:** a guard on `Offset` that lets an unwritten entry through failed `AnUnwrittenEntryHasNoOffset` alone, and a guard on the other two that lets an entry at an offset through failed `AnEntryAtAnOffsetHasNoStreamOrIndex` alone. The file was restored from a copy each time.
    - **Ruling:** the accessors throw, where the review offered a remark or a `Debug.Assert`. The suite runs in Release, where an assertion doesn't run, so only a throw can be tested. `StreamNumber` and `Index` get the same guard, since they had the same fault. Cost if wrong: one comparison for each object as the file closes.
  - **The object limit in `PdfFileWriter`'s docs** (minor 3, `30c1058`). With object streams on, in a file that conforms to PDF/A, both `Write` overloads throw when no number is left for the object stream the object fills, and `Close` when none is left for the last object stream or the cross-reference stream; a later reservation, write or close then throws too. Their `<exception>` docs now say so.
    - **The test** `AWriteThatFillsAnObjectStreamPastTheObjectLimitThrows` reserves every number PDF/A allows, then writes 100 objects. The 100th throws the limit's message, and `Close` then throws that the file is incomplete. It passed before and after, as the change is to the docs.
    - **The mutant,** an object stream numbered without `Reserve()`, failed it alone. `ObjectStreamsCountTowardsTheObjectLimit` passed, since such a number is counted all the same, so the new test covers a path no other test did.
    - **`Close`'s case has no test,** as the final review's rulings have it: every reserved object must be written first, about 8.4 million writes.
  - **The settings' docs** (minor 2, `bc053e2`). `ObjectStreams` says the object streams and the cross-reference stream are compressed as `Compression` sets, where it said "at the document's level", and `Compression` that it covers them too, with each a `<see cref>` to the other. The solution builds with no warning, and the XML docs resolve both references.
  - **The tests' places** (minor 1, `0329054`). Each test with object streams now follows the gate test it mirrors, so in the six samplers' tests the review named, `Sampler`'s summary is again just above `Sampler`. The tests in `FontsGateTests` and `TextGateTests`, which sat among the helpers, move the same way. The script that moved them checked that each file keeps its lines, only in a new order. The hello world, image, invoice and e-invoice tests already sat beside their gate tests, and stay.
    - **Ruling:** the font and layout samplers' tests move too, though the review didn't name them: they sat among the helpers in the same way. Cost if wrong: none, as the tests run as before.
  - **The suite:** 4,413 in Release, 4,411 passed and the same 2 skipped on Windows, with no warnings: the baseline's 4,406 and 7 new cases. The solution builds with no warnings. The fourteen gate files keep 0.11.0's hashes, and the sixteen files with object streams theirs.

- **CI** on pull request [#220](https://github.com/Maviray/pdf/pull/220). It changes nothing under the parsers, the fuzz harness or its corpus, so Fuzz doesn't run and Build is the only check:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [50856744278](https://github.com/Maviray/pdf/actions/runs/50856744278) | `480dc4e` | Build passed, restoring veraPDF and Mustang from the cache: 4,439 of 4,439, none skipped; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,226,128 bytes, report 141,812,216, table 322,424,648, catalogue 617,827,792. The fourteen gate files in its `generated-pdfs` artifact keep 0.11.0's hashes, and the sixteen files with object streams theirs |
  | [50858616888](https://github.com/Maviray/pdf/actions/runs/50858616888) | `5146a52` | Build passed, on the CI record: 4,439 of 4,439, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,226,128 bytes, report 141,780,808, table 322,272,056, catalogue 617,827,256 |
