# P2.4 E-invoices: execution log

Issue [#59](https://github.com/Maviray/pdf/issues/59). Plan: [2026-12-01-issue-59-e-invoices.md](../plans/2026-12-01-issue-59-e-invoices.md).

The branch `feature/59-e-invoices` is cut from `develop` at `abedeb0`, the merge of #63.

## 2026-12-01

- **Baseline:** Debug 1,545 passed and 1 skipped, with poppler first on `PATH`.
- **Planning.** Throwaway scripts tried XML and metadata in Mustang, veraPDF and factur-x. The plan's rulings 1 to 4 change E-06 because of them.
- **Task 1, the profile from the XML** (`733587f`):
  - **ruling:** an XML with an element inside the guideline is refused, whatever its text adds up to;
  - **ruling:** a byte over 127 under US-ASCII is refused, because .NET reads it as a question mark. The text of an XML error is cut after 200 characters as well;
  - a mutant that didn't check the encoding survived, because .NET knows no other encodings by itself. A test now registers them.
- **Task 2, the metadata** (`484c34d`):
  - **ruling:** the Factur-X part is a class of its own, `FacturXMetadata`, where the plan had it in `XmpPacket`, which it would have made too long.
- **Task 3, Mustang** (`070fc98`): as planned. Both Java validators are installed by one composite action, so their pins are in one place.
- **Task 4, `EInvoice`** (`f7d73d6`, `27d8d5c`):
  - **ruling:** the profile is read from the copy that is attached. An array that another thread changes meanwhile can't make the file contradict its XML;
  - **a leniency of .NET, found by a fuzz against expat:** its reader takes any version that starts with `1.0`, such as `1.0x`, and other readers don't. **Ruling:** any version but exactly `1.0` is refused;
  - a mutant that called any attachment the e-invoice survived, and a row was added for it.
- **Mutants:** 58 of 62 failed a test. The other four change nothing that can be seen.
- **Checked once:**
  - **Nothing changes without an e-invoice.** The deterministic invoice, plain, as 2b and as 3b, is byte for byte that of P2.3.
  - **The driving invoice with the prototype's 381,375-byte XML:** veraPDF passes it as 3b on 146 rules, Mustang calls all three parts valid and names the profile EN 16931, qpdf has nothing to say, and pdfdetach returns the XML byte for byte. Its ten pages, rendered at 100 dpi, have the same bytes as the plain invoice's. As a control, two different pages differ. The file has 64,471 bytes.
  - **factur-x 7.10** reads the file name, the level and the metadata of all five profiles. Its schema accepts four of them. Its schema for EXTENDED has a path too long for Windows here and wasn't loaded; Mustang validated that one.
  - **Trimming.** A console app with an e-invoice, published for `win-x64` with `TrimMode=full`, has no IL warnings, and its file passes qpdf, veraPDF and Mustang. Repeated after the fixes.
- **What the validators don't see,** found while testing: Mustang's exit code is 0 when only the PDF's part is invalid. It doesn't notice a level that is wrong but exists, nor the relationship.
- **Whole-branch review** by a fresh reviewer: ready to merge with fixes, with no critical, three important and nine minor findings.
  - It compared the reader with expat, lxml and Java's parser on about 88,700 XMLs, checked 111 PDFs with Mustang, veraPDF and factur-x, and tried 31 hostile XMLs of up to 100 MB, none of which took over 500 ms. It compared 56 PDFs of both versions: 55 are identical, and the other is overwritten by the rows of its own test.
  - It ran the composite action with a stubbed download: a wrong checksum or a failed download stops it.
  - 30 of its 37 mutants failed a test, and two of the other seven change nothing that can be seen.
  - **Fixed** (`3602a4e`), each with a test that failed first:
    - **XML that ends in the middle of a character was accepted.** .NET drops such a character without an error. Every other reader refuses the XML, and Mustang the file.
    - **A guideline in pieces was read as one.** From an EN 16931 identifier with a comment and the rest of EXTENDED's behind it, the file said EXTENDED, factur-x read EN 16931, and Mustang neither. **Ruling:** the guideline is one text or one CDATA section. The plan wanted comments and processing instructions read everywhere, and they still are outside the identifier.
    - **An attachment named `zugferd-invoice.xml`, `xrechnung.xml` or `order-x.xml` was taken for the invoice** by Mustang. It called a file valid whose XML it hadn't read. **Ruling:** beside an e-invoice these names are refused as `factur-x.xml` is. A supplier who adds an XRechnung copy must give it another name.
    - **Regraded as important:** an element with the prefix `xmlns`, which only .NET allows; an inner exception that held all of the XML's text, which loggers write out; a useless message for UTF-8 that declares `utf-16`, which is what an `XmlSerializer` with a `StringWriter` gives; the "billion laughs" row, whose first entity had the wrong name; five behaviors without a test; and the public docs of `EInvoice`, `Attachment` and `PdfConformance.None`.
  - **Mutants of the fixes:** 49 of 49 failed a test, one of them after a row was added. The reviewer's five are among them.
  - **The comparison again, on the fixed reader:** 80,000 new mutations, and the reviewer's XMLs, 168,741 in all. It accepts 13,810, and expat and Java's parser read the same profile from each of them. lxml refuses some of them for a namespace that isn't a valid URI, or for `xml:id`. Nine XMLs that expat reads are refused, all on purpose: UTF-16, US-ASCII with a byte-order mark, an invalid `xml:space`, and a name with `µ`, which XML doesn't allow.
  - **Deferred minors:**
    - `ConformanceRules` compares the attachment with the first one, where "the document has an e-invoice" would be enough;
    - a message that is cut after 200 characters can end in half a surrogate pair.
  - **For P2.5:** `Mustang.Check` doesn't look at the profile that Mustang read. Three of the reviewer's files passed it while Mustang had read another file. The gate should compare it with the XML's.
  - **Rulings on what the reviewer set aside:**
    - a namespace that isn't a valid URI, and an invalid `xml:id`: lxml alone refuses them, and the XML is well-formed. factur-x can't read such a file;
    - 100,000 nested elements and texts over 10 MB: libxml2 refuses them by default, and the plan wants them read;
    - a byte-order mark of UTF-8 with a declaration of ISO-8859-1: checked again, and all four parsers read the same characters;
    - UTF-8 that declares ISO-8859-1: well-formed everywhere, and wrong letters are the caller's;
    - windows-1252, ISO-8859-15 and other names of the three encodings, such as `latin1`, are refused: the plan's ruling 3, and the message says what to do;
    - an invalid `xml:space`, and US-ASCII with a byte-order mark, are refused: nobody writes them;
    - XRECHNUNG, EXTENDED-CTC-FR and ZUGFeRD 2.0: the spec's non-goals;
    - PDF/A-2b with an e-invoice and no page set gets the page set's message first: it is refused before anything is written all the same;
    - `factur-x.xml` with a blank or a dot behind it, and look-alikes: Mustang reads the right one, and E-05 allows the names;
    - line breaks and control characters of the XML in messages: as in the other messages that quote the caller;
    - `EInvoice` from two threads on one builder, an identifier of a billion characters, and an application that redefines `iso-8859-1`: no builder is thread-safe, and the rest is the application's own doing;
    - the values against the text of ZUGFeRD 2.5.2: planned before the release (E-06).
- **Spec:** E-06 takes the plan's rulings 1 to 7, the version, the single piece, the end of the XML and the reserved names. E-09 says how Mustang is run, what it must report, and which action installs it.
- **Full suite** after the fixes: Release 1,782 of 1,782; Debug 1,781 passed and 1 skipped; the text tests without ICU 306 of 306. It takes about 34 seconds, where it took 20, mostly because of Mustang.
- **CI** on `b03d3a9`, [run 46627048603](https://github.com/Maviray/pdf/actions/runs/46627048603): 1,782 of 1,782 tests passed with none skipped, and without ICU the text tests passed 306 of 306. The composite action ran there for the first time, and both jars matched their checksums. The PR is [#64](https://github.com/Maviray/pdf/pull/64).
