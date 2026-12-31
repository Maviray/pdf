# E-invoices, PDF/A, attachments, metadata and diagnostics

In the samples, `document` is the argument of `Document.Create`'s callback.

## E-invoices: Factur-X and ZUGFeRD

An e-invoice is a PDF/A-3b file with the invoice as XML in it, in the format UN/CEFACT Cross Industry Invoice (CII).
`EInvoice` takes the XML's bytes, attaches them as `factur-x.xml`, writes the metadata that readers look for, and sets
PDF/A-3b.

```csharp
var invoice = Document.Create(document =>
{
    document.EInvoice(xml);
    document.Metadata(metadata => metadata.Title("Invoice 2026-0042").Language("en"));
    document.Page(page =>
    {
        page.Margin(50);
        page.Content().Text("Invoice 2026-0042").FontSize(20);
    });
});
```

**Your code has to do the rest:**

- **Make the XML.** The library reads only its profile, and doesn't make or check the invoice. Make it with your invoicing
  software or a library for CII.
- **Show the same invoice in the pages and in the XML,** from the same data.
- **Check the result** with a validator, such as Mustang for the invoice and veraPDF for PDF/A.

The profile comes from the XML's guideline (BT-24), which must be one of these, exactly:

| Profile | Guideline |
| --- | --- |
| MINIMUM | "urn:factur-x.eu:1p0:minimum" |
| BASIC WL | "urn:factur-x.eu:1p0:basicwl" |
| BASIC | "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic" |
| EN 16931 | "urn:cen.eu:en16931:2017" |
| EXTENDED | "urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended" |

- In Germany, MINIMUM and BASIC WL don't count as e-invoices.
- Another format or guideline, such as UBL or XRechnung's, throws an `ArgumentException`. So does XML that can't be read.
- The rules of PDF/A below apply. Don't set PDF/A-2b beside `EInvoice`: saving throws.
- Other files may be attached too, but no other invoice XML: some readers take the first that they find.

## PDF/A, for the archive

```csharp
document.Settings(settings => settings.Conformance(PdfConformance.PdfA2b));
```

`PdfConformance.PdfA2b` allows no attachments, and `PdfConformance.PdfA3b` does. Both mean that a page looks the same in many
years. Neither makes a document accessible. Saving throws for what PDF/A forbids:

- a character that no font of the style has, with a `LayoutException`: see fallback families in [text.md](text.md);
- a colour from `Color.FromCmyk`, and a CMYK image without a colour profile that can be used;
- in a document that has no date: an e-invoice, or an attachment without a `ModificationDate`.

A document has a date by itself, unless its settings say `Deterministic()`. Then set `CreationDate` in the metadata.

## Attachments

```csharp
document.Attachment("readings.csv", csv, file => file
    .MimeType("text/csv")
    .Description("The meter readings behind the invoice")
    .Relationship(AttachmentRelationship.Data));
```

- Each name can be used once. It is a file name, not a path.
- `AttachmentRelationship` says what the file is to the document: `Data` behind a chart or a table, `Source` that the
  document was made from, `Alternative` for the same content in another form, or `Supplement`.

## Title, author and language

```csharp
document.Metadata(metadata => metadata
    .Title("Annual report 2026")
    .Author("Example Ltd")
    .Subject("Results and outlook")
    .Keywords("report, 2026")
    .Creator("Reporting service")
    .Language("en-GB"));
```

- Viewers show the title in place of the file name.
- **Set the language.** It is also what hyphenation goes by. It is a tag such as `de`, `en-GB` or `pt-BR`.
- `CreationDate` is the time of saving unless set.

## Diagnostics

Some faults don't stop a document. They are reported only to the handler that the settings name, each fault once: a
character that a font lacks, for instance, once per document, however often it stands there.
**Without a handler, nothing tells you.** Set one, and write what it gets to your log.

```csharp
var warnings = new List<Diagnostic>();

var checklist = Document.Create(document =>
{
    document.Settings(settings => settings.OnDiagnostic(warnings.Add));
    document.Page(page => page.Content().Text("Done \u2713"));
});

var pdf = checklist.ToBytes();
```

A `Diagnostic` has a `Kind`, a `Message`, an `ElementPath` such as "Page 1 > Content > Text", and a `PageNumber`.

| `DiagnosticKind` | What happened | What to do |
| --- | --- | --- |
| `MissingGlyph` | A character is drawn as an empty box | Name a fallback family |
| `FontFaceSubstituted` | The family has no such weight or slant, so the nearest was used | Register the font's file |
| `KeepTogetherBroken` | A block that should stay whole is taller than a page | Make it shorter, or let it split |
| `ImagePagesLeftOut` | `Image` drew the first page of several | Use `Tiff` |
| `ImageNotDownsampled` | An image kept all its pixels | Look at the file: it may be damaged or very large |
| `ColorProfileIgnored` | An image's colour profile can't be used | Export the image again |
| `FontFeaturesIgnored` | A table of the font is damaged, so kerning or ligatures are missing | Get another copy of the font |

## The same bytes each time

`Deterministic()` in the settings makes the same document give the same bytes on every machine, for a test that compares files
or for a cache.
