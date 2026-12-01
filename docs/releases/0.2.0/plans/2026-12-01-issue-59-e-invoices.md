# P2.4 E-invoices: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `DocumentBuilder.EInvoice(byte[] xml)` embeds a Factur-X / ZUGFeRD XML, names its profile in the XMP metadata, and makes the file PDF/A-3b (E-06). veraPDF and Mustang accept the file, in CI (E-09's Mustang part).

**Architecture:**
- **`InvoiceXml`** reads the XML once, from start to end, with `XmlReader`, and returns the `FacturXProfile` its guideline names. It changes nothing and keeps nothing.
- **`DocumentBuilder.EInvoice`** copies the bytes, and records them as the first `PdfAttachment`, with the profile's relationship.
- **`XmpPacket`** writes the four `fx` properties and the PDF/A extension schema when `PdfWriterOptions.FacturX` is set.
- **The tests** get `Mustang`, over the `JavaTool` veraPDF uses, and `InvoiceXmlSample`, a small invoice in each profile. A composite action installs both validators in CI, so their pins are in one place.

**Tech Stack:** .NET 10, C#, `System.Xml`, xUnit v3; qpdf, poppler, veraPDF 1.28.2, Mustang-CLI 2.26.0 on Java 21.

**Spec:** [P2 E-invoices](../specs/2026-11-30-p2-e-invoices-design.md), decisions E-01, E-06, E-07, E-08 and the Mustang part of E-09. Work item [#59](https://github.com/Maviray/pdf/issues/59). Branch `feature/59-e-invoices`, cut from `develop` at `abedeb0`.

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member.
- The embedded XML is the caller's, byte for byte.
- A file never names a profile its XML doesn't have.
- The XML comes from the caller and may be hostile: DTDs are prohibited, and nothing external is resolved.
- A document without an e-invoice is written byte for byte as before, in deterministic mode.
- `Mustang-CLI-2.26.0.jar` has the SHA-256 `42d7868cb68264874a7b8cab4c3587b03b23ccc7cd72373da917f66758bb9736`.
- Each task ends with one commit, subject `#59 <summary>`. The records are the last commit.

## What was tried first

A throwaway spike wrote one-page e-invoices, and asked Mustang 2.26.0 and veraPDF 1.28.2.

| What | Mustang | veraPDF |
| --- | --- | --- |
| Each of the five profiles | valid | passes |
| XML in UTF-8 with or without a BOM or a declaration, ISO-8859-1, windows-1252 | valid | passes |
| XML in UTF-16 | **can't read it** | passes |
| White space around the guideline | **invalid**, FX-SCH-A-000556 | passes |
| XML cut in half | **invalid** | passes |
| A wrong total | invalid | not run |
| A nonsense `ConformanceLevel`, no `fx` properties, `DocumentFileName` of another file | invalid, its PDF part, **with exit code 0** | not run |
| No extension schema | invalid, its PDF part, with exit code 0 | fails 6.6.2.3.1-1 and -2 |
| `ConformanceLevel` `EXTENDED` for an EN 16931 XML | valid: **it doesn't notice** | not run |
| `/AFRelationship` `Source`, or `Data` for EN 16931 | valid: it doesn't look | passes |
| No XML, or one named `invoice.xml` | invalid, with **two** summaries and not three | not run |

## Rulings made while planning

The first four change the spec. Task 5 writes them into it.

1. **The guideline is compared exactly** (E-06 trims it). Mustang rejects white space around it, so a file that passes here would fail at the recipient.
2. **The whole XML must be well-formed** (E-06: up to the guideline). An XML that is cut short would otherwise be embedded without an error. Reading it all takes milliseconds.
3. **The XML is in UTF-8, US-ASCII or ISO-8859-1** (new). Mustang can't read UTF-16, and which other encodings .NET reads depends on what the application has registered. An XML without a declaration is UTF-8.
4. **The context names one guideline** (new). With two, one of them would contradict the file.
5. **The date's message names the e-invoice.** An e-invoice has no date of its own to set, so the rule of P2.3 asks for the metadata's creation date.
6. **The e-invoice is taken once,** with the attachments, so a diagnostic's handler can't add one while the document is written.
7. **An `EInvoice` call that throws changes nothing,** and can be repeated.
8. **`Mustang.Check` wants exactly three summaries,** each `valid`: the PDF's, the XML's and the whole. The exit code isn't looked at.
9. **P2.1's and P2.3's deferred minor** in a file this plan edits is done here: `XmpPacket.Write` has no default for its conformance.

## Review Focus

1. **XML that isn't what it seems:** UBL, ZUGFeRD 1.0, Order-X, XRECHNUNG, a guideline in another element or namespace, in an attribute, a comment or a CDATA section, two guidelines, an empty one. Only what E-06 names is accepted, and the message says what was found.
2. **Hostile XML:** a DTD, entities that expand, an external entity, 100,000 nested elements, a guideline of a megabyte. `ArgumentException`, in milliseconds, with nothing fetched and a message of a sane length.
3. **An attachment named `factur-x.xml`,** in any case, before or after the e-invoice, or attached in a callback that calls `EInvoice`: `InvalidOperationException`. Without an e-invoice the name is free.
4. **The conformance:** unset, `None` and `PdfA3b` give PDF/A-3b, `PdfA2b` is refused before anything is written, whichever call comes first, and whatever else is wrong.
5. **One buffer:** changed after the call, or used for two documents. Saves are identical in deterministic mode, from several threads and under another culture.

---

### Task 1: Reading the profile

**Files:**
- Create: `src/Maviray.Pdf/Writer/FacturXProfile.cs`, `src/Maviray.Pdf/Fluent/InvoiceXml.cs`
- Create: `tests/Maviray.Pdf.Tests/EInvoice/InvoiceXmlSample.cs`
- Test: `tests/Maviray.Pdf.Tests/EInvoice/FacturXProfileTests.cs`, `InvoiceXmlTests.cs`

**Interfaces, produced:**
- `internal sealed record FacturXProfile(string Guideline, string ConformanceLevel, AttachmentRelationship Relationship)` with `const string FileName = "factur-x.xml"`, `static IReadOnlyList<FacturXProfile> All { get; }` in E-06's order, and `static FacturXProfile? Find(string guideline)`, ordinal.
- `internal static class InvoiceXml` with `static FacturXProfile ReadProfile(byte[] xml)`, which throws `ArgumentException` naming `xml`.
- Tests: `internal static class InvoiceXmlSample` with `static string Text(string conformanceLevel, string? guideline = null, string grandTotal = "119.00")` and `static byte[] Utf8(string conformanceLevel)`: an invoice of one line, 100.00 at 19 %, with what each profile needs. The spike's XML, which Mustang accepts in all five.

**Messages:**
- `The XML can't be read: <XmlException's message>`
- `The XML is in UTF-16. Write it in UTF-8, because not every reader of e-invoices reads other encodings.` (the declared name; `UTF-16` or `UTF-32` for a byte-order mark, or for a NUL among the first four bytes)
- `The XML isn't a Cross Industry Invoice: its root is 'Invoice', in the namespace 'urn:oasis:…'.`
- `The XML names no guideline. A Factur-X invoice has one at ExchangedDocumentContext / GuidelineSpecifiedDocumentContextParameter / ID.`
- `The XML names more than one guideline.`
- `The guideline 'urn:…' isn't one of Factur-X's profiles MINIMUM, BASIC WL, BASIC, EN 16931 and EXTENDED.`

Names and guidelines in a message are cut after 200 characters, with `…`.

- [ ] **Step 1: the failing tests.**
  - `FacturXProfileTests.TheFive`: the table of E-06, as literals, in order. `OnlyExactGuidelinesAreFound`: upper case, a blank before or after, a prefix, the XRECHNUNG and EXTENDED-CTC-FR guidelines, the empty text: none.
  - `InvoiceXmlTests.EachProfileIsRead`: the five samples.
  - `TheFormOfTheXmlDoesntMatter`: other prefixes, a default namespace, attributes on every element, comments and processing instructions everywhere, a `schemeID` on the ID, the guideline in a CDATA section, a parameter before it (`BusinessProcessSpecifiedDocumentContextParameter`), elements after it.
  - `Encodings`, read: UTF-8 without a declaration, with one, with a BOM, with `utf-8`; `US-ASCII`; `ISO-8859-1`, with an `ö`. Refused with the encoding's message: UTF-16 little and big endian, with and without a BOM, with and without a declaration; UTF-32. Refused as unreadable: an invalid UTF-8 sequence, a byte over 127 under `US-ASCII`, which .NET would read as `?`, a declaration that says UTF-16 over UTF-8 bytes, `windows-1252` and `x-unknown`. The last two get the encoding's message where the application has registered them, so the result is the same everywhere: refused.
  - `TheGuidelineIsExact`: white space around it, of each of the four kinds.
  - `NotACrossIndustryInvoice`: UBL's root, ZUGFeRD 1.0's, Order-X's, the right name in another namespace, and the right root in the wrong `ram` namespace (no guideline).
  - `AGuidelineElsewhereDoesntCount`: in `SupplyChainTradeTransaction`, in a nested context, in an attribute, in a comment, in an ID directly under the context.
  - `NoGuidelineOrTwo`: no context, no parameter, no ID, an empty ID (the unknown one's message, with `''`), two IDs, two parameters, two contexts.
  - `TheWholeXmlMustBeWellFormed`: every prefix of the MINIMUM sample; text after the root; two roots; an undeclared prefix; the empty array; white space only.
  - `HostileXml`: an internal DTD, a billion laughs, an external entity and an external DTD that name a file that exists, 100,000 nested elements after the guideline (read), a guideline of a megabyte (the message under 1,000 characters). Each in under two seconds.
- [ ] **Step 2:** the two classes. Expected: the build fails, then, on stubs, the assertions do.
- [ ] **Step 3: implement.** `XmlReaderSettings` with `DtdProcessing.Prohibit`, `XmlResolver = null`, over a `MemoryStream`. The reader walks the document once, with the depth deciding what an element is. The ID's content is read node by node, so a nested element in it is refused as unknown.
- [ ] **Step 4:** mutants, each failing a test: the guideline trimmed; the namespace of each element not compared; the depth not compared; the reading stopped at the guideline; the second guideline ignored; the encoding not checked; DTDs parsed; each relationship swapped. The suite. Commit `#59 read an e-invoice's profile from its XML`.

### Task 2: The Factur-X metadata

**Files:**
- Modify: `src/Maviray.Pdf/Writer/XmpPacket.cs`, `PdfWriterOptions.cs`, `PdfDocumentWriter.cs`
- Test: `tests/Maviray.Pdf.Tests/Writer/XmpPacketTests.cs`

**Interfaces:**
- Consumes: `FacturXProfile`.
- Produces: `XmpPacket.Write(PdfDocumentInfo info, string? language, PdfConformance conformance, FacturXProfile? facturX)`, with no defaults; `PdfWriterOptions.FacturX`, `FacturXProfile?`.

- [ ] **Step 1: the failing test.** `TheFacturXPropertiesComeLast`, for each profile: the packet ends with this text, and then `</rdf:RDF></x:xmpmeta><?xpacket end="w"?>`, on one line:

```xml
<rdf:Description rdf:about="" xmlns:fx="urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#"><fx:DocumentType>INVOICE</fx:DocumentType><fx:DocumentFileName>factur-x.xml</fx:DocumentFileName><fx:Version>1.0</fx:Version><fx:ConformanceLevel>EN 16931</fx:ConformanceLevel></rdf:Description>
<rdf:Description rdf:about="" xmlns:pdfaExtension="http://www.aiim.org/pdfa/ns/extension/" xmlns:pdfaSchema="http://www.aiim.org/pdfa/ns/schema#" xmlns:pdfaProperty="http://www.aiim.org/pdfa/ns/property#"><pdfaExtension:schemas><rdf:Bag><rdf:li rdf:parseType="Resource"><pdfaSchema:schema>Factur-X PDFA Extension Schema</pdfaSchema:schema><pdfaSchema:namespaceURI>urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#</pdfaSchema:namespaceURI><pdfaSchema:prefix>fx</pdfaSchema:prefix><pdfaSchema:property><rdf:Seq>…four properties…</rdf:Seq></pdfaSchema:property></rdf:li></rdf:Bag></pdfaExtension:schemas></rdf:Description>
```

  A property is `<rdf:li rdf:parseType="Resource"><pdfaProperty:name>…</pdfaProperty:name><pdfaProperty:valueType>Text</pdfaProperty:valueType><pdfaProperty:category>external</pdfaProperty:category><pdfaProperty:description>…</pdfaProperty:description></rdf:li>`. The four, in order: `DocumentFileName`, "The name of the embedded XML document"; `DocumentType`, "The type of the hybrid document"; `Version`, "The version of the standard"; `ConformanceLevel`, "The conformance level". `WithoutAProfileNothingIsWritten`: no `fx:`, no `pdfaExtension`.
- [ ] **Step 2:** red, implement, green; the callers of `Write` name every argument. Mutants: the level of another profile; the schema left out; one of its properties left out; the file's name of another file. The suite. Commit `#59 write the Factur-X metadata and its extension schema`.

### Task 3: Mustang

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Validation/Mustang.cs`, `MustangReport.cs`, `MustangReportTests.cs`, `MustangSelfTests.cs`
- Create: `.github/actions/install-java-validators/action.yml`; modify `.github/workflows/build.yml`, `publish-nuget.yml`, `CONTRIBUTING.md`

**Interfaces, produced:**
- `internal sealed record MustangReport(IReadOnlyList<string> Summaries, IReadOnlyList<string> Errors)` with `static MustangReport Parse(string xml)` and `bool Passes`: three summaries, all `valid`. Errors are the texts of `error`, `exception` and `warning` elements.
- `Mustang.Locate()`, `Mustang.Validate(string path)`, `Mustang.Check(string path)`, with the variable `MAVIRAY_PDF_MUSTANG`. It runs `java -Dfile.encoding=UTF-8 -Dstdout.encoding=UTF-8 -jar <jar> --action validate --no-notices --disable-file-logging --source <path>`.

- [ ] **Step 1: the failing tests.**
  - `MustangReportTests`, on literal XML of the shapes 2.26.0 writes: three valid; an invalid PDF part; an invalid XML part; two summaries; one; none; not XML.
  - `MustangSelfTests`, each locating Mustang first, on files `PdfDocumentWriter` writes with `FacturX` and an attachment set, uncompressed: accepted as they are; a wrong total in the XML; `ConformanceLevel` replaced by nonsense of the same length; no `fx` properties (`FacturX` null); no attachment; not a PDF.
- [ ] **Step 2:** red, implement, green. Without the variable the self-tests are skipped, and with `MAVIRAY_PDF_REQUIRE_VALIDATORS` they fail.
- [ ] **Step 3: the composite action** takes over the veraPDF step of both workflows, and adds Mustang the same way: from `https://repo1.maven.org/maven2/org/mustangproject/Mustang-CLI/2.26.0/Mustang-CLI-2.26.0.jar`, checked against its SHA-256, with `MAVIRAY_PDF_MUSTANG` in `GITHUB_ENV`. The two versions and checksums are in the action's `env`. Both workflows use `./.github/actions/install-java-validators` in the step's place, with a name that says both.
- [ ] **Step 4:** `CONTRIBUTING.md` says how to get Mustang, with its address, checksum, variable and licence (Apache 2.0). Mutants of the report: the count of summaries not compared; only the last summary read. The suite. Commit `#59 check e-invoices with Mustang`.

### Task 4: The call

**Files:**
- Modify: `src/Maviray.Pdf/Fluent/DocumentBuilder.cs`, `Document.cs`, `ConformanceRules.cs`, `SettingsBuilder.cs` (docs); `src/Maviray.Pdf/PublicApi.txt`
- Test: `tests/Maviray.Pdf.Tests/EInvoice/EInvoiceTests.cs`, `EInvoiceValidatorTests.cs`

**Interfaces:**
- Consumes: `InvoiceXml.ReadProfile`, `PdfWriterOptions.FacturX`, `Mustang.Check`, `VeraPdf.Check`, `EmbeddedFile.ReadAll`.
- Produces: `public DocumentBuilder EInvoice(byte[] xml)`, and `internal FacturXProfile? InvoiceProfile { get; }` on the builder.

The attachment: `factur-x.xml`, `text/xml`, `Factur-X invoice`, the profile's relationship, no date of its own, first in the list.

The docs of `EInvoice` say what it adds, that the file becomes PDF/A-3b, which profiles and encodings it takes, that the XML isn't validated beyond its profile, that MINIMUM and BASIC WL don't count as e-invoices in Germany (finance ministry's letter of 15 October 2024), and what it throws.

**Messages:**
- `The document already has an e-invoice.`
- `The document already has an attachment named 'FACTUR-X.XML', which is the name of an e-invoice's XML.`
- `'Factur-X.xml' is the name of the document's e-invoice, so no other attachment can have it.`
- `An e-invoice is PDF/A-3b, and the document's conformance is PDF/A-2b. Leave it unset, or set PdfConformance.PdfA3b.`
- `PDF/A-3b needs a date for the e-invoice. Set the metadata's CreationDate.`

All five are `InvalidOperationException`. The last two come from `Save`, before anything is written, and the conformance's comes before every other check.

- [ ] **Step 1: the failing tests** (`EInvoiceTests`, no validator needed).
  - `EachProfileIsWritten`: for the five, `pdfaid:part` 3, one output intent, the level, the relationship, the description, `text/xml`, and the XML byte for byte.
  - `TheXmpAndTheXmlNameTheSameProfile`: for the five, the level in the packet and the guideline in the embedded bytes are a pair of E-06's table, written in the test as literals.
  - `TheXmlComesFirst`: with attachments before and after the call, first in `/AF`, and its key is `factur-x.xml`.
  - `TheConformance`: unset, `None` before and after the call, and `PdfA3b` give part 3. `PdfA2b` before or after the call throws the message, with nothing written, also when a page is too large and when the metadata has no date.
  - `ASecondCallThrows`; `AnAttachmentOfItsNameThrows`: before and after, three spellings, with the message of each order, and in a callback that calls `EInvoice`. `WithoutAnEInvoiceTheNameIsFree`.
  - `AnEInvoiceNeedsADate`: deterministic without a creation date, the message, nothing written; with one, and not deterministic, it saves.
  - `ACallThatFailedCanBeRepeated`: refused XML, then good XML. `ANullXmlThrows`. `RefusedXmlThrowsAtTheCall`, not at `Save`.
  - `TheBytesAreCopied`, `SavesAreIdentical` (twice, `th-TH`, 16 threads), `AnEInvoiceAddedWhileSavingIsntWritten` (from a diagnostic's handler: no XML, no `fx`, no conformance).
  - `ADocumentWithoutAnEInvoiceIsUnchanged`.
- [ ] **Step 2: the failing, then passing, validator tests** (`EInvoiceValidatorTests`), with `Mustang.Check`, `VeraPdf.Check` as 3b, `Qpdf.Check` and the XML read back:
  - `EachProfilePasses`, the five, with Turkish and Cyrillic text, bold, a table of Columns and Rows, and a title and a language;
  - `AnEInvoiceWithAttachmentsPasses`: an XML in ISO-8859-1 with an `ö`, a PDF, and a file with a name outside ASCII, uncompressed.
- [ ] **Step 3: implement.** The builder's `EInvoice` reads the profile, then copies, then checks the name, then inserts at 0. `Document.Generate` takes the profile with the attachments.
- [ ] **Step 4:** mutants, each failing a test: the conformance left at `None`; 2b accepted; the profile not passed to the options; the live profile; not copied; inserted last; the second call accepted; the name not checked in either order; the relationship or the description lost. The API listing: one new method. The suite in Debug, in Release with every validator required, and without ICU. Commit `#59 add EInvoice to the fluent API`.
- [ ] **Step 5: checked once, for the log.**
  - **Nothing changes without an e-invoice:** the deterministic invoice of `abedeb0`, plain, as 2b and as 3b, byte for byte.
  - **The driving invoice with the prototype's XML** (381,375 bytes, 385 lines): Mustang, veraPDF, `qpdf`, the XML back byte for byte, ten pages rendered as before, with a control that differs.
  - **The factur-x library** (7.10), which reads e-invoices independently: it finds the XML, its file name and its level in each of the five profiles.
  - **A fuzz of the reader:** 20,000 mutations of the five samples (bytes flipped, cut, inserted): each is refused with `ArgumentException`, or accepted with a profile that a second reader, Python's expat, finds in the same XML. No other exception, and none takes longer than a second.
  - **Trimming,** as P2.3, with an e-invoice.

### Task 5: Records

**Files:**
- Create: `docs/releases/0.2.0/execution-logs/<date>-issue-59-e-invoices.md`
- Modify: `docs/releases/0.2.0/README.md`, `docs/releases/0.2.0/specs/2026-11-30-p2-e-invoices-design.md`

- [ ] **The spec:** E-06 takes rulings 1 to 5. E-09's table says how Mustang is run and that three summaries are wanted, and its CI part names the composite action.
- [ ] **The index:** #58 merged in [#63](https://github.com/Maviray/pdf/pull/63); #59 in review, with its plan and log.
- [ ] **The log:** each task's commit, what differed from this plan and why, the mutants, the one-off checks, and the review.
- [ ] Commit `#59 add the P2.4 plan and execution log`. Then the pull request into `develop`, and its CI run.
