---
name: maviray-pdf
description: >-
  Use when creating or changing PDF documents from C# or .NET code with the
  Maviray.Pdf packages, or adding those packages to a project: an invoice,
  letter, report, contract, certificate or price list, tables that run over
  several pages, headers, footers and page numbers, fonts, images, links, a
  contents page, PDF/A, a Factur-X or ZUGFeRD e-invoice, a web endpoint that
  returns a PDF, code moved from another PDF library, or an error from the
  library such as a LayoutException. Applies even when the request only says
  "export this as PDF" or "add a PDF download" in a project that references
  Maviray.Pdf.
---

# Maviray.Pdf

Maviray.Pdf creates PDF files in C#, on .NET 10, with no native dependencies. You describe a document in a callback, with a
fluent API, and the library lays it out and breaks it into pages. Every type is in the namespace `Maviray.Pdf`.

**Don't guess a name.** The API looks like those of other PDF libraries, and many names differ. Take names from these
pages, and look up the rest in [references/api.md](references/api.md), which lists every public type and member.

This skill describes the latest release. The installed version is in the project's `Directory.Packages.props` or
`.csproj`; for an older one, [references/installing.md](references/installing.md) lists which release brought what.

## Set up

1. **Packages:** `Maviray.Pdf` and `Maviray.Pdf.Fonts.Default`, from a feed that needs a login: see
   [references/installing.md](references/installing.md). Hyphenation, installed fonts and the image formats beyond JPEG
   and PNG are packages of their own.
2. **Fonts:** no font is built in, and any text needs one. Register Noto Sans, the family of the default text style, once,
   when the application starts, with the call below. A second call does nothing.
3. **Output:** `Document.Create(...)`, then `Save(path)`, `Save(stream)` or `ToBytes()`.

```csharp
FontRegistry.Default.RegisterNotoSans();
```

**In a web application,** register the fonts in `Program.cs`, build a document for each request, and return
`Results.File(document.ToBytes(), "application/pdf", "invoice.pdf")`. Saving is safe from many threads. Don't save to
`Response.Body`: the library writes synchronously, which ASP.NET Core refuses unless told otherwise.

## A whole invoice

It needs `using System.Globalization;` and `using Maviray.Pdf;`. The table goes on over as many pages as it needs, with its
header on each.

```csharp
sealed record InvoiceLine(string Item, decimal Quantity, decimal UnitPrice);

sealed record Invoice(string Number, string Customer, IReadOnlyList<InvoiceLine> Lines);

static byte[] CreateInvoice(Invoice invoice)
{
    var culture = CultureInfo.GetCultureInfo("en-GB");
    var net = invoice.Lines.Sum(line => line.Quantity * line.UnitPrice);
    var vat = Math.Round(net * 0.20m, 2, MidpointRounding.AwayFromZero);

    return Document.Create(document =>
    {
        document.Metadata(metadata => metadata.Title($"Invoice {invoice.Number}").Language("en-GB"));
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontSize(10));

            page.Header().PaddingBottom(12).Text($"Invoice {invoice.Number}").FontSize(18).Bold();

            page.Content().Column(column =>
            {
                column.Spacing(12);
                column.Item().Text(invoice.Customer);
                column.Item().Table(table =>
                {
                    table.Columns(columns => columns.Flex().Fixed(70).Fixed(90));
                    table.Header(header =>
                    {
                        header.Cell().BorderBottom(1, Color.Black).Text("Item").Bold();
                        header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Quantity").Bold();
                        header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Amount").Bold();
                    });
                    foreach (var line in invoice.Lines)
                    {
                        table.Cell().PaddingVertical(3).Text(line.Item);
                        table.Cell().PaddingVertical(3).AlignRight().Text(line.Quantity.ToString(culture));
                        table.Cell().PaddingVertical(3).AlignRight().Text(Money(line.Quantity * line.UnitPrice));
                    }
                });
                column.Item().KeepTogether().AlignRight().Width(200).Column(totals =>
                {
                    AddTotal(totals, "Net", net);
                    AddTotal(totals, "VAT 20 %", vat);
                    AddTotal(totals, "Total GBP", net + vat);
                });
            });

            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Page ");
                text.PageNumber();
                text.Span(" of ");
                text.PageCount();
            });
        });
    }).ToBytes();

    string Money(decimal amount) => amount.ToString("N2", culture);

    void AddTotal(ColumnBuilder totals, string label, decimal amount) => totals.Item().Row(row =>
    {
        row.Flex().Text(label);
        row.Auto().Text(Money(amount));
    });
}
```

## The rules behind most surprises

- **A container takes one child.** `Padding`, `Border`, `AlignRight` and the like return a new container inside the one
  before. Calls that return `void`, such as `Column`, `Row`, `Table` and `Image`, and `Text`, end the chain. Put several
  things into the items of a `Column` or a `Row`.
- **A chain reads from the outside in.** `Background(grey).Padding(10)` colours the padding, and
  `Padding(10).Background(grey)` leaves it white. `AlignRight().Width(200)` is a box of 200 at the right.
- **Lengths are in points,** 72 to an inch, unless a `Unit` follows: `Margin(20, Unit.Millimetre)`.
- **A style function returns the new style.** `TextStyle` is immutable: write `style => style.FontSize(10).Bold()`.
- **`Page` adds a page set, not one page.** Its content flows over as many pages as it needs, between a header and a footer
  that repeat. The next `Page` starts on a new page.
- **A table's `Columns` come first,** then `Header`, `Footer` and the cells, from left to right and row by row. There is no
  call for a row.
- **The callback runs again on every save.** Load the data before `Document.Create`.
- **Content that can never fit throws** a `LayoutException` when the document is saved. Its `ElementPath` says where.

## Common mistakes

| The error says | What to do |
| --- | --- |
| "isn't registered, and no family is registered" | Register a font at the start: `FontRegistry.Default.RegisterNotoSans()`. |
| "The registered families are" | Register the family that the style names, or name one of those listed. |
| "a container takes one child" | Two calls used the same container. Chain them, as in `Padding(10).Text("...")`, or use a `Column`. |
| "each slot takes one call" | Call `Content()`, `Header()` and `Footer()` once each, and put a `Column` inside. |
| "call Columns before Cell" | Move `Columns` to the start of the table. |
| "it can never fit" | The element that the message names is larger than its space: change its size, or that of a box around it. An image in a `Height` needs `ImageFit.Contain`. |
| "its fixed and auto items and spacing need" | The row is wider than its space. Turn one item into `Flex`. |
| "is drawn in the document" | A `Link` or a `PageNumberOf` names a place that no `Section` has, or one that isn't drawn. |
| "call ImageFormats.Register() once" | Add `Maviray.Pdf.Images`, and make that call at the start. |
| "PDF/A doesn't allow .notdef" | The font lacks a character. Name a fallback family: `FontFamily("Noto Sans", "...")`. |
| "doesn't allow the CMYK colour" | Use an RGB colour in a PDF/A file. |

| No error, but... | What to do |
| --- | --- |
| an empty box in place of a character | Name a fallback family. A handler for `OnDiagnostic` in the settings reports such faults. |
| a style has no effect | Return the new style: `style => { style.FontSize(12); return style; }` changes nothing. |
| long words aren't hyphenated | Register patterns, and set the document's `Language`. |
| the background leaves out the padding | Call `Background` before `Padding`. |
| part of a box's content is on the next page | `Height` is a height on each page, and what doesn't fit goes on. Let the box grow with `MinHeight(40)`, or make the content fit with `Height(40).ShrinkToFit()`. |
| saving is slow | Move the loading of data out of the callback. |
| two saves differ | A file has a date and an ID of its own. For equal bytes, call `Deterministic()` in the settings. |

## Coming from another PDF library

| Another library | Maviray.Pdf |
| --- | --- |
| `Settings.License` | None: see the licence in [references/installing.md](references/installing.md) |
| `PageSizes.A4` | `PageSize.A4` |
| `RelativeItem(2)`, `ConstantItem(80)`, `AutoItem()` | `Flex(2)`, `Fixed(80)`, `Auto()` |
| `RelativeColumn()`, `ConstantColumn(80)` | `Flex()`, `Fixed(80)` |
| `Cell().ColumnSpan(2)` | `Cell(columnSpan: 2)`; a cell can't be given a row or column of its own |
| `table.Cell().Element(CellStyle)` | `CellStyle(table.Cell())` |
| `CurrentPageNumber()`, `TotalPages()` | `PageNumber()`, `PageCount()` |
| `BeginPageNumberOfSection("x")` | `PageNumberOf("x")` |
| `SectionLink("x")` | `Link("x")` |
| `LineHorizontal(1)`, `LineVertical(1)` | `HorizontalLine`, `VerticalLine`, with a colour |
| `SemiBold()` | `Weight(FontWeight.SemiBold)`, if the font has a file of that weight |
| `Border(1).BorderColor(...)` | `Border(1, color)` |
| `Colors.Blue.Medium` | `Color.FromHex("#1F4E79")`: there is no palette |
| `ShowEntire()`, `EnsureSpace(60)` | `KeepTogether()`, `RequireSpace(60)` |
| `ShowOnce()`, `SkipOnce()` in a header | `ShowWhen(info => info.IsFirst)`, `ShowWhen(info => !info.IsFirst)` |
| `Image(x).FitArea()` | `Image(x, ImageFit.Contain)` |
| `Inlined`, `MultiColumn`, `ScaleToFit()` | `Wrap`, `Columns`, `ShrinkToFit()` |
| `PrimaryLayer()` | `Main()` |
| `IDynamicComponent` | `IPageComponent`, and `Tally` for sums |
| `GeneratePdf(path)`, `GeneratePdf()` | `Save(path)`, `ToBytes()` |
| `Svg`, `GenerateImages`, `DocumentOperation` | None |

## Where to read on

| To... | Read |
| --- | --- |
| set page sizes, place things side by side, build tables, make lists (from 0.15.0), keep blocks on one page, repeat a subtotal, add a watermark | [references/layout.md](references/layout.md) |
| style text, use your own or installed fonts, print symbols a font lacks, justify, hyphenate | [references/text.md](references/text.md) |
| add images (JPEG, PNG, WebP, GIF, BMP, TIFF), make files smaller, draw shapes, use CMYK | [references/images-and-drawing.md](references/images-and-drawing.md) |
| add links, bookmarks, a contents page, or page numbers that restart | [references/navigation.md](references/navigation.md) |
| make an e-invoice or PDF/A, attach files, set the title and language, get warnings, get equal bytes for a test | [references/e-invoices-and-pdf-a.md](references/e-invoices-and-pdf-a.md) |
| add the packages, set up CI, or check a version or the licence | [references/installing.md](references/installing.md) |

**The library can't** convert HTML, read, merge or edit PDF files, draw a PDF as an image, or make form fields,
signatures, encrypted files or tagged PDF (PDF/UA). It can't set right-to-left or complex scripts, such as Arabic and
Hindi, or colour emoji. It has no barcodes or QR codes: make one with another library, and place it as an image or draw it
with `Canvas`. Say so before you start, if the task needs one of these.
