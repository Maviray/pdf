# P2.5 E-invoice gate: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** One gate test writes the driving invoice as an EN 16931 e-invoice and holds every check of E-10. The viewer checklist gains the file.

**Architecture:**
- **The data** of the driving invoice gains what the XML needs, and prints as before. A test helper, `InvoiceCii`, makes the XML from it.
- **`Mustang.Check`** takes the XML that the file must carry, and compares it with the one Mustang takes out.
- **L-17's checks** move from `InvoiceGateTests` into `InvoiceChecks`, which both gates run.
- **`EInvoiceGateTests`** adds the e-invoice's own checks. Nothing in `src/` changes.

**Tech Stack:** .NET 10, C#, xUnit v3, `System.Xml.Linq`; qpdf, poppler, veraPDF 1.28.2, Mustang-CLI 2.26.0 on Java 21.

**Spec:** [P2 E-invoices](../specs/2026-11-30-p2-e-invoices-design.md), decisions E-09 and E-10, and [L-17](../../0.1.0/specs/2026-11-23-p1-layout-design.md) of the P1 layout spec. Work item [#60](https://github.com/Maviray/pdf/issues/60). Branch `feature/60-e-invoice-gate`, cut from `develop` at `9e34404`.

## Global Constraints

- Only tests and documents change. A fault that the gate finds in `src/` is fixed in a commit of its own, with its own test first.
- The invoice uses only the public API. One type per file, in `tests/Maviray.Pdf.Tests/Invoice/` and `Validation/`.
- All data is synthetic.
- The plain invoice is written byte for byte as before, in deterministic mode.
- The gate compares files that the same run wrote, on the same machine, and no stored image or hash. Versions of poppler differ.
- Every string and number is written without culture data.
- Each task ends with one commit, subject `#60 <summary>`. The records are the last commit.

## What was tried first

A throwaway gate with the spec phase's XML (381,375 bytes, 385 lines):

| What | Result |
| --- | --- |
| The driving invoice with `EInvoice` | veraPDF, Mustang and qpdf accept it. 64,471 bytes, where the plain one has 51,632 |
| Its ten pages at 72 dpi | Pixel for pixel the plain invoice's. As a control, each page differs from the next |
| Its text, as pdftotext lays it out | The same as the plain invoice's. Each item is on one line |
| Time | 7 seconds: Mustang 4.1, veraPDF 1.3, the rest 1.6 |
| `<profile>` in Mustang's report | The guideline of the XML it read, for all five profiles |
| `--action extract` of Mustang | 0.5 seconds, and the XML byte for byte, in ISO-8859-1 as well |

P2.4's review left one question: what does the gate do when Mustang reads another XML than ours? Files with a second invoice attached, with P2.4's check of the names disabled:

| The other invoice, as `xrechnung.xml`, `zugferd-invoice.xml` or `order-x.xml` | Mustang's three verdicts | Its profile | Its extraction |
| --- | --- | --- | --- |
| UBL | invalid | none | the other file |
| A CII with the guideline of MINIMUM and more than MINIMUM allows | invalid | MINIMUM | the other file |
| A CII of the **same profile**, with another number | **valid, valid, valid** | **EN 16931** | the other file |

So the profile isn't enough: only the extraction notices the last one.

## Rulings made while planning

The first two change the spec. Task 5 writes them into it.

1. **`Mustang.Check` compares the XML Mustang extracts** with the caller's, byte for byte (E-09 looks at the verdicts only). P2.4's log wanted the profile compared, and the table above shows why that isn't enough.
2. **The gate compares every line,** not only the totals (E-10): for each line of the XML, its number, name, quantity, price, rate and amount stand together on one line of the printed pages. It also compares the number, the date and the buyer. Both are read out of the file, the XML with pdfdetach and the text with pdftotext.
3. **The data keeps its printed strings.** The printed city is made from a postcode and a town, and the printed date from a date. The bank line and the registration stay as they are, and a test compares them with the IBAN and the VAT number the XML uses.
4. **Java comes last.** The checks that need veraPDF or Mustang run after all the others, so a machine without Java still runs those before the test is skipped.
5. **The gate sets no conformance.** PDF/A-3b comes from `EInvoice` alone.
6. **In the checklist, two things don't fail the file:** Acrobat's bar that says the file claims to be PDF/A and was opened read-only, which E-10 wants, and a security question before Acrobat opens an attachment. The attachment is checked by saving it and comparing its SHA-256 with the `.xml` beside the PDF. Whether Acrobat also opens it depends on its settings, and is recorded.

## Review Focus

1. **A gate that can't fail:** a file compared with itself, an `Assert.All` over nothing, a regular expression that matches any line, a plain invoice that is rendered from the wrong file.
2. **The plain invoice changes** with its data: one byte is too much.
3. **Linux and Windows,** with ICU cultures such as `th-TH` and `tr-TR`: the XML, the file names and the line ends.
4. **Amounts:** rounding at half a cent, quantities with decimals, a whole amount that loses its `.00`, VAT per rate and not per line.
5. **The checklist in the hands of someone else:** every path, hash and snippet in it works, and a viewer's habit isn't taken for a fault.

---

### Task 1: The data and the XML

**Files:**
- Modify in `tests/Maviray.Pdf.Tests/Invoice/`: `InvoiceParty.cs`, `InvoiceItem.cs`, `InvoiceData.cs`, `InvoiceSample.cs`, `InvoiceDocument.cs`
- Create there: `InvoiceCii.cs`
- Test: `InvoiceDocumentTests.cs`, `InvoiceCiiTests.cs`

**Interfaces, produced:**
- `InvoiceParty(string Name, string Street, string PostCode, string Town, string Country, string Contact)` with `City`, such as `50672 Köln`.
- `InvoiceItem.UnitCode`: `Std.` HUR, `Stk.` H87, `Tag` DAY, `Seite` ZP, `Heft` H87, `km` KMT. Another unit throws.
- `InvoiceData(string Number, DateOnly IssueDate, InvoiceParty Seller, string SellerVatId, InvoiceParty Buyer, IReadOnlyList<InvoiceItem> Items, string Iban, string Bank, string Registration)` with `Date`, such as `24.11.2026`.
- `InvoiceDocument.Create(InvoiceData invoice, FontRegistry fonts, byte[]? xml = null)`: with `xml`, the same document with `EInvoice(xml)`.
- `InvoiceCii.Write(InvoiceData invoice) : byte[]`: EN 16931, in UTF-8 with a declaration and without a byte-order mark. Amounts have two decimals, quantities none or as many as they need. It holds type 380, the seller with VAT number, the buyer with contact, delivery on the issue date, EUR, payment 58 with the IBAN, the tax of each rate, the payment terms and the totals.

- [ ] **Step 1: the failing tests.**
  - `InvoiceDocumentTests`: `ThePrintedStringsAreAsBefore` (the eight strings of the two addresses, `24.11.2026`, the bank line and the registration, as literals); `TheBankLineAndTheRegistrationAgreeWithTheXml` (the IBAN without its blanks, and the VAT number); `EveryUnitHasACode`, and `AnotherUnitThrows`.
  - `InvoiceCiiTests`, reading the bytes with `XDocument`: `TheGuidelineIsEn16931`; `TheTotalsAreThePrintedOnes` (122279.80, 22638.36, 144918.16, and per rate 117323.10 / 22291.39 and 4956.70 / 346.97, as literals); `EveryItemIsALine` (385, in order, with all its values); `TheLinesAddUp` (the sum of the lines is the net total); `AmountsAreRounded` (2.5 × 0.30, 3 × 0.335, a whole amount, two rates whose VAT per line adds up differently); `NamesAreEscaped` (`A & B <C> "D"`); `TheCultureDoesntMatter` (`th-TH`, `tr-TR`, `ar-SA`: the same bytes); `TheFormIsUtf8` (the declaration, no byte-order mark, `İnönü-Straße` in UTF-8).
- [ ] **Step 2: implement,** and the suite. The plain invoice, written by this task's code and by `9e34404`, byte for byte (once, for the log). Commit `#60 make the driving invoice's XML from its data`.

### Task 2: The XML Mustang reads

**Files:**
- Modify in `tests/Maviray.Pdf.Tests/Validation/`: `Mustang.cs`; `EInvoice/EInvoiceValidatorTests.cs`
- Test: `MustangSelfTests.cs`

**Interfaces, produced:**
- `Mustang.Extract(string path) : byte[]`, with `--action extract --source <path> --out <file>` into a temporary directory. It fails the test when Mustang writes no file.
- `Mustang.Check(string path, byte[] xml)` replaces `Check(string path)`. It validates, then extracts and compares. The message names the two lengths and the first byte that differs. `Check(string path, MustangReport report)` stays as it is, for the verdicts alone.

- [ ] **Step 1: the failing tests,** written with `PdfDocumentWriter`, which checks no names.
  - `MustangExtractsTheXml`, in UTF-8 and ISO-8859-1.
  - `AnotherInvoicesXmlIsNoticed`: `factur-x.xml` and an `xrechnung.xml` of the same profile with another number. `Validate` passes, its three summaries are `valid`, and `Check` throws. This is also why E-06 reserves the names.
  - `AFileWithoutXmlHasNothingToExtract`.
- [ ] **Step 2: implement.** Every caller of `Check` passes the XML it wrote. Mutants: the comparison removed; `Extract` reading with pdfdetach; the validation skipped. Commit `#60 compare the XML Mustang reads`.

### Task 3: The gate

**Files:**
- Create in `tests/Maviray.Pdf.Tests/`: `Invoice/InvoiceChecks.cs`
- Modify: `Invoice/InvoiceGateTests.cs`, `Validation/PpmImage.cs`
- Test: `Invoice/EInvoiceGateTests.cs`, `Validation/PpmImageTests.cs`

**Interfaces:**
- Consumes: Task 1 and 2; `VeraPdf.Check(path, "3b")`, `EmbeddedFile.ReadAll`, `Poppler.Render`, `Poppler.Metadata`.
- Produces: `InvoiceChecks.Check(string path, InvoiceData invoice)`, checks 1 to 6 of L-17's gate as they are, and `InvoiceChecks.PageOneStrings(invoice)`. `PpmImage.IsSameAs(PpmImage other)`: the same size and the same pixels.

- [ ] **Step 1:** `InvoiceChecks` takes the checks out of `InvoiceGateTests` unchanged. The L-17 gate stays green, and stays able to fail: one item less, a total that differs, a footer without its page number, and a page with ink in its margin each fail it.
- [ ] **Step 2: the failing tests.**
  - `PpmImageTests`: the same; one channel of the last pixel differs; another width and height with as many pixels.
  - `EInvoiceGatePassesEveryCheck`, which saves the PDF, the `.txt` and the `.xml`:
    1. every check of L-17 (`InvoiceChecks`);
    2. `EmbeddedFile.ReadAll` gives one file, `factur-x.xml`, with the XML's bytes;
    3. the metadata says part 3, B and `EN 16931`, and the XML's guideline is `urn:cen.eu:en16931:2017`;
    4. the XML taken out of the file says what the pages print: number, date and buyer on page 1, the 385 lines as in ruling 2, each exactly once over the ten pages, and the totals on page 10, with `122.279,80 €` and `144.918,16 €` as literals;
    5. ten pages, each pixel for pixel the plain invoice's, which is written and rendered beside it. As a control, no page is the same as the next;
    6. written twice from fresh data and a fresh registry, the bytes are the same;
    7. veraPDF as 3b, then Mustang with the XML.
- [ ] **Step 3: the gate can fail.** Each of these fails it, and the check that fails is the one that should:
  - in the product: the XML with one byte changed; not attached; attached twice; named `invoice.xml`; another level in the metadata; no output intent; no `/AF`; a page content that differs when there is an e-invoice; a creation date from the clock;
  - in the test data: one amount, one quantity, one name, the date and one rate of the XML changed, while the pages stay;
  - in the gate: the plain render taken from the e-invoice's file, which the control doesn't notice, so the test also asserts that the two paths and the two files differ.
- [ ] **Step 4:** the suite in Debug, in Release with every validator required, and without ICU. Commit `#60 add the e-invoice gate`.
- [ ] **Step 5: checked once, for the log.**
  - factur-x 7.10 reads the gate's file: name, bytes, flavor, level, and its schema accepts the XML.
  - PDFium, Chrome's engine: ten pages with the same pixels as the plain invoice's, at 100 dpi, and one attachment with the XML's bytes.
  - The gate's file from Windows and from CI (Linux): the same SHA-256. The XML too.

### Task 4: The viewer checklist

**Files:**
- Modify: `docs/qa/checklists/viewer-check.md`

- [ ] The e-invoice file joins the list of gate files (it joins the 0.2.0 release check), the paths (`EInvoiceGateTests/EInvoiceGatePassesEveryCheck.pdf` with its `.txt` and `.xml`), the checks and the report template. Its section says that it looks like the invoice, and what Acrobat adds:
  - the bar that says the file claims to be PDF/A and was opened read-only;
  - one attachment, `factur-x.xml`, in the attachments panel. Saved, it has the SHA-256 of the `.xml`. Opened, it shows XML, after a security question if Acrobat asks one.
  - Chrome and Firefox show no message, and the invoice. Whether they list the attachment is recorded, and doesn't count.
- [ ] The clipboard snippet is the invoice's, with the new file's name. Every snippet of the section is run once in PowerShell on the gate's own files, also on one that must fail. Status date today.
- [ ] Commit `#60 add the e-invoice to the viewer checklist`.

### Task 5: Records

**Files:**
- Create: `docs/releases/0.2.0/execution-logs/<date>-issue-60-e-invoice-gate.md`
- Modify: `docs/releases/0.2.0/README.md`, `docs/releases/0.2.0/specs/2026-11-30-p2-e-invoices-design.md`

- [ ] **The spec:** E-09's table says that `Mustang.Check` takes the XML and compares it with what Mustang extracts. E-10 says that every line is compared, and what the checklist counts.
- [ ] **The index:** #59 merged in [#64](https://github.com/Maviray/pdf/pull/64); #60 in review, with its plan and log.
- [ ] **The log:** each task's commit, what differed from this plan and why, the mutants, the one-off checks, and the review.
- [ ] Commit `#60 add the P2.5 plan and execution log`. Then the pull request into `develop`, and its CI run.
