# P2.1 XMP metadata: execution log

Issue [#56](https://github.com/Maviray/pdf/issues/56). Plan: [2026-12-01-issue-56-xmp-metadata.md](../plans/2026-12-01-issue-56-xmp-metadata.md).

The branch `feature/56-xmp-metadata` is cut from `develop` at `9e49cc2`, the merge of #55.

## 2026-12-01

- **Baseline:** Debug 1,149 passed and 1 skipped. Git Bash puts xpdf's `pdftotext` 4.00 ahead of poppler, and three gate tests fail with it, so every run had poppler first on `PATH`.
- **Planning.** What was checked before the plan was written:
  - on all 65,536 UTF-16 units, `XmlWriter` refuses exactly what `XmlConvert.IsXmlChar` does;
  - its default line-break handling writes every line break as the platform's, and loses carriage returns;
  - `th-TH`, `ar-SA`, `fa-IR` and `fi-FI` change a date that is formatted with the current culture;
  - an empty title, a blank one, one with line breaks and one with markup each pass veraPDF as PDF/A-3b, in the prototype;
  - qpdf and poppler return the packet. On Windows, `pdfinfo -meta` prints each line feed as two characters.
- **Task 1, characters XML can't hold** (`7b07302`):
  - the document information is cleaned once, and everything is written from that copy;
  - **ruling:** the plan's code had real U+FFFD, U+FEFF and similar characters where escapes were meant. They are now escapes, with no other change.
- **Task 2, the packet** (`75afbc6`):
  - against a stub that returns a constant, the three culture cases passed, because a constant can't depend on the culture. The current-culture mutant fails them.
- **Task 3, the metadata stream in every file** (`a0078fb`):
  - no test changed but `WritesABlankA4Page`, which has the new objects;
  - **ruling:** `TheInfoDictionaryAndThePacketSayTheSame` compares with literal texts, where the plan called the code under test for its expectation.
- **Mutants:** 26 of 26 failed a test. Among them: the default line-break handling, the date in the current culture, each forgotten condition, the stream compressed, the packet or the Info dictionary written from uncleaned values, no `/Metadata` in the catalog.
- **Checked once:**
  - **The pages are the same.** All ten pages of the invoice, rendered at 100 dpi, have the same bytes as those of `9e49cc2`. As a control, page 1 and page 2 differ.
  - **Trimming.** A console app published for `win-x64` with `PublishTrimmed` and `TrimMode=full` has no IL warnings. Its file has the packet and passes qpdf.
  - **Size.** The invoice grows from 50,702 to 51,632 bytes. Its packet is 813 bytes.
  - **veraPDF,** as PDF/A-2b: the invoice fails exactly two rules, the missing PDF/A identification and the missing output intent. Both are P2.2's.
- **Whole-branch review** by a fresh reviewer: ready to merge, with no critical and no important finding, and six minor ones.
  - It compared the Info dictionary with the packet in 46 files, with expat (276 values) and with veraPDF's own consistency rule, and read 4,000 random texts back. The one difference is the year-1 date below. 40 of its 43 mutants failed a test.
  - It compared the invoice with the base's object by object, at four compression levels. Only the catalog and the number of the Info dictionary differ, and the metadata stream is new.
  - **Fixed** (`2500e57`), regraded as important:
    - **A title that is a whole packet** stood unescaped in the Info dictionary, so a scan of the file found six packets. The plan's Review Focus 3 promises that it finds the real one. A text that holds `<?xpacket` is now written as hex, in `PdfString.FromText`, so every text string is covered. The test was seen failing first, with six markers.
    - **The packet's `ArgumentException`** had no test, and it is the only safeguard if a later item passes a value that wasn't cleaned. The test fails with `CheckCharacters = false`.
    - **`MetadataBuilder`'s summary** said that control characters are replaced. Tabs and line breaks aren't.
  - **Deferred minors:**
    - the docs of `PdfWriterOptions` don't mention the metadata stream. P2.2 changes that file;
    - the `CreateDate` checks of `EveryDocumentCarriesItsMetadataAsXmp` are skipped on a machine without poppler;
    - `PdfDocumentWriter.Close` has both an `information` and an `info`.
  - **Rulings on what the reviewer set aside:**
    - U+007F to U+009F stay, because XML holds them;
    - an empty or blank text is written, as the Info dictionary does;
    - no `dc:subject`, `dc:format`, `xmp:ModifyDate` or `xmp:MetadataDate`: E-02 doesn't list them, and PDF/A doesn't need them;
    - language tags such as `1` pass the syntax check, as in 0.1.0, and veraPDF accepts them;
    - a text of more than 32,767 bytes fails veraPDF. P2.2 refuses it (E-04);
    - a creation date in the year 1 fails a rule of PDF/A-1b, which isn't a target. PDF/A-2b accepts it;
    - characters are replaced without a diagnostic, as E-02 says;
    - the two new test helpers have no self-test, because each use compares their output with expected text;
    - a Native AOT publish, Acrobat, Windows Explorer and exiftool weren't run. The AOT analyzers report nothing, and the e-invoice file is checked by hand in Acrobat before the release (E-10);
    - macOS wasn't run. CI covers Linux.
  - **For P2.3's plan:** write the metadata stream before the attachments. An attached PDF can carry a packet of its own, and a tool that scans the file forwards must find the document's first.
- **Spec:** marked approved. E-02 now names U+0000 to U+001F where it said "control characters", and has the rule about `<?xpacket`.
- **Full suite** after the fixes: Release 1,192 of 1,192; Debug 1,191 passed and 1 skipped; the text tests without ICU 306 of 306. The fixes leave the invoice as it was, byte for byte.
- **CI** on `842944a`, [run 46584121861](https://github.com/Maviray/pdf/actions/runs/46584121861): 1,192 of 1,192 tests passed, and without ICU the text tests passed 306 of 306. The PR is [#61](https://github.com/Maviray/pdf/pull/61).
