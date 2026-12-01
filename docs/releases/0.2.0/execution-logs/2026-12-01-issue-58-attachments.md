# P2.3 Attachments and PDF/A-3b: execution log

Issue [#58](https://github.com/Maviray/pdf/issues/58). Plan: [2026-12-01-issue-58-attachments.md](../plans/2026-12-01-issue-58-attachments.md).

The branch `feature/58-attachments` is cut from `develop` at `84b3eb0`, the merge of #62.

## 2026-12-01

- **Baseline:** Debug 1,359 passed and 1 skipped, with poppler first on `PATH`.
- **Planning.** A throwaway script added attachments to a conforming file. It showed that E-05's name tree makes qpdf warn, and that its MIME types are wider than veraPDF's. The plan's rulings 1 and 2 replace them.
- **Task 1, the writer's attachments** (`18faa2a`):
  - **a bug of the library, found by a test:** .NET's compressor writes no bytes for no data, so an empty attachment had a `/FlateDecode` filter over data that isn't zlib. poppler refused it. The script had missed it, because Python's `zlib` writes a proper empty stream. `PdfFileWriter` now writes an empty stream without a filter. Nothing wrote an empty stream before, so 0.1.0 doesn't have the bug;
  - **ruling:** the tests take the names from qpdf's JSON and the bytes from pdfdetach, where the plan had both from pdfdetach. It prints the halves of a surrogate pair as two characters;
  - a mutant that replaces `~` survived, and a row was added for it.
- **Task 2, the public names** (`ed29702`):
  - **ruling:** the name is checked before the callback and again after it, and is taken only then. A callback can attach a file itself, and a call that failed can be repeated.
- **Task 3, PDF/A** (`91a7766`):
  - **ruling:** the test with 300 attachments reads their names back and not their bytes, because pdfdetach takes a process for each file, 14 seconds in all.
- **Mutants:** 59 of 59 failed a test.
- **Checked once:**
  - **Nothing changes without attachments.** The deterministic invoice, plain, as 2b and as 3b, is byte for byte that of P2.2.
  - **The invoice with the prototype's 381,375-byte XML,** as 3b: veraPDF passes it on 146 rules, qpdf has nothing to say, and pdfdetach returns the XML byte for byte. Its ten pages, rendered at 100 dpi, have the same bytes as the plain invoice's. As a control, page 1 and page 2 differ. The file has 62,441 bytes.
  - **A fuzz:** 500 documents with 1,506 attachments of random names, types, descriptions, relationships, dates, sizes and compression levels. All pass veraPDF and qpdf, and every name and byte comes back. 516 calls were refused, for a name or a type.
  - **Trimming.** A console app with an attachment, published for `win-x64` with `TrimMode=full`, has no IL warnings, and its file passes qpdf and veraPDF.
- **Whole-branch review** by a fresh reviewer: ready to merge with fixes, with no critical, three important and seven minor findings.
  - It attached every character of the basic plane as a name, 62,231 of them in one file, and read them back with qpdf and PDFium. It compared 20 kinds of content in five tools, and fuzzed 400 documents. Names and bytes held up everywhere.
  - 100,000 attachments take 0.6 to 1.0 seconds.
  - 17 of its 22 mutants failed a test.
  - **Fixed** (`9e38eb7`):
    - **A PDF/A-2b file could carry an attachment.** The writer got the builder's live list, so a file that a diagnostic's handler attached while the document was written was never checked. The list is now taken once, before the checks.
    - **A PDF/A-3b attachment could have no date.** ISO 32000-2 asks for `/ModDate` in a file that is associated with the document. Its tables 44 and 45 were read in a transcription. ISO 19005-3 itself couldn't be read, and veraPDF has no rule, but at least one other checker of PDF/A does, and the `factur-x` library always writes the date. **Ruling:** PDF/A-3b refuses an attachment when neither it nor the document has a date. It changes E-04, E-05 and E-07: only a deterministic document without a creation date is affected.
    - **Nothing tested that 2b refuses a single attachment.** The test attached two.
    - **Regraded as important:** the test of names in two normalization forms that its comment promised; the place after the output intent, which is the plan's ruling 5; `/Size` of a large file; two wrong comments; and the public docs of the compression and of `Attachment`.
  - **Mutants of the fixes:** 9 of 9 failed a test, the reviewer's four among them.
  - **Deferred minors:**
    - a description with U+001B starts a language escape, and pdf.js doesn't show what is in it;
    - no test notices if the numbering of equal keys becomes quadratic.
  - **Rulings on what the reviewer set aside:**
    - compressing 500 MB takes 1,500 MB beside the caller's: P0 D-08 buffers every stream, and time and memory are linear;
    - a file near 2 GB that can't be compressed throws `IOException` at `Save`. It works without compression;
    - names are compared with the runtime's casing tables, which differ in five letters between ICU and invariant globalization, and more with the old Windows tables: E-05 says "ordinally without case";
    - MIME types with parameters are refused, and shapes like `./-` pass: the plan's ruling 2;
    - names that differ only in normalization or in invisible characters, and names with bidirectional overrides, are allowed, and `Makefile` beside `makefile` isn't: E-05;
    - half a surrogate pair in a description becomes U+FFFD, as in every text;
    - `/AF` is written without a conformance too: E-05, and readers ignore it;
    - deflate on another processor architecture: L-13, not testable here;
    - `Save` doesn't list what the callback's own calls throw, as for the other builders;
    - the wording of `Supplement` follows how e-invoices use it.
- **Spec:** E-05 takes the plan's rulings 1 to 5, the copied list and the empty stream. E-04 loses the row about names, which a check at the call replaces, and gains the one about dates. E-07 points to it.
- **Full suite** after the fixes: Release 1,546 of 1,546; Debug 1,545 passed and 1 skipped; the text tests without ICU 306 of 306. It takes about 22 seconds, where it took 14.
- **CI** on `5c78975`, [run 46613392793](https://github.com/Maviray/pdf/actions/runs/46613392793): 1,546 of 1,546 tests passed, and without ICU the text tests passed 306 of 306. The PR is [#63](https://github.com/Maviray/pdf/pull/63).
