# P2.3 Attachments and PDF/A-3b: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `DocumentBuilder.Attachment` attaches files to any document, and to a PDF/A-3b one (E-05, E-01's attachment names). veraPDF accepts the file, and pdfdetach returns every attachment's bytes.

**Architecture:**
- **The writer** gets `PdfWriterOptions.Attachments`, a list of `PdfAttachment`. `AttachmentWriter` writes each one's two objects and gives the catalog its `/Names` and `/AF`.
- **The fluent API** records each call as a `PdfAttachment`, with its arguments checked and its content copied at the call. `AttachmentRules` holds the checks of names and MIME types.
- **`ConformanceRules`** refuses an attachment in PDF/A-2b, and a description PDF/A can't hold.

**Tech Stack:** .NET 10, C#, xUnit v3; qpdf, poppler (`pdfdetach`), veraPDF 1.28.2.

**Spec:** [P2 E-invoices](../specs/2026-11-30-p2-e-invoices-design.md), decisions E-05, E-07, E-01's attachment names and the attachment rows of E-04. Work item [#58](https://github.com/Maviray/pdf/issues/58). Branch `feature/58-attachments`, cut from `develop` at `84b3eb0`.

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member.
- The embedded bytes are the caller's, every one of them, at every compression level.
- A document without attachments is written byte for byte as before, in deterministic mode.
- The same document and settings give the same bytes in deterministic mode, on every platform and under every culture.
- A wrong argument throws `ArgumentException` (or `ArgumentNullException`, `ArgumentOutOfRangeException`) at the call, naming the parameter.
- Each task ends with one commit, subject `#58 <summary>`. The records are the last commit.

## What was tried first

A throwaway script added attachments to a conforming file and asked veraPDF, qpdf and pdfdetach.

- **The spec's name tree fails qpdf.** E-05 sorts it by the bytes of its keys, with the names as keys. ISO 32000 asks for that, but qpdf compares the decoded text, and warns "keys are not sorted" as soon as an ASCII name stands beside one that isn't. Keys in ASCII have one order in both. Readers show `/UF`, so the names stay right.
- **A MIME type of RFC 9110 fails veraPDF.** Of the characters it allows, only letters, digits and `. + - _` pass rule 6.8-1. Every other one fails it.
- **A MIME type of 128 bytes fails 6.1.13-4,** and a description of 32,768 bytes fails 6.1.13-3. 127 and 32,767 pass.
- **veraPDF sees what is missing:** no `/AFRelationship` fails 6.8-3, no `/AF` 6.8-4, no `/Subtype` 6.8-1.
- **These pass:** every relationship, an empty file, 300 files, no modification date, an empty description, a name of 255 characters outside ASCII, an emoji, and an uncompressed PDF inside the PDF.

## Rulings made while planning

The first four change the spec. Task 4 writes them into it.

1. **The tree's keys are ASCII** (replaces E-05's). A name in printable ASCII is its own key. Any other name's key is its `/F`. A key that is taken gets `-2`, `-3` and so on at its end, ASCII names first, then in the order of the calls. So `factur-x.xml` is always its own key, and tools that look it up find it.
2. **A MIME type is two names joined by a slash, each of ASCII letters, digits and `. + - _`, 127 characters in all** (replaces E-05's, and E-04's check of names). It is checked at the call in every document. PDF names end at 127 bytes anyway, and every MIME type in use fits.
3. **A name with half a surrogate pair is refused** (new). Two such names could become the same text in the file.
4. **The content is copied at the call** (new). A caller that reads several files into one buffer would otherwise attach the last one several times.
5. **The objects come after the metadata and the output intent** (E-05 says after the fonts and before the catalog). An attached PDF can carry an XMP packet of its own, and a tool that scans the file from the start must find the document's first (the review of P2.1).
6. **`/F` has one `_` for each character outside printable ASCII,** a character being a Unicode code point. `/Desc` is written when it is set, also when it is empty.
7. **An attachment's date without one of its own is the document's creation date,** also the one `Save` takes from the clock.
8. **What an `AttachmentBuilder` does after its callback has returned has no effect.**

## Review Focus

1. **One buffer used for several attachments,** or changed after the call: each attachment holds the bytes it was given.
2. **Names outside ASCII,** emoji, spaces, brackets and parentheses, and two names with the same `/F`: each comes back exactly, qpdf has no warning, and no key occurs twice.
3. **Content that looks like PDF** (a whole PDF, `endstream`, `%%EOF`, line endings, every byte value), uncompressed: it comes back byte for byte, the document's own packet is the first in the file, and the file passes.
4. **The same attachments saved twice, from several threads, in deterministic mode and under another culture:** the same bytes.
5. **PDF/A-2b, and no conformance:** 2b refuses any attachment before anything is written, and without a conformance nothing is refused that its arguments allowed.

---

### Task 1: The writer's attachments

**Files:**
- Create: `src/Maviray.Pdf/Fluent/AttachmentRelationship.cs`, `src/Maviray.Pdf/Writer/PdfAttachment.cs`, `src/Maviray.Pdf/Writer/AttachmentWriter.cs`
- Modify: `src/Maviray.Pdf/Writer/PdfWriterOptions.cs`, `PdfDocumentWriter.cs`; `src/Maviray.Pdf/PublicApi.txt`
- Create: `tests/Maviray.Pdf.Tests/Validation/EmbeddedFile.cs`; modify `Validation/Poppler.cs`
- Test: `tests/Maviray.Pdf.Tests/Writer/AttachmentWriterTests.cs`

**Interfaces, produced:**
- `public enum AttachmentRelationship { Unspecified, Source, Data, Alternative, Supplement }`, from 0, with XML docs that say what each means (ISO 32000-2, 7.11.3): no relation known; the file the document was made from; the data behind its content; another form of the content; an addition to it.
- `internal sealed record PdfAttachment(string FileName, ReadOnlyMemory<byte> Content, string MimeType, string? Description, AttachmentRelationship Relationship, DateTimeOffset? ModificationDate)`.
- `PdfWriterOptions.Attachments`, `IReadOnlyList<PdfAttachment>`, empty unless set.
- `internal static class AttachmentWriter` with `public static void Write(PdfFileWriter file, IReadOnlyList<PdfAttachment> attachments, DateTimeOffset? creationDate, PdfDictionary catalog)`. With none it does nothing. It writes the file stream, then the file specification, of each in order, and sets `/Names` and `/AF` on the catalog, in that order.
- Tests: `internal sealed record EmbeddedFile(string Name, byte[] Content)`, and `Poppler.EmbeddedFiles(string path)`, returning them in the tree's order: the names from `pdfdetach -enc UTF-8 -list`, and each one's bytes from `pdfdetach -save <n> -o <file>` beside the PDF. It fails on a nonzero exit code or a diagnostic.

- [ ] **Step 1: the failing tests.** A blank A4 page, no compression, a fixed ID.

```csharp
[Fact]
public void OneAttachment()
{
    var file = PdfFileStructure.Parse(Write(new PdfAttachment(
        "a.txt", "hello"u8.ToArray(), "text/plain", "Ein Text", AttachmentRelationship.Supplement, Date)));

    Assert.Equal(
        "4 0 obj\n<</Type /EmbeddedFile /Subtype /text#2Fplain /Params <</Size 5 /ModDate (D:20261124090000+01'00')>> /Length 5>>\n"
        + "stream\nhello\nendstream\nendobj\n",
        file.ObjectText(4));
    Assert.Equal(
        "5 0 obj\n<</Type /Filespec /F (a.txt) /UF (a.txt) /Desc (Ein Text) /AFRelationship /Supplement /EF <</F 4 0 R /UF 4 0 R>>>>\nendobj\n",
        file.ObjectText(5));
    Assert.Equal(
        "6 0 obj\n<</Type /Catalog /Pages 1 0 R /Metadata 3 0 R /Names <</EmbeddedFiles <</Names [(a.txt) 5 0 R]>>>> /AF [5 0 R]>>\nendobj\n",
        file.ObjectText(6));
}
```

  - `WithoutAttachmentsNothingIsWritten`: no `/Names`, no `/AF`, no `/EmbeddedFile`.
  - `EachRelationshipHasItsName`: the five.
  - `ADescriptionIsWrittenWhenItIsSet`: none, empty (`/Desc ()`), and one with a `é` and one with `<?xpacket`, both in hex.
  - `TheDateIsItsOwnOrTheDocumentsOrNone`: own date; none but a creation date; neither, where `/Params` is `<</Size 5>>`.
  - `AfLinksThemInTheOrderOfTheCallsAndTheTreeIsSorted`: `z.txt`, then `a.txt`: `/Names [(a.txt) 7 0 R (z.txt) 5 0 R]` and `/AF [5 0 R 7 0 R]`.
  - `KeysAreAscii`, a theory over the names and the expected keys in tree order: `ä.txt` alone gives `_.txt`; `ä.txt, ö.txt` give `_.txt` and `_.txt-2`; `ä.txt, _.txt` give `_.txt` for the second and `_.txt-2` for the first; an emoji gives one `_`; `_.txt-2, ä.txt, _.txt` give `_.txt`, `_.txt-2` and `_.txt-3`.
  - `NamesAreWrittenExactly`: for `Ağrı – Счёт.pdf`, an emoji, and ` a (1) [b] {c} #%.txt `, `/UF` is `PdfString.FromText` of it.
  - `TheMetadataComesBeforeThem`, conforming and not: the content is the bytes of a whole PDF of ours, uncompressed, and `MetadataTests.Packet` finds the outer file's.
  - `PopplerAndQpdfReadThem`, at every compression level: six files: an XML; `Ağrı – Счёт.pdf`; an emoji's; an empty one; 256 bytes of every value, ending in `\r\nendstream\nendobj\n%%EOF\r`; a whole PDF. `Qpdf.Check` passes, and `Poppler.EmbeddedFiles` gives the six names and contents, compared as sets.
- [ ] **Step 2:** the class. Expected: the build fails, then, on stubs, the assertions do.
- [ ] **Step 3: implement.** `Close` calls `AttachmentWriter.Write` between the output intent and `/Lang`, and gets the blank line the P2.2 review missed. The relationship's name comes from a `switch`.
- [ ] **Step 4:** the API listing, the suite. Commit `#58 write attachments and their name tree`.

### Task 2: The public names

**Files:**
- Create: `src/Maviray.Pdf/Fluent/AttachmentBuilder.cs`, `src/Maviray.Pdf/Fluent/AttachmentRules.cs`
- Modify: `src/Maviray.Pdf/Fluent/DocumentBuilder.cs`, `Document.cs`; `src/Maviray.Pdf/PublicApi.txt`
- Test: `tests/Maviray.Pdf.Tests/Fluent/AttachmentTests.cs`

**Interfaces:**
- Consumes: `PdfAttachment`, `PdfWriterOptions.Attachments`, `Poppler.EmbeddedFiles`.
- Produces:
  - `DocumentBuilder.Attachment(string fileName, byte[] content)` and `Attachment(string fileName, byte[] content, Action<AttachmentBuilder> configure)`, both returning the builder.
  - `public sealed class AttachmentBuilder`, with an internal constructor, and `MimeType(string mimeType)`, `Description(string description)`, `Relationship(AttachmentRelationship relationship)`, `ModificationDate(DateTimeOffset date)`, each returning it. Without calls: `application/octet-stream`, no description, `Unspecified`, no date.
  - `internal static class AttachmentRules` with `bool IsFileName(string)` and `bool IsMimeType(string)`.
  - `DocumentBuilder.Attachments`, `internal List<PdfAttachment>`.

**Messages:**
- `'a/b.txt' isn't a file name: an attachment's is 1 to 255 characters, without / \ : * ? " < > |, control characters or half a surrogate pair, and isn't '.' or '..'.`
- `The document already has an attachment named 'A.TXT'. Names are compared without case.`
- `'text' isn't a MIME type: write two names joined by a slash, such as text/xml, of letters, digits and . + - _, with at most 127 characters in all.`

- [ ] **Step 1: the failing tests.**
  - `FileNames`, a theory of name and whether it is allowed. Allowed: `a`, `a.txt`, 255 letters, `.htaccess`, `...`, `a.`, ` `, `Ağrı – Счёт.pdf`, an emoji, `a (1) [b].txt`. Refused, each with `ArgumentException` naming `fileName`: the empty name, 256 letters, `.`, `..`, each of the nine characters, U+0000, U+001F, U+007F, U+0085, and each half of a pair.
  - `ADuplicateNameThrows`: `a.txt` twice, and `A.TXT` after it. Under `tr-TR` `I.txt` and `i.txt` are the same name, and `I.txt` and `ı.txt` aren't. Both overloads.
  - `MimeTypes`, allowed: `text/xml`, `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`, `image/svg+xml`, `a/b_c-d.e+f`, and one of 127 characters. Refused, naming `mimeType`: the empty text, `text`, `/xml`, `text/`, `text/xml/a`, `text/xml; charset=utf-8`, `text /xml`, `text/ä`, each of `!#$%&'*^` and the backquote, `|` and `~`, and one of 128 characters.
  - `NullArgumentsThrow`: each parameter of each call. `AnUndefinedRelationshipThrows`.
  - `TheDefaults`: an attachment without `configure` is `/application#2Foctet-stream`, `/Unspecified`, without `/Desc`.
  - `EverythingIsWritten`: the four calls.
  - `TheDateIsTheDocumentsUnlessSet`: with a creation date; deterministic without one, no `/ModDate`; not deterministic, the one of `/CreationDate`.
  - `TheContentIsCopied`: one buffer, two attachments, changed between and after the calls in the callback.
  - `ACallAfterTheCallbackHasNoEffect`.
  - `SavesAreIdentical`: twice, under `th-TH`, and 16 at once from several threads, in deterministic mode.
  - `AnAttachmentOf20MegabytesComesBack`: pseudo-random bytes from a fixed seed.
  - `ADocumentWithoutAttachmentsIsUnchanged`: no `/Names`.
- [ ] **Step 2:** the class. Expected: the build fails, then, on stubs, the assertions do.
- [ ] **Step 3: implement.** Names are compared with `StringComparer.OrdinalIgnoreCase`. The content is copied before `configure` runs. `Document.Generate` passes the list to the options.
- [ ] **Step 4:** the API listing rewritten and read through: the enum, one class with four methods, two methods. Mutants, each failing a test: no copy; `StringComparer.Ordinal`; the current culture's comparer; each limit off by one; the description or the date not passed; the control characters' check left out; the surrogates' check left out. The suite. Commit `#58 add attachments to the fluent API`.

### Task 3: PDF/A

**Files:**
- Modify: `src/Maviray.Pdf/Fluent/ConformanceRules.cs`, `Document.cs`, `SettingsBuilder.cs` (docs), `PdfConformance.cs` (docs)
- Test: `tests/Maviray.Pdf.Tests/Fluent/ConformanceTests.cs`, `ConformanceVeraPdfTests.cs`, `Validation/ValidatorSelfTests.cs`

**Interfaces:**
- Consumes: `DocumentBuilder.Attachments`, `VeraPdf.Check`, `Poppler.EmbeddedFiles`.
- Produces: `ConformanceRules.Check(PdfConformance conformance, IReadOnlyList<PageSet> sets, PdfDocumentInfo info, string? language, IReadOnlyList<PdfAttachment> attachments)`. The attachments are checked last.

**Messages:**
- `PDF/A-2b doesn't allow the attachment 'a.xml'. Make the document PDF/A-3b, or leave the attachment out.`
- `The description of the attachment 'a.xml' is 32768 bytes long as a PDF string, and PDF/A allows 32,767.`

- [ ] **Step 1: the failing tests.**
  - `ConformanceTests.AnAttachmentInPdfA2bThrows`: the full message for the first attachment, nothing written. `PdfA3b` and `None` save.
  - `ConformanceTests.ADescriptionLongerThanAPdfStringThrows`, in 3b: 32,768 letters, and 16,383 of which one is `é`; the second attachment's. 32,767 is allowed, and `None` refuses nothing.
  - `ValidatorSelfTests.VeraPdfRejectsAMissingRelationship`: `/AFRelationship` to `/AFRelationshix` in a conforming file: the failed rules are exactly `6.8-3`. `VeraPdfRejectsAFileThatIsntAssociated`: `/AF [` to `/AX [`, exactly `6.8-4`. `VeraPdfRejectsAMissingMimeType`: the stream's `/Subtype` to `/Subtypx`, exactly `6.8-1`.
  - `ConformanceVeraPdfTests`, each with `VeraPdf.Check` as 3b and `Qpdf.Check`:
    - `AttachmentsPass`: an XML with everything set and a PDF of ours with a name outside ASCII; `Poppler.EmbeddedFiles` gives both names and contents;
    - `UncompressedAttachmentsPass`: the same with `NoCompression`, and a third of every byte value;
    - `AwkwardAttachmentsPass`: an empty file, a name of 255 `ğ`, an emoji's, two names with the same `/F`, every relationship, a description of 32,767 bytes, a MIME type of 127 characters, deterministic without a date;
    - `ManyAttachmentsPass`: 300.
- [ ] **Step 2:** red, implement, green. The docs of `SettingsBuilder.Conformance` name the two refusals.
- [ ] **Step 3: mutants,** each failing a test: 2b not refused; 3b refused; only the first attachment's description checked; one byte more; the attachments not passed to the rules; `/AF` left out; the stream's `/Subtype` left out.
- [ ] **Step 4:** the suite in Debug, in Release with every validator required, and without ICU. Commit `#58 check attachments in PDF/A`.
- [ ] **Step 5: checked once, for the log.**
  - **Nothing changes without attachments:** the deterministic invoice of `84b3eb0` and the branch's are byte for byte the same, plain and as 2b and 3b.
  - **The invoice with the prototype's 381 KB EN 16931 XML attached,** as 3b: veraPDF passes it, `pdfdetach` returns the bytes, and its ten pages render to the same bytes as before, with a control that differs.
  - **A fuzz:** 500 documents with random names, MIME types, descriptions, sizes, relationships and compression levels, each either refused at the call or accepted by veraPDF, `qpdf --check` and `pdfdetach`.
  - **Trimming,** as P2.2, with an attachment.

### Task 4: Records

**Files:**
- Create: `docs/releases/0.2.0/execution-logs/<date>-issue-58-attachments.md`
- Modify: `docs/releases/0.2.0/README.md`, `docs/releases/0.2.0/specs/2026-11-30-p2-e-invoices-design.md`

- [ ] **The spec:** E-05 takes rulings 1 to 5. E-04 loses its row about names, which a check at the call replaces, and P2.3's row loses it too.
- [ ] **The index:** #57 merged in [#62](https://github.com/Maviray/pdf/pull/62); #58 in review, with its plan and log.
- [ ] **The log:** each task's commit, what differed from this plan and why, the mutants, the one-off checks, and the review.
- [ ] Commit `#58 add the P2.3 plan and execution log`. Then the pull request into `develop`, and its CI run.
