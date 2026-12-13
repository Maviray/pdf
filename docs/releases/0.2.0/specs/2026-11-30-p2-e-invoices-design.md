# P2 E-invoices: design

**Status:** approved, 2026-12-01; E-12 added 2026-12-13, in [#168](https://github.com/Maviray/pdf/issues/168). Release 0.2.0. The first spec for phase P2 of the [design document](../../../design/Maviray.Pdf-Design-Document.md) (draft v0.7). It builds on the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md).

## Intent

This spec lets Maviray.Pdf write an e-invoice: a PDF/A-3b file that carries the invoice's Factur-X / ZUGFeRD XML. The caller supplies the XML. The library embeds it and writes everything the file needs around it:
- XMP metadata;
- a conformance setting, for PDF/A-2b and PDF/A-3b, with an sRGB output intent;
- attachments;
- the e-invoice call, with the Factur-X metadata.

It comes before the rest of P2 because companies in Germany with more than EUR 800,000 turnover in the previous year must issue e-invoices from 1 January 2027, and because it needs neither tables nor images: the driving invoice already runs to 10 pages with Columns and Rows.

**Gate:** the driving invoice, as an e-invoice, passes these checks (E-10):
- veraPDF accepts it as PDF/A-3b;
- Mustang accepts the file, its Factur-X metadata and its XML;
- the XML comes back out of the PDF byte for byte;
- its pages are the same as the plain invoice's;
- it passes qpdf, and in deterministic mode, writing it twice gives the same bytes.

## Goals, non-goals, anti-goals

**Goals**

1. An e-invoice takes one call on top of an ordinary document: `document.EInvoice(xml)`.
2. PDF/A-2b and PDF/A-3b output that passes veraPDF (FR-21). Content that would break conformance stops the run, with an error that names it.
3. Files attached to any document, with their type, description and relationship.
4. Every file carries XMP metadata that says the same as its Info dictionary.

**Non-goals for this spec**

- **Creating or validating the XML.** The design document gives both to the caller. The library reads one value from it, the profile (E-06).
- **The XRECHNUNG profile and EXTENDED-CTC-FR.** German public buyers take XRechnung as plain XML, and the driving invoice doesn't need either. The rest of Factur-X's profiles are covered.
- **Order-X, ZUGFeRD 1.0 and 2.0.** They use other names and namespaces.
- **Other conformance levels:** PDF/A-1, PDF/A-4, and the `a` and `u` levels. PDF/UA stays in P5.
- **Reading or converting PDFs.** The library conforms what it generates. It doesn't make an existing PDF conform.
- **ICC colours for content, CMYK and images.** Content stays RGB, and the sRGB profile describes it (E-03).
- **The rest of P2:** tables, images, flow controls, text features and the vector canvas, in later specs and releases.

**Anti-goals.** This work fails, even if every test passes, if:

- a file says it is PDF/A and isn't, or says one profile and carries XML of another;
- the embedded XML differs from the caller's by a single byte;
- a character missing from the font becomes an empty box on an archived invoice, without an error;
- the pages of a document without attachments or a conformance setting come out different from before;
- the same document and settings give different bytes in deterministic mode, on any platform.

## Constraints

- Every earlier constraint holds: no runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public.
- **XML.** The library reads and writes XML with `System.Xml` from the base class library. Reading prohibits DTDs and resolves nothing external, because the XML comes from the caller.
- **Clean-room.** As in the P1 layout spec. The validators (veraPDF, Mustang) are run as programs by the tests. Nothing of them is copied into the library or shipped.

## Approaches considered

**What the e-invoice call does.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. Building blocks only: conformance, attachments, custom XMP | The smallest API. But every caller would write the Factur-X XMP and its extension schema, and one mistake makes the file invalid | Rejected |
| **B. One call, `EInvoice(xml)`, on top of the building blocks** | The library owns the names, the relationship and the metadata. The caller owns the XML | **Chosen** (E-06) |
| C. An invoice model that also creates the XML | The most convenient. But it is a product of its own, with national rules that change every year, and the design document excludes it | Rejected |

**Where the profile comes from.** The XMP metadata names the XML's profile.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. An argument | Simple. But a wrong value makes a wrong file, and neither veraPDF nor Mustang notices: a prototype that named EXTENDED around EN 16931 XML passed both | Rejected |
| **B. Read from the XML's guideline identifier (BT-24)** | The file can't contradict its XML. The library reads a little XML, and refuses a guideline it doesn't know | **Chosen** (E-06) |

**The sRGB profile.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. A published profile, such as the ICC's | Ready-made. But it adds a third-party licence to the package | Rejected |
| B. Calculated when it is needed | No file. But the curve uses `Math.Pow`, whose last bit may differ between platforms, and deterministic mode promises the same bytes on all of them | Rejected |
| **C. Calculated once, committed, and checked by a test** | Our own, and the same bytes everywhere, as with the Unicode tables (T-02) | **Chosen** (E-03) |

**A character the font doesn't have.** Outside PDF/A it draws as `.notdef`, with a diagnostic (L-14).

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. The same in PDF/A | No new errors. But PDF/A forbids `.notdef`. veraPDF doesn't see it, because a subset gives the box a glyph of its own (F-07), so the file would claim a conformance it doesn't have | Rejected |
| **B. A `LayoutException` in PDF/A** | A name in an unsupported script stops the invoice instead of archiving it with a box in it. The caller registers a font that has it | **Chosen** (E-04) |

## Design

Decisions carry ids E-01 to E-11. Others are cited as "L-nn" (layout), "T-nn" (text), "F-nn" (fonts) and "P0 D-nn". Internal type names are working names; each plan fixes them. Public names are fixed by E-01.

**What is proven.** A throwaway script added E-02, E-03, E-05 and E-06 to the 0.1.0 driving invoice, with a 385-line EN 16931 XML. The result passed all 146 veraPDF 1.28.2 rules for PDF/A-3b, `qpdf --check`, and Mustang 2.26.0. `pdfdetach` returned the XML byte for byte, and its pages rendered the same as before. Leaving out the XMP extension schema, `/Subtype`, `/AFRelationship` or `/AF` failed veraPDF with exactly the rules for that part. Leaving out `/Params` didn't fail it.

### E-01 Public names

| Name | What it is |
| --- | --- |
| `SettingsBuilder.Conformance(PdfConformance)` | The standard the file conforms to. `None` unless set |
| `PdfConformance` | `None`, `PdfA2b`, `PdfA3b` |
| `DocumentBuilder.Attachment(string fileName, byte[] content)`, and an overload with `Action<AttachmentBuilder>` | Attaches a file |
| `AttachmentBuilder` | `MimeType(string)`, `Description(string)`, `Relationship(AttachmentRelationship)`, `ModificationDate(DateTimeOffset)` |
| `AttachmentRelationship` | `Unspecified`, `Source`, `Data`, `Alternative`, `Supplement` |
| `DocumentBuilder.EInvoice(byte[] xml)` | Embeds an e-invoice's XML and makes the file PDF/A-3b |

```csharp
Document.Create(document =>
{
    document.Metadata(metadata => metadata.Title("Rechnung RE-2026-0042").Language("de-DE"));
    document.EInvoice(xml);
    document.Attachment("Leistungsnachweis.pdf", report, file => file
        .MimeType("application/pdf")
        .Relationship(AttachmentRelationship.Supplement));
    document.Page(page => { /* the invoice */ });
}).Save("RE-2026-0042.pdf");
```

### E-02 XMP metadata

Every document gets an XMP metadata stream: the catalog's `/Metadata`, with `/Type /Metadata /Subtype /XML`. It is never compressed, at any compression level, so tools that scan a file for its packet find it.

| Property | Value | Written when |
| --- | --- | --- |
| `pdfaid:part`, `pdfaid:conformance` | `2` or `3`, and `B` | A conformance is set |
| `dc:title`, `dc:description` | The title and the subject, each as the `x-default` language alternative | Set |
| `dc:creator` | The author, as the one entry of a sequence | Set |
| `dc:language` | The language tag, as the one entry of a bag | Set |
| `pdf:Keywords` | The keywords | Set |
| `pdf:Producer` | The same as `/Producer` | Always |
| `xmp:CreatorTool` | The creator | Set |
| `xmp:CreateDate` | The same moment and offset as `/CreationDate`, as `2026-11-24T09:00:00+01:00` | `/CreationDate` is written |
| `fx:` properties and their extension schema | E-06 | The document is an e-invoice |

- The packet is UTF-8, starts with `<?xpacket begin="U+FEFF" id="W5M0MpCehiHzreSzNTczkc9d"?>` and ends with `<?xpacket end="w"?>`. It has no padding, and its header has neither a `bytes` nor an `encoding` attribute.
- **Characters XML can't hold** (U+0000 to U+001F other than tab, line feed and carriage return, U+FFFE, U+FFFF and lone surrogates) become U+FFFD, in the Info dictionary too, so both say the same.
- **One packet to find.** A PDF text string that holds `<?xpacket` is written as hex, so a tool that scans the file can't take a title for the packet.
- Properties come in the order of the table, and the text has no line breaks that depend on the platform.

### E-03 Conformance and the output intent

With a conformance set, the catalog gets `/OutputIntents` with one entry:

```text
<</Type /OutputIntent /S /GTS_PDFA1 /OutputConditionIdentifier (sRGB IEC61966-2.1)
  /Info (sRGB IEC61966-2.1) /DestOutputProfile <the profile's stream, with /N 3>>>
```

**The profile** is an ICC 2.1 matrix profile of class `mntr`:
- description, copyright and white point (D50: 0.9642, 1, 0.8249);
- the sRGB colorants adapted to D50: red (0.43607, 0.22249, 0.01392), green (0.38515, 0.71687, 0.09708), blue (0.14307, 0.06061, 0.71410);
- one curve of 1,024 points, which the three channels share, of the sRGB transfer function.

It is 2,524 bytes, committed as a resource of the core assembly. A test calculates it again and compares, with the same write switch as the API listing has (L-16). The prototype's profile was compared with LittleCMS's own sRGB profile on 5,832 colours in all four rendering intents: no channel differs by more than 1 of 255. The plan repeats that comparison once on the committed bytes, and its log records it.

Nothing else in the file changes, apart from what E-04 refuses: colours stay `DeviceRGB`, fonts are already embedded, the trailer has its `/ID`, and no encryption exists.

### E-04 What PDF/A refuses

With a conformance set, `Save` refuses what the standard forbids:

| Refused | How |
| --- | --- |
| A character its font doesn't have | `LayoutException` that names the page, the element path, the font and the code point |
| A page side under 3 or over 14,400 points | `InvalidOperationException` that names the page set and the side, before anything is written |
| A metadata or attachment text whose PDF string is longer than 32,767 bytes | `InvalidOperationException` that names the property, before anything is written |
| A damaged font: a glyph that is used, or one of its components, whose outline is cut short, whose components form a cycle or aren't in the font; and, in a font embedded whole (F-11), a `post` table that is cut short or a `cmap` record that points outside its table | `InvalidDataException` that names the font, from the writer |
| An attachment in PDF/A-2b | `InvalidOperationException` before anything is written. PDF/A-2 allows only attachments that are PDF/A themselves, which the library can't check |
| An attachment in PDF/A-3b with neither a date of its own nor a creation date of the document | `InvalidOperationException` that names it, before anything is written. ISO 32000-2 (tables 44 and 45) asks for the date of a file that is associated with the document. veraPDF has no rule for it |
| More than 8,388,607 objects | `InvalidOperationException` from the writer |

The missing-character error is thrown where the render pass finds it, so `Save(Stream)` may have written part of the file by then, as L-11 says. It looks at the lines a page is about to draw, so it names the page the character is on, and it replaces the diagnostic. A substituted face stays a diagnostic, because it draws every character.

A font is checked when its objects are written, at the end, so `Save(Stream)` has written the pages by then. Without a conformance, a damaged font is written as before. An outline is checked for its length only: its coordinates are still not interpreted (F-05). veraPDF doesn't notice a damaged outline.

**Two limits of PDF/A that nothing has to be refused for.** Every document, conforming or not, keeps them:

- **A string holds at most 32,767 bytes.** A run of more than 16,383 glyphs is written as several strings, which draw the same.
- **An integer holds 32 bits.** A whole number past them is written as a real, with `.0`.

### E-05 Attachments

An attachment works in any document, and in PDF/A-3b. Its objects are written at the end, after the metadata and the output intent and before the catalog, in the order of the calls, an e-invoice's XML first. The metadata comes first because an attached PDF can carry an XMP packet of its own, and a tool that scans the file from its start must find the document's.

```text
file:  <</Type /EmbeddedFile /Subtype /text#2Fxml /Params <</Size 381375 /ModDate (D:…)>> …>> stream
spec:  <</Type /Filespec /F (factur-x.xml) /UF (factur-x.xml) /Desc (…)
         /AFRelationship /Alternative /EF <</F file /UF file>>>>
catalog: /Names <</EmbeddedFiles <</Names [(factur-x.xml) spec]>>>>  /AF [spec]
```

- **File name.** It is a name, not a path. 1 to 255 characters, with none of `/ \ : * ? " < > |`, no control character and no half of a surrogate pair, and it isn't `.` or `..`. Two attachments of one document can't have the same name, compared ordinally without case. `/UF` is the name as a text string. `/F` is the same, with each character (Unicode code point) outside printable ASCII replaced by `_`.
- **Content** is copied at the call, so a caller can use one buffer for several files, and written as given, compressed like other streams. It can be empty, and then has no filter: .NET compresses nothing to nothing, which isn't zlib data.
- **MIME type.** `application/octet-stream` unless set. It is two names joined by a slash, each of ASCII letters, digits and `. + - _`, with at most 127 characters in all, in every document. RFC 9110 allows more characters, which veraPDF refuses and no type in use has, and a PDF name ends at 127 bytes.
- **Relationship.** `Unspecified` unless set.
- **Modification date.** The one set, or else the document's creation date, or else none (deterministic mode without a creation date). PDF/A-3b needs one (E-04).
- **The name tree** is one node, and its keys are ASCII. ISO 32000 sorts them by their bytes and qpdf by the text they stand for, and only in ASCII both are the same. A name in printable ASCII is its own key, so tools that look up `factur-x.xml` find it. Any other name's key is its `/F`, with `-2`, `-3` and so on if that is taken. Viewers show `/UF`.
- **The list is taken once,** when the compose callback has returned. A file that is attached later, such as by a diagnostic's handler, isn't written.

A wrong argument throws `ArgumentException` at the call.

### E-06 The e-invoice

`EInvoice(xml)` reads the profile from the XML, attaches the XML and adds the Factur-X metadata.

**Reading the profile.** It reads `rsm:CrossIndustryInvoice / rsm:ExchangedDocumentContext / ram:GuidelineSpecifiedDocumentContextParameter / ram:ID`, in the UN/CEFACT `:100` namespaces, and compares its text with the table below. Everything else throws `ArgumentException` at the call, with the guideline found or the reason. The file may only name a profile that every reader of it finds, so this is strict:

- **The guideline is exact,** without white space around it. Mustang refuses such an identifier.
- **It is one piece:** a text, or one CDATA section. Readers don't agree on an identifier with a comment, a processing instruction or an element in it, or with text beside a CDATA section: factur-x takes the first piece, and Mustang the last.
- **There is one.** With two, one of them would contradict the file.
- **The whole XML is well-formed,** and not only up to the guideline. XML that is cut short would be embedded without an error otherwise. Where .NET's reader is more lenient than others, the library isn't: a version other than exactly `1.0`, a UTF-8 character cut at the end, and an element with the prefix `xmlns` are refused.
- **The encoding is UTF-8, US-ASCII or ISO-8859-1,** and without a declaration UTF-8. Mustang can't read UTF-16, and which other encodings .NET reads depends on what the application has registered.
- **No DTD,** nothing is resolved, and messages are cut after 200 characters of what the XML says. The exception has no inner exception, whose message could be as long as the XML.

| Guideline identifier | `fx:ConformanceLevel` | `/AFRelationship` |
| --- | --- | --- |
| `urn:factur-x.eu:1p0:minimum` | `MINIMUM` | `Data` |
| `urn:factur-x.eu:1p0:basicwl` | `BASIC WL` | `Data` |
| `urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic` | `BASIC` | `Alternative` |
| `urn:cen.eu:en16931:2017` | `EN 16931` | `Alternative` |
| `urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended` | `EXTENDED` | `Alternative` |

MINIMUM and BASIC WL don't count as e-invoices in Germany: the finance ministry's letter of 15 October 2024 excludes them. The documentation of `EInvoice` says so.

**The attachment.** File name `factur-x.xml`, MIME type `text/xml`, description `Factur-X invoice`, the relationship above. The bytes are the caller's, unchanged.

**The XMP properties,** in the namespace `urn:factur-x:pdfa:CrossIndustryDocument:invoice:1p0#` with the prefix `fx`: `DocumentType` is `INVOICE`, `DocumentFileName` is `factur-x.xml`, `Version` is `1.0`, and `ConformanceLevel` is the table's. The PDF/A extension schema that describes the four follows them, as PDF/A requires.

**Conformance.** An e-invoice is PDF/A-3b. With the conformance at `None`, its default, the file becomes `PdfA3b`. With `PdfA2b`, `Save` throws `InvalidOperationException` before anything is written. An e-invoice has no date of its own, so without a creation date of the document the rule of E-04 refuses it, with a message that names the e-invoice.

**One per document.** A second `EInvoice` call throws `InvalidOperationException`. So does an attachment named `factur-x.xml`, `zugferd-invoice.xml`, `xrechnung.xml` or `order-x.xml` beside an e-invoice, without case and whichever call comes second: Mustang looks for the XML by all four names and takes the last it finds. Without an e-invoice the names are free. The documentation of `EInvoice` advises against attaching a second invoice's XML under any name, because factur-x takes the first it finds. A call that throws changes nothing, and can be repeated.

**Taken once.** The profile is read from the copy of the bytes that is attached. Profile and attachments are taken when the compose callback has returned, so a diagnostic's handler can't add an e-invoice while the document is written.

**Where these values come from.** ZUGFeRD 2.5.2 / Factur-X 1.09.2, in force since 1 September 2026, is published behind a download form, so the values were taken from two independent implementations that agree: `factur-x` 7.10 (19 November 2026) and Mustang 2.26.0 (25 August 2026). Before 0.2.0 is released, they are compared with the specification itself, and the release index records it.

### E-07 Deterministic mode

Nothing new depends on time, platform or order: the XMP packet, the profile and the attachments are functions of the document and its settings. Without a creation date, deterministic mode writes no `xmp:CreateDate` and no `/ModDate` of its own, so PDF/A-3b then refuses an attachment without a date (E-04).

### E-08 Order of checks

`Save` runs the compose callback, then checks the settings that depend on each other (E-04, E-06), then opens the writer. An error in any of these leaves the caller's stream untouched.

### E-09 Independent checks

The test project gets two helpers, in the manner of P0 D-11:

| Helper | Runs | Passes when |
| --- | --- | --- |
| `VeraPdf.Check(path, flavour)` | veraPDF 1.28.2, `--flavour 2b` or `3b`, with its XML report | The report says compliant, with no failed rule and at least one passed check |
| `Mustang.Check(path, xml)` | Mustang-CLI 2.26.0, `--action validate --no-notices --disable-file-logging`, then `--action extract` | Its report has exactly three `summary` elements, the PDF's, the XML's and the whole, and each is `valid`; and the XML it extracts is the caller's, byte for byte. With a second invoice of the same profile in the file, all three are `valid` and the profile is right, while Mustang read the other invoice: only the extraction shows it. Its exit code isn't looked at: it was 0 for a file whose PDF part it called invalid |

- **Finding them.** Both are Java programs. `MAVIRAY_PDF_VERAPDF` and `MAVIRAY_PDF_MUSTANG` name their jars, and `java` comes from `JAVA_HOME` or the path. What is missing skips the check, or fails it when `MAVIRAY_PDF_REQUIRE_VALIDATORS` is `true`.
- **Self-tests** prove that each helper fails a broken file: no XMP metadata, no output intent, a missing `/AFRelationship`; a wrong total in the XML, a `ConformanceLevel` that isn't one, no Factur-X metadata, no XML, the XML of another invoice.
- **CI.** Before the tests, `build.yml` and `publish-nuget.yml` run the composite action `.github/actions/install-java-validators`, which downloads both jars from Maven Central and checks their SHA-256. The pins are there once. They run on the Java 21 the runner image has (`JAVA_HOME_21_X64`).
  - `greenfield-apps-1.28.2.jar`: `687d4d8bcfec48c9f7e931cf78ed061f1eeccfba55d4cdc000ba9b4d8aa46ce6`
  - `Mustang-CLI-2.26.0.jar`: `42d7868cb68264874a7b8cab4c3587b03b23ccc7cd72373da917f66758bb9736`
- **What no tool checks,** so our own tests do: XMP against the Info dictionary; the profile in the XMP against the XML, and its relationship; a character drawn as `.notdef`.
- `CONTRIBUTING.md` says how to get the two jars. veraPDF is under GPL 3 or MPL 2, and Mustang under Apache 2.0. Neither is part of a package.

On the prototype, veraPDF takes 1.3 seconds a file and Mustang 4.

*2026-12-13: [E-12](#e-12-where-ci-takes-the-jars-from) replaces where CI takes the jars from, above. The pins and the checks stay.*

### E-10 E-invoice gate

A second gate test writes the driving invoice as an e-invoice: the document of L-17 with `EInvoice` added, and XML of the EN 16931 profile that a test helper makes from the same data. The helper is test code, not a product. The invoice's data gains what the XML needs, such as country codes and unit codes, and its ten pages stay as they are.

**It passes when:**
- veraPDF accepts it as PDF/A-3b, and Mustang accepts it;
- `qpdf --check` reports no errors;
- `pdfdetach` lists one file, `factur-x.xml`, and the bytes it saves are the caller's;
- that XML says what the pages print: number, date, parties, VAT number and IBAN; each of the 385 lines, by its position, description, quantity, unit, price, rate and amount; and the totals, 122.279,80 € net and 144.918,16 € gross. Between the headings and the footer the pages print nothing else. The delivery date and the payment terms are in the XML only;
- it has 10 pages, and each page's render is pixel for pixel the plain invoice's;
- everything in the file up to the metadata is byte for byte the plain invoice's, and the Info dictionary, the metadata, the catalog and the trailer differ only by what an e-invoice adds. A render doesn't show a crop box, a text that isn't drawn or a lost property;
- each font maps a space to U+0020. `pdftotext` makes the spaces from the gaps, so no check of the text shows it;
- every check of L-17 on the text holds;
- in deterministic mode, writing it twice gives identical bytes.

**The viewer checklist** gains the e-invoice file. In Acrobat: it opens without a message, shows the PDF/A notice, and lists `factur-x.xml` among its attachments. Saved from there, it has the bytes of the XML beside the file. Whether Acrobat opens it depends on its settings, and is recorded. In Chrome and Firefox: it opens without a message and looks like the plain invoice. Its check by hand joins the 0.2.0 release check.

### E-11 Documentation and delivery

As F-16, T-16 and L-18. The repository's `README.md` gains the e-invoice in its example and its roadmap when 0.2.0 is released. This spec, the release's index and the design document's amendments (draft v0.7) ship in one docs pull request.

### E-12 Where CI takes the jars from

Added 2026-12-13, in [#168](https://github.com/Maviray/pdf/issues/168), after Maven Central refused CI's downloads twice in a day. It replaces E-09's source of the jars in CI, which was Maven Central on every run.

- **The jars are kept in the Actions cache,** under a key made from their pins. The pins move to a list next to the install action, `jars.txt`, still once for every workflow. A run takes the jars from the cache of its own pull request or branch, then of the branch a pull request goes into, then of main. Only a run that finds them in none downloads them from Maven Central, and it saves them for the runs after it.
- **develop's cache is kept filled.** The workflow `cache-java-validators.yml` runs the install on each push to develop, so that a pull request's first run finds the jars there. Reading the cache on each push keeps it from expiring, which a cache does after 7 days unread. The publishing run on main fills main's cache the same way.
- **The checks stay.** A jar from the cache is checked against its SHA-256, like a downloaded one. A cached jar that fails the check is downloaded again, with a warning that names the cache entry to delete. A pull request's runs, a fork's included, write only to that pull request's cache.
- **The cache can't fail a run.** When the cache service fails, the restore and the save only warn, and the run downloads the jars.
- **curl retries six times,** which waits about a minute in all, where three retries waited 7 seconds.
- **Why:** on 2026-12-13, Maven Central answered HTTP 429, too many requests, to the first try and the three retries of two CI-record runs, #166's and #167's. Both failed before any test ran. Each was its pull request's second run, after a first that had downloaded the same jars.

## Work items

They run in order, because each builds on the one before.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P2.1** XMP metadata | E-02, E-07 | Each property, when it is written and that it equals the Info dictionary's; characters XML can't hold; the packet's frame; no compression; deterministic bytes | Every generated file carries the packet, and qpdf and poppler read it |
| **P2.2** PDF/A-2b | E-03, E-04, E-08, E-09's veraPDF part. `PdfA3b` ships with it, because without attachments it differs in one digit | The output intent; the profile's bytes; each refusal of E-04; the helper's self-tests | A document with Conformance set passes veraPDF as PDF/A-2b, in CI |
| **P2.3** Attachments and PDF/A-3b | E-05, E-01's attachment names, E-04's rows about attachments | Each argument check; the objects; names outside ASCII; the sorted name tree; dates | A PDF/A-3b file with two attachments passes veraPDF, and `pdfdetach` returns their bytes |
| **P2.4** E-invoices | E-06, E-09's Mustang part | Each profile; each refused XML; the XMP properties and schema; the conformance rules; untouched bytes | An EN 16931 e-invoice passes veraPDF and Mustang |
| **P2.5** E-invoice gate | E-10 | The gate test with every check | The gate test passes in CI, and the checklist describes the file |

## Left to the builder

- Internal type and member names, and which class writes each object.
- How the writer knows that a conformance is set, and where it counts objects and measures names.
- How the render pass turns a missing character into an error, within E-04.
- The helper that makes the test XML, and the extra data it needs, within E-10.
- The exact wording of messages, which plans pin in tests.
