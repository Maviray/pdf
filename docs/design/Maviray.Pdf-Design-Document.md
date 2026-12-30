# Maviray.Pdf — Fully Managed .NET PDF Generation Library

**Design Document · Draft v0.23** · Dec 30, 2026 · Yan Doldonov

## Summary

Maviray.Pdf is a fully managed .NET library that generates PDF documents from C# code through a fluent layout API, in the spirit of QuestPDF. Every layer is written in C#: PDF writer, font parser and subsetter, text layout, image handling and layout engine. It has no native dependencies.

Why fully managed:

- **Runs everywhere .NET runs.** One package covers Windows, Linux and macOS on x64 and ARM64, containers, Azure App Service and Functions, Blazor WebAssembly and Native AOT.
- **Nothing native to ship or patch.** QuestPDF, for comparison, depends on a custom native Skia build per platform.
- **Full control of the output.** File size, determinism, PDF/A and tagged PDF are decided by our own writer, not by a rendering backend.
- **Own IP.** The library can be licensed, sold or open-sourced on any terms.

The trade-off is that we own the hard parts that Skia and HarfBuzz would otherwise provide: font subsetting, text shaping and line breaking. Scope control is therefore the main risk, and the roadmap is built around it.

This is draft v0.23. Draft v0.2 recorded four decisions: the name Maviray.Pdf, a revenue-gated licence, a public source repository, and net10.0 as the only target framework. Draft v0.3 settled the questions that were still open:

- the one document that defines v1;
- API naming, the default unit and a default font;
- when PDF/A-3 and PDF/UA arrive;
- that only the fluent API is public.

Draft v0.4 takes in the [P1 fonts spec](../releases/0.1.0/specs/2026-11-20-p1-fonts-design.md): the PDF writer uses the font engine, a subset gets one glyph per glyph and character, and a subset keeps a fixed list of tables. It also moves Layers out of FR-06 to P2, where the element catalog already had it.

Draft v0.5 takes in the [P1 text spec](../releases/0.1.0/specs/2026-11-23-p1-text-design.md). NFC normalization comes from the library's own implementation, because .NET's depends on ICU. Line metrics come from `OS/2` when the font asks for that, and a word too wide for its line breaks between grapheme clusters. The packages also carry the notice for the Unicode data.

Draft v0.6 takes in the [P1 layout spec](../releases/0.1.0/specs/2026-11-23-p1-layout-design.md). It fixes the public names, which the example below now uses. The layout engine's protocol gets names of its own and `double` lengths. In P1 only the Text element caches, and missing faces aren't synthesized.

Draft v0.7 takes in the [P2 e-invoices spec](../releases/0.2.0/specs/2026-11-30-p2-e-invoices-design.md). P2 ships in several releases, and e-invoices come first, as 0.2.0. Every file carries XMP metadata. The sRGB profile is the library's own, PDF/A refuses a character its font doesn't have, and Mustang joins veraPDF in CI.

Draft v0.8 takes in the [P2 tables spec](../releases/0.3.0/specs/2026-12-02-p2-tables-design.md). Release 0.3.0 carries tables and keep-together, and images follow as 0.4.0. ShowEntire and EnsureSpace get names of our own, `KeepTogether` and `RequireSpace`. Rows that a row span holds together move to the next page whole, and content taller than a page is split where nothing else could be placed, with a diagnostic.

Draft v0.9 takes in the [P2 images spec](../releases/0.4.0/specs/2026-12-03-p2-images-design.md). Release 0.4.0 carries images and the fuzzing of the parsers. The fit modes get names of our own, `Width`, `Contain` and `Stretch`. A JPEG passes through without its metadata, and every CMYK JPEG is read as inverted. A PNG over a size limit is refused, and fuzzing runs in CI on every change to a parser.

Draft v0.10 takes in the [P2 composition spec](../releases/0.5.0/specs/2026-12-03-p2-composition-design.md). Release 0.5.0 carries components, page conditions, tallies and layers. The page conditions get one name of our own, `ShowWhen`, in place of ShowOnce, SkipOnce and ShowIf, and the primary layer becomes the main layer. A page component is composed again for each page, from a `PageInfo`, and the layout passes settle the last page of each set and the tallies as they settle the page count.

Draft v0.11 takes in the [P2 text, canvas and rendering spec](../releases/0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md). Release 0.6.0 completes P2. Justified text spreads a line between its words, and a paragraph that splits keeps two lines on each side of the break unless it sets other counts. A style names its fallback families with `FontFamily`, each grapheme cluster comes from the first family that covers it, and the first family alone sets the line metrics. The `Canvas` element records its drawing through fluent builders, clips it to its box, and gives each fill and stroke its own opacity. The rendering checks compare every page of every gate document with renders approved under the renderers, packages and platform CI pins.

Draft v0.12 adds to the roadmap what QuestPDF offers and this document didn't plan, at the maintainer's request of 2026-12-05 (FR-26 to FR-38). P3 gains transformations, multi-column and inline flow, page layers and pages that grow with their content, rounded corners and shadows, richer paragraphs and spans, page numbers per section, and the system fonts package. P4 gains image downsampling and more image formats, and P5 colour fonts and emoji. A new phase, P6, holds operations on existing PDFs and output as images, SVG and XPS. Each is a separate package, so the core stays small and free of native code.

Draft v0.13 takes in the [P3 kerning, ligatures and benchmarks spec](../releases/0.7.0/specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md). Release 0.7.0 starts P3, whose releases follow the order the maintainer chose. Text is kerned from GPOS or the legacy `kern` table, and ligated from GSUB's `liga`, by default, with a switch for each, and a ligature copies out as its letters. A font's layout tables are read on first use, and a damaged one is ignored with a diagnostic. The benchmarks compare the library with PDFsharp/MigraDoc only, release 0.7.0 measures the baseline the performance targets come from, and CI guards allocations.

Draft v0.14 records P3's performance targets, proposed from release 0.7.0's [benchmark run after shaping](../qa/reports/2026-12-06-benchmark-run-after-shaping.md) and approved by the maintainer with the merge of its gate's pull request (P3 kerning, ligatures and benchmarks spec, BM-03).

Draft v0.15 takes in the [P3 links, bookmarks, contents and page numbering spec](../releases/0.8.0/specs/2026-12-07-p3-navigation-design.md). Release 0.8.0 marks named places with `Section`, and makes any container or span a link to one of them or to a web address. A heading, marked once with `Heading`, makes a nested bookmark and an entry in a ready-made contents page, with dot leaders and page numbers that the layout passes settle. A page set can restart the page numbers, in Roman numerals or letters, and the file's page labels agree. A document that uses none of it doesn't change.

Draft v0.16 takes in the [P3 hyphenation, paragraphs and spans spec](../releases/0.9.0/specs/2026-12-08-p3-hyphenation-paragraphs-spans-design.md). Release 0.9.0 hyphenates text in German, English, Russian and Turkish, from patterns in a package of their own, and splits a word only when it doesn't fit. One text can have spaced and indented paragraphs, a limit on its lines that ends in an ellipsis, and elements set in its lines as words. A span can be superscript or subscript, have a background, and be underlined or struck through in five styles and its own colour. A document that uses none of it doesn't change.

Draft v0.17 takes in the [P3 transformations and layouts spec](../releases/0.10.0/specs/2026-12-14-p3-transformations-layouts-design.md). Release 0.10.0 rotates content by any angle as it is drawn, and turns, scales, flips, moves, shrinks it to fit, or holds it to an aspect ratio, with its links and bookmarks following. `CornerRadius` rounds borders and backgrounds and clips what they hold, and `Shadow` casts a blurred shadow through a greyscale mask. A page set gains a background and a foreground over the whole page, and pages as tall as their content. Content flows through columns, which fill in turn, and items wrap from line to line. A document that uses none of it doesn't change.

Draft v0.18 takes in the [P3 CFF fonts, collections and system fonts spec](../releases/0.11.0/specs/2026-12-17-p3-cff-collections-system-fonts-design.md). Release 0.11.0 reads OpenType fonts with CFF outlines, and embeds them as CID-keyed subsets, each glyph with the subroutines it calls written into it. A face of a TrueType or OpenType collection registers by its index, and `FontRegistry.ReadFaces` lists a file's faces. The `Maviray.Pdf.Fonts.System` package reads the standard font folders of Windows, macOS and Linux, in managed code, and registers an installed family by its name. Release 0.11.0 also checks P3's gate. A document that uses none of it doesn't change.

Draft v0.19 records P3's gate as met, by release 0.11.0's [benchmark run](../qa/reports/2026-12-20-benchmark-run.md) of 2026-12-20 on the maintainer's development machine (P3 CFF fonts, collections and system fonts spec, RG-03). Each of the four scenarios meets its three targets: its mean time and file size in the run, and its allocations in CI's guard on the same code. The table's time is the closest, 9% under its target.

Draft v0.20 takes in the [P4 object streams, colour profiles and CMYK spec](../releases/0.12.0/specs/2026-12-21-p4-object-streams-colour-design.md), and P4's order, which the maintainer chose on 2026-12-21. Release 0.12.0 adds a setting that packs a file's small objects into object streams, indexed by a cross-reference stream, off by default. The ICC profile a JPEG or PNG carries reaches the PDF, so PDF/A accepts a CMYK JPEG that has one. `Color.FromCmyk` gives CMYK colours, in percent, which PDF/A refuses. A document that uses none of it doesn't change.

Draft v0.21 takes in the [P4 image downsampling spec](../releases/0.13.0/specs/2026-12-24-p4-image-downsampling-design.md). Release 0.13.0 adds a setting, off unless set, that scales down each image drawn at more than 1.5 times a target resolution, once, to the largest size its draws need. A JPEG is decoded and encoded again as a JPEG, by a decoder and an encoder of the library's own, and a PNG stays lossless. A colour profile is used only when it has the tags that draw its colours. A document without the setting doesn't change, except an image whose profile lacks those tags.

Draft v0.22 takes in the [P4 image formats spec](../releases/0.14.0/specs/2026-12-27-p4-image-formats-design.md). Release 0.14.0 adds an optional package, `Maviray.Pdf.Images`, whose own decoders read WebP, GIF, BMP and TIFF files. One call at startup switches it on, and `Image` then takes every format. A lossy WebP is written as a JPEG of quality 90, or without loss when the document asks for it, and any page of a TIFF can be drawn. It ends P4, whose gate leaves object streams off unless set. A document that draws only JPEG and PNG files doesn't change.

Draft v0.23 takes in the [P5 accessible PDF spec](../releases/0.15.0/specs/2026-12-30-p5-accessible-pdf-design.md), and opens P5, which ships in several releases. Release 0.15.0 adds a setting, off unless set, that writes tags which say what each part of a document is, and in which order to read it, so that the file conforms to PDF/UA-1. The library works out the tags itself. The caller describes the pictures, and saving fails while something is missing. The release also adds a list element, and gives the hidden colours of a transparent PNG the colour of the pixels next to them, in every document. This draft corrects what earlier ones said about roles: no element has had one until now.

It is the input for the functional specification and, later, the implementation plan. Open questions records every answer, and the questions deferred to the phase that needs them.

## Goals and non-goals

Version 1 targets data-driven business documents in European languages: invoices, reports, contracts, certificates and policy summaries. One of them defines "done": a multi-page German invoice (see Driving document).

**Goals**

1. **Code-first documents.** Documents are composed in C# from data, with reusable components and no templates or markup.
2. **Predictable layout with automatic paging.** Content flows across pages. Headers, footers, page numbers and repeated table headers work without manual breaks.
3. **Correct Unicode text.** Embedded, subsetted fonts cover Latin (including German, Turkish and Azerbaijani), Cyrillic and Greek. Copy, paste and search work in every viewer.
4. **Zero native dependencies.** The library is safe for trimming and Native AOT and runs in Blazor WebAssembly.
5. **Small, standards-conformant output.** Files pass qpdf structure checks, and PDF/A output passes veraPDF.
6. **Fast enough for server batch jobs.** Memory is bounded by the page being written, not by the document. Concrete targets are set after the first benchmark, release 0.7.0's.
7. **Accessible documents.** One setting writes a tagged PDF that conforms to PDF/UA-1, from release 0.15.0, without a break in the API.

**Non-goals for v1**

- HTML or CSS to PDF conversion.
- Reading, editing, merging or splitting existing PDFs. They need a parser of their own, which follows after v1 in a separate package (P6, FR-37).
- Rendering existing PDFs to images, or a viewer. Documents built with the library can be written as images, SVG or XPS after v1, in a separate package (P6, FR-38).
- Complex-script shaping (Arabic, Hebrew right-to-left, Indic). The text pipeline leaves room for it, but it is not built in v1.
- AcroForm fields, form filling and digital signatures.
- A visual (WYSIWYG) designer.
- Creating or validating e-invoice XML (ZUGFeRD, Factur-X, XRechnung). The library embeds the XML that the caller supplies.

## Driving document

One real document defines "done" for P1 and P2: a multi-page invoice in German from a company to its business customers. It is kept in the repository with synthetic data, and the P1 and P2 gates are checked against it.

| Part | Content | What it exercises | Phase |
| --- | --- | --- | --- |
| Header | Seller name and logo, invoice number and date, repeated on every page | Header slot, Row, Image | P1; logo in P2 |
| Addresses | Seller and buyer address blocks side by side | Row, Text | P1 |
| Line items | Position, description, quantity, unit price, VAT rate and amount, over several pages, with the column headings repeated on every page | Automatic paging. In P1 a Column of Rows, with the headings in the page header; from P2 a Table with a repeated header row | P1; Table in P2 |
| Totals | Net amount, VAT per rate and gross amount, never split across pages | Keep-together | P2 |
| Footer | "Seite X von Y", bank details, company registration | Footer slot, page number, total pages | P1 |
| Languages | German throughout; Turkish and Cyrillic names in the buyer data and item descriptions | Subsetting, ToUnicode, text extraction | P1 |
| E-invoice | Factur-X / ZUGFeRD XML from the caller, embedded in a PDF/A-3b file | PDF/A-3b, embedded files, XMP | P2 |

An invoice was chosen over a policy summary because it needs most of P1 and P2: paging, repeated headings, page totals, a logo, keep-together totals and mixed scripts. It also leads straight to e-invoicing. Companies in Germany with more than EUR 800,000 annual turnover must issue structured e-invoices to business customers from January 2027, all companies from 2028, and ZUGFeRD is one of the accepted formats.

## Requirements

There are 35 starting requirements, each with an ID that the spec and the tests can trace, a priority, and the roadmap phase that delivers it. Phases are defined in the Roadmap section.

**Functional**

| ID | Requirement | Priority | Phase |
| --- | --- | --- | --- |
| FR-01 | Fluent C# API that builds a document, its pages and an element tree | Must | P1 |
| FR-02 | Page settings: standard and custom sizes, orientation, margins, page background | Must | P1 |
| FR-03 | Header, content and footer slots; header and footer repeat on every page | Must | P1 |
| FR-04 | Automatic paging: any element tree flows across as many pages as needed | Must | P1 |
| FR-05 | Current page number and total page count inside text | Must | P1 |
| FR-06 | Containers: Column, Row (fixed, relative and auto widths), Padding, Align, Width/Height constraints, Background, Border. Layers follows in P2 | Must | P1 |
| FR-07 | Rich text spans: family, size, weight, italic, colour, underline, strikethrough, letter spacing, line height; left, center, right and justified alignment | Must | P1 (justify P2) |
| FR-08 | Embedded, subsetted TrueType (glyf) fonts with a ToUnicode map | Must | P1 |
| FR-09 | Clear layout errors: content that can never fit throws an exception naming the element path | Must | P1 |
| FR-10 | Document metadata: title, author, subject, keywords, language, creation date | Must | P1 |
| FR-11 | Table: column definitions, repeated header and footer rows, row and column spans, rows that split across pages | Must | P2 |
| FR-12 | Images: JPEG and PNG including transparency; fit modes; one embedded copy per distinct image | Must | P2 |
| FR-13 | Flow controls: KeepTogether, RequireSpace, PageBreak, and ShowWhen on page conditions | Should | P2 |
| FR-14 | Reusable components and per-page dynamic components | Should | P2 |
| FR-15 | Font fallback per character across an ordered family list | Should | P2 |
| FR-16 | Vector drawing: lines, rectangles, rounded corners, paths, dashes, opacity, clipping; a custom canvas element | Should | P2 |
| FR-17 | Kerning and standard ligatures (OpenType GPOS and GSUB) | Should | P3 |
| FR-18 | Hyphenation for German, English, Russian and Turkish | Should | P3 |
| FR-19 | Hyperlinks (external and internal), bookmarks, table of contents with page numbers | Should | P3 |
| FR-20 | OpenType CFF (.otf) fonts | Should | P3 |
| FR-21 | PDF/A-2b and PDF/A-3b, including embedded files such as ZUGFeRD or Factur-X invoice XML | Must | P2 |
| FR-22 | Tagged PDF and PDF/UA-1 conformance, and level A of PDF/A with it | Could | P5 |
| FR-23 | Encryption and permissions (AES-256) | Could | P5 |
| FR-24 | SVG subset | Could | P5 |
| FR-25 | Right-to-left text and complex-script shaping | Could | P5 |
| FR-26 | Transformations: rotate, scale, translate, flip, scale to fit, aspect ratio | Should | P3 |
| FR-27 | Multi-column flow, as in a newspaper, and an inline flow of items that wrap like words | Should | P3 |
| FR-28 | Page layers: a background and a foreground over the whole page, margins included; a page whose height grows with its content, such as a receipt | Should | P3 |
| FR-29 | Rounded corners and shadows on Border and Background | Should | P3 |
| FR-30 | Paragraphs: elements inline in the text, paragraph spacing, first-line indent, and a line limit that ends with an ellipsis | Should | P3 |
| FR-31 | Spans: subscript and superscript, a background colour, and underline and strikethrough styles (dotted, dashed, wavy, double) with colours of their own | Should | P3 |
| FR-32 | Page numbers in other formats, such as Roman numerals, and counted per section | Should | P3 |
| FR-33 | Installed system fonts, found by the `Maviray.Pdf.Fonts.System` package | Could | P3 |
| FR-34 | Images downsampled to a target resolution and compressed again as JPEG | Could | P4 |
| FR-35 | WebP, GIF, BMP and TIFF images, in the optional `Maviray.Pdf.Images` package | Could | P4 |
| FR-36 | Colour fonts and emoji | Could | P5 |
| FR-37 | Operations on existing PDFs: merge, overlay and underlay, select pages, encrypt and decrypt, in a separate package with a managed reader | Could | P6 |
| FR-38 | Output other than PDF: pages as PNG images, SVG and XPS, drawn from the element tree through new canvases, in a separate package | Could | P6 |

**Non-functional**

| ID | Requirement | Priority | Phase |
| --- | --- | --- | --- |
| NFR-01 | Pure managed code: no native libraries, no P/Invoke | Must | P0 |
| NFR-02 | Safe for trimming and Native AOT: no runtime reflection or dynamic code generation | Must | P0 |
| NFR-03 | Targets net10.0, the current long-term support release | Must | P0 |
| NFR-04 | Independent documents can be generated concurrently; loaded fonts are shared read-only | Must | P1 |
| NFR-05 | Memory bounded by the current page: each page is flushed to the output stream when finished | Must | P1 |
| NFR-06 | Output renders correctly in Acrobat, Chrome (PDFium), Firefox (pdf.js), macOS Preview and poppler | Must | P1 |
| NFR-07 | Deterministic mode: the same input and settings produce byte-identical files | Should | P1 |
| NFR-08 | Performance targets per benchmark scenario, fixed after the baseline of release 0.7.0 | Should | P3 |
| NFR-09 | Public API fully covered by XML docs; semantic versioning from 1.0 | Must | P2 |
| NFR-10 | Font and image parsers are fuzz-tested, because they read untrusted input | Must | P2 |

## Architecture

The library is one assembly, `Maviray.Pdf`, organised as five layers and three shared services, each in its own namespace. Dependencies point only downward, so each layer can be tested on its own: the layout engine against a recording canvas, the writer without any layout.

```mermaid
flowchart TD
    api["<b>Fluent API</b> · Maviray.Pdf<br/>Document, Page and IContainer extensions<br/>Builds the element tree, holds no layout logic"]
    tree["<b>Element tree</b> · Maviray.Pdf.Elements<br/>Column, Row, Text, Table, Image and more<br/>Stable internal model behind every front end"]
    layout["<b>Layout engine</b> · Maviray.Pdf.Layout<br/>Measure/Draw protocol and the paging loop<br/>Two passes: layout first, then render"]
    canvas["<b>Canvas (ICanvas)</b> · Maviray.Pdf.Drawing<br/>Drawing API in points, top-left origin<br/>PDF canvas, null canvas, recording canvas"]
    writer["<b>PDF writer</b> · Maviray.Pdf.Writer<br/>Objects, content streams, xref, Flate<br/>Streams each page out as it finishes"]
    text["<b>Text engine</b> · Maviray.Pdf.Text<br/>Itemize, shape, break lines<br/>UAX 14 rules; measures every run"]
    fonts["<b>Font engine</b> · Maviray.Pdf.Fonts<br/>OpenType parse, metrics, cmap<br/>Builds the subset for each font"]
    images["<b>Image codecs</b> · Maviray.Pdf.Imaging<br/>JPEG pass-through, PNG decode<br/>Image streams and SMasks"]

    api --> tree --> layout --> canvas --> writer
    layout --> text --> fonts
    canvas --> fonts
    writer --> fonts
    writer --> images

    style layout stroke-width:3px
```

Arrows run from caller to callee. The canvas is the seam between layout and output: the null canvas serves the layout pass, the recording canvas serves tests, and the PDF canvas produces the file.

**Only the fluent API is public.** The element tree, layout engine, canvas, writer and the three shared services are `internal`. Tests reach them through `InternalsVisibleTo`. A type below the fluent layer becomes public only where the API needs it. The Canvas element of P2 needed none: it records its drawing through fluent builders. P0 therefore ships no public API, and the first public API arrives with P1.

## Public API design

The public API is a thin fluent layer that builds an element tree. The layout engine never sees the fluent descriptors, only the tree. This keeps the API free to evolve, and it lets other front ends (JSON templates, a designer) produce the same tree later.

```csharp
FontRegistry.Default.Register("Inter", File.OpenRead("Inter-Regular.ttf"));
FontRegistry.Default.Register("Inter", File.OpenRead("Inter-Bold.ttf"), FontWeight.Bold);

Document.Create(doc =>
{
    doc.Metadata(m => m.Title("Rechnung 2026-0042").Language("de-DE"));

    doc.Page(page =>
    {
        page.Size(PageSize.A4);
        page.Margin(20, Unit.Millimetre);
        page.DefaultTextStyle(t => t.FontFamily("Inter").FontSize(10));

        page.Header().Row(row =>
        {
            row.Flex().Text("Rechnung").FontSize(20).Bold();
            row.Fixed(120).Image(logoBytes);
        });

        page.Content().PaddingVertical(12).Column(col =>
        {
            col.Spacing(8);
            col.Item().Text(customer.Name).Bold();
            col.Item().Table(table =>
            {
                table.Columns(c => { c.Flex(3); c.Fixed(80); });
                table.Header(h => { h.Cell().Text("Position"); h.Cell().AlignRight().Text("Betrag"); });
                foreach (var line in invoice.Lines)
                {
                    table.Cell().Text(line.Description);
                    table.Cell().AlignRight().Text(line.Amount.ToString("C"));
                }
            });
        });

        page.Footer().AlignCenter().Text(t =>
        {
            t.Span("Seite "); t.PageNumber(); t.Span(" von "); t.PageCount();
        });
    });
}).Save(outputStream);
```

**API principles**

- **Containers chain.** Every modifier is an extension method on `IContainer`. It wraps the child slot and returns the inner `IContainer`, so `.Padding(10).Background(c).Text(...)` reads outside-in.
- **One child per container, many per layout element.** Column, Row, Table and Layers take a descriptor callback; everything else wraps one child.
- **Text has its own descriptor.** `Text(...)` returns a span descriptor for style chaining. `Text(t => ...)` builds rich text from spans, page numbers and links.
- **Components.** `IComponent.Compose(IContainer)` packages reusable blocks such as an address box or a totals table. `IPageComponent.Compose(IContainer, PageInfo)` is composed again for every page it stands on, from what `PageInfo` gives: the page's number and the page count, within the page's numbering, whether it is the first or last page of its set, and the tallies that `Tally(key, amount)` adds up per page.
- **Navigation.** `Section(name)` marks a named place, and `Link(name)` and `Hyperlink(url)` make a container or a span a link to it or to a web address. `Heading(title, level)` makes a bookmark and an entry for `TableOfContents()`. `PageNumberOf(name)` shows a section's page number, and `PageNumbers(format, start)` restarts a page set's numbering (P3 navigation spec, NV-01).
- **Typography.** `Language(tag)` names a span's language, and the patterns registered for it hyphenate the span unless `Hyphenate(false)` says otherwise. `ParagraphSpacing`, `FirstLineIndent`, `MaxLines` and `Inline(alignment)` shape one text, and `Superscript`, `Subscript`, `BackgroundColor` and the styled `Underline` and `Strikethrough` shape a span (P3 hyphenation spec, NA-01).
- **Layout.** `Rotate`, `Translate` and the flips change how an element is drawn, and `TurnLeft`, `TurnRight`, `Scale`, `ShrinkToFit` and `AspectRatio` also how it is laid out. `CornerRadius` and `Shadow` decorate a box. A page's `Background()` and `Foreground()` cover the whole page, and `AutoHeight()` makes each page as tall as its content. `Columns(count, gap)` flows content through columns, and `Wrap` places items as words (P3 transformations and layouts spec, NA-01).
- **Fonts.** `FontRegistry.Register` takes TrueType fonts and, from P3, OpenType fonts with CFF outlines, and a face of a collection by its index. `FontRegistry.ReadFaces` lists a file's faces, and the `Maviray.Pdf.Fonts.System` package's `RegisterSystemFamily(family)` registers an installed family (P3 CFF fonts, collections and system fonts spec, NA-01).
- **Images.** `Image` takes a JPEG or PNG file, as bytes or by its path. From P4, after `ImageFormats.Register()` in the `Maviray.Pdf.Images` package, it takes WebP, GIF, BMP and TIFF files too. The package's `Tiff(data, page)` draws one page of a TIFF, `TiffFile.PageCount(data)` counts them, and `ImagePagesLeftOut` reports the pages that `Image` left out. `ExactPixels()` writes without loss what the package would otherwise compress again as a JPEG, such as a lossy WebP (P4 image formats spec, NA-01 and IF-04).
- **Units.** Points (1/72 inch) are the default in the public API and the only unit inside the library. Every size parameter also has an overload that takes a `Unit`: millimetres, centimetres or inches.
- **Colours.** A `Color` struct for RGB with hex parsing, and from P4 for CMYK, in percent: `Color.FromCmyk(c, m, y, k)`. `IsCmyk` says which kind a colour is, and `R`, `G` and `B`, or `C`, `M`, `Y` and `K`, give its components (P4 object streams, colour profiles and CMYK spec, NA-01).
- **Settings.** Document-level options: PDF version, conformance level, compression level, deterministic mode, layout diagnostics, and from P4 object streams and image downsampling, `DownsampleImages(resolution, quality)`, under which an image that should be scaled but is kept as it is raises `ImageNotDownsampled` (P4 image downsampling spec, NA-01).
- **Accessibility.** From P5, `settings.Accessible()` makes a document a tagged PDF of PDF/UA-1. `Description(text)` says what a picture shows, `Decoration()` marks what a reader should skip, and a table's `RowHeader()` is a cell that names its row. `TableWithoutHeader` and `ContentNotRead` report what a person has to judge (P5 accessible PDF spec, UA-01 to UA-03, AL-01 and TG-05).
- **Output.** `Save(Stream)`, `Save(string path)` and `byte[] ToBytes()`. Generation is synchronous and CPU-bound. An async overload only wraps stream writes.
- **Errors.** Content that can never fit throws `LayoutException` with the element path, for example `Page 3 > Content > Column[2] > Table > Row 14`.

The API shape deliberately resembles QuestPDF so users can migrate easily. Generic layout terms such as Column, Row, Padding, Text and Table stay. Names that are distinctive to QuestPDF get names of our own, for example ShowEntire, EnsureSpace, ShowOnce, SkipOnce, RelativeItem and ConstantItem. The P1 layout spec fixes the public names, and this document uses them. The names of P2 and later elements are still working names, fixed by the spec of their phase. The implementation must be clean-room (see Packaging and licensing).

## Layout engine

The layout engine runs a two-phase protocol. Each element is first measured against the space available, then drawn. Measuring reports whether the element fits fully, fits partly, or does not fit at all. Paging, splitting and keep-together rules all follow from that single contract.

```csharp
public enum Fit { None, Partial, Full }

public readonly record struct Measurement(Fit Fit, double Width, double Height);

public abstract class Element
{
    // Pure: may run many times per page and must not change state.
    public abstract Measurement Measure(Size available, LayoutContext context);

    // Commits: draws what fits and advances the element's cursor.
    public abstract void Draw(Size available, DrawContext context);

    // Restores the initial state before a new generation pass.
    public virtual void Reset() { }

    public virtual IReadOnlyList<Element> Children => [];
}
```

**Contract**

- **Full:** everything remaining fits in the returned width and height.
- **Partial:** part fits. `Draw` renders that part, and the rest continues on the next page.
- **None:** nothing fits here, so the parent moves the element to the next page.
- `Measure` has no side effects and gives the same answer for the same state and size. That is what makes caching safe.
- A returned size never exceeds the available size.
- After a Partial, `Draw` must consume at least one unit (a line, a row, a child). Otherwise the engine stops with a no-progress error rather than looping forever.

**Generation passes**

1. **Layout pass.** Runs the paging loop against a null canvas. It counts pages, and records the pages of sections and headings for tables of contents and `PageNumberOf` spans. No text encoding or image work is done. When a page count shows in the text, the layout pass repeats until it ends with the count it showed, at most three times (P1 layout spec, L-04). With page components or page conditions, it repeats until it ends with the page count, the last page of each set and the tallies it was given, at most four times (P2 composition spec, CO-04). With a table of contents or a `PageNumberOf` span, it also repeats until it ends with the headings and the pages of sections and headings it was given, within the same four (P3 navigation spec, TC-02).
2. **Reset.** Calls `Reset` on the whole tree.
3. **Render pass.** Runs the loop again against the PDF canvas, with page totals and positions now known.

If the tree uses no total-pages span, page component, page condition, table of contents or `PageNumberOf` span, the layout pass is skipped. A link needs none: it points at a named destination, which is resolved when the file closes.

```mermaid
flowchart LR
    begin[Begin page] --> measure[Measure content] --> fits{Fits?}
    fits -- yes --> draw[Draw, flush page]
    fits -- "no, even on a fresh page" --> ex[[Throw LayoutException]]
    draw -- no progress --> ex
    draw --> done{All drawn?}
    done -- "no, next page" --> begin
    done -- yes --> complete([Pass complete])
```

A page that ends with a partial fit loops back for the next page. Content that cannot fit even on an empty page, or a draw that consumes nothing, stops the pass with a `LayoutException`.

**Page structure.** The page element measures the header and footer first. Both must fit fully on every page, and both are reset after each page so they repeat. The content slot gets the height that remains. The footer is drawn against the bottom margin. From P3, a page's background and foreground layers cover the whole page, margins included, and are drawn under and over the rest. With `AutoHeight()`, the page size's height is a maximum, and each page is as tall as its margins, header, content and footer need (P3 transformations and layouts spec, PG-01 and PG-02).

**Element catalog**

| Element | Role | Across pages | Phase |
| --- | --- | --- | --- |
| Column | Stacks children vertically with spacing | Splits between and inside children | P1 |
| Row | Places children side by side with fixed, relative or auto widths | Each cell continues on its own | P1 |
| Padding, Align, Width, Height, Min/MaxHeight | Constrain or position one child | Follows the child | P1 |
| Background, Border | Decorate the space given to the child | Drawn on every page part | P1 |
| Text | Rich text: paragraphs, hyphenation, and elements inline in its lines | Splits by line | P1 |
| Line | Horizontal or vertical rule | Never splits | P1 |
| PageBreak | Forces the rest onto a new page | Forces a split | P1 |
| Table | Grid with header and footer rows and spans | Splits between rows; a tall row splits inside; rows that a row span holds together move whole | P2 |
| Image | Raster image with a fit mode | Never splits; moves to the next page | P2 |
| Layers | Stacks layers in z-order (watermarks, backgrounds) | The main layer drives paging; the others repeat on each of its pages | P2 |
| KeepTogether, RequireSpace | Keep content together, or require minimum space | Turns a partial fit into None | P2 |
| ShowWhen | Shows its child only on the pages a condition picks | Follows the child; in the content flow, decided where the child starts | P2 |
| Page component | Content composed again for each page it stands on | Kept on one page | P2 |
| Tally | Adds an amount to the tally of the page its child is drawn on | Follows the child | P2 |
| Canvas | User-drawn vector content of a fixed size, clipped to its box | Never splits; moves to the next page | P2 |
| Section, Heading | A named place for links and page numbers; a heading's title and level for bookmarks and contents | Follows the child | P3 |
| Link, Hyperlink | A clickable area over the child, to a section or a web address | Follows the child | P3 |
| TableOfContents | The headings, with dot leaders and page numbers, each a link | Splits between entries | P3 |
| Rotate, Translate, FlipHorizontal, FlipVertical | Draw the child turned, moved or mirrored, in its own place | Follows the child | P3 |
| TurnLeft, TurnRight, ShrinkToFit | Lay the child out turned a quarter, or scaled down to fit whole | Never splits; moves to the next page | P3 |
| Scale, AspectRatio | Lay the child out scaled, or in a box of a fixed ratio | Follows the child | P3 |
| CornerRadius, Shadow | Round the borders and backgrounds inside, and clip the content; cast a blurred shadow that takes no space | Drawn on every page part | P3 |
| Columns | Flows its child through columns, each filled in turn | Continues in the first column of the next page | P3 |
| Wrap | Places items left to right, wrapping from line to line, as words | Splits between lines | P3 |
| List | Items below each other, each with a bullet, a number or a letter beside it | Splits between and inside items; the marker stays with its item's first line | P5 |
| Description, Decoration | What a screen reader says in place of the child, or that it skips the child | Follows the child | P5 |

**Key algorithms**

- **Column** measures children from its cursor, adds their heights, and stops at the first Partial or None. Spacing is added only between items on the same page. It returns None only when its first remaining child does.
- **Row** resolves widths in order: constant, then auto (the child measured at unlimited width), then relative shares of the rest. Its height is the tallest unfinished cell. If any cell wraps, the whole row wraps. A cell that finished on an earlier page draws nothing on later pages.
- **Text** lays out lines once per width and caches them. Measuring counts how many lines from the cursor fit; zero lines means None.
- **Impossible content.** An element that wraps on a fresh, empty page can never fit, so the engine throws `LayoutException`. Where a page can place nothing, KeepTogether and RequireSpace are relaxed for that page, one at a time and the one that can't fit first. So content taller than a page splits, with a diagnostic, and a group inside it that fits a page still moves on whole (P2 tables spec, TB-08 and TB-12).

**Caching and diagnostics.** In P1 only the Text element caches: it keeps its line layout per width. Caching other measure results waits for the P3 benchmarks. A debug mode draws element bounds and names on the page. Every layout exception reports the element path, the available size and the requested size.

## Text and typography

Text is the largest engineering cost in a fully managed library, so v1 limits itself to scripts that need no contextual shaping: Latin, Cyrillic and Greek. The pipeline has separate stages so that kerning, ligatures and complex scripts can be added later without changing the layout engine.

**Pipeline**

1. **Normalize.** Input strings are normalized to NFC by the library's own implementation of UAX #15, generated from the Unicode Character Database. .NET's `string.Normalize` isn't used, because it depends on ICU and changes nothing in invariant-globalization mode. The strings are then split into grapheme clusters with `StringInfo`, so a cluster is never broken.
2. **Itemize.** Spans are cut into runs that share one style, one font (after fallback), one script and one direction.
3. **Shape.** Each run maps code points to glyph IDs and advances.
    - v1: `cmap` lookup plus `hmtx` advances.
    - From 0.7.0: standard ligatures from GSUB's `liga`, then pair kerning from GPOS's `kern` or the legacy `kern` table, on runs of one span and one font. Both are on by default, and `Kerning(false)` and `Ligatures(false)` turn them off. A ligature forms only over whole clusters, never where a line can break, and copies out as its letters (P3 kerning, ligatures and benchmarks spec, KL-02).
    - P5: contextual shaping for Arabic and Hebrew behind the same `IShaper` interface.
4. **Break lines.** Break opportunities follow the default rules of Unicode UAX #14 (line breaking). v1 uses greedy filling, and breaks a word too wide for its line between grapheme clusters. Soft hyphens work from P1. From P3, a span in a language whose patterns are registered is hyphenated by Liang's algorithm, at points that no ligature joins, and a word is split only when it doesn't fit. Every forced break but U+2028 ends a paragraph of the text. Optimal Knuth–Plass breaking is a later option.
5. **Lay out lines.** Alignment, letter spacing, baseline and line height. The metrics come from `OS/2`'s typographic values when the font sets `USE_TYPO_METRICS`, and from `hhea` otherwise. Letter spacing, and from P2 justification, position glyphs explicitly with `TJ`, because the PDF word-spacing operator (`Tw`) does not work with two-byte glyph encodings. Justification shares a line's extra width equally among its U+0020 and U+00A0 spaces, and leaves the last line, and a line that ends at a required break, aligned left (P2 text, canvas and rendering spec, TX-02).
6. **Page.** Lines are the unit of splitting across pages. A paragraph that splits leaves at least two lines at the foot of a page and carries at least two to the next, unless it sets other counts with `Orphans` and `Widows` (TX-03).

**Fonts**

- **Registration only.** Fonts are registered from a stream, byte array or file path. The core never scans system fonts; that is a separate optional package. This is what keeps behaviour identical on servers, containers and WebAssembly. From P3, that package, `Maviray.Pdf.Fonts.System`, reads the operating system's standard font folders, and registers a family's faces through the same calls (P3 CFF fonts, collections and system fonts spec, SF-01 to SF-04).
- **Matching.** Family, weight (100 to 900) and style, resolved to the nearest available face with CSS-style weight matching. P1 synthesizes nothing: a missing face falls back to the nearest one and raises a diagnostic. Synthetic bold and italic may follow later.
- **Fallback.** A style names an ordered list of families, `FontFamily(family, fallbacks)`, inherited as one value. Each grapheme cluster comes from the first family that covers it, and the first family alone sets the line metrics and decorations. A cluster no font covers renders as `.notdef` and raises a diagnostic event (TX-04).
- **Parsed once.** A loaded font is immutable and shared across documents and threads. Subset state belongs to each document.
- **Layout tables.** GDEF, GSUB's `liga`, GPOS's `kern` and the legacy `kern` table are read on a font's first use, and kept with it. A table that can't be read is ignored, and a `FontFeaturesIgnored` diagnostic says so (OT-01, KL-03).
- **Outlines and files.** TrueType fonts from P1. From P3, OpenType fonts with CFF outlines, name-keyed or CID-keyed, and a face of a TrueType or OpenType collection (`.ttc`, `.otc`), chosen by its index (P3 CFF fonts, collections and system fonts spec, CF-01 and FC-01).
- **Not in v1:** variable-font instancing, CFF2 outlines and colour fonts. Each throws a clear `NotSupportedException`. Colour fonts and emoji follow in P5 (FR-36).

## Font subsetting and embedding

Every font is embedded as a subset containing only the glyphs the document uses, in a Type 0 font with Identity-H encoding. This is what makes any Unicode character printable and searchable, and it keeps files small.

**Glyph IDs are assigned on first use.** When the PDF canvas first draws a glyph for a character, that pair gets the next subset glyph ID (0 is reserved for `.notdef`). A glyph that stands for two characters, such as a space and a no-break space, gets one ID for each, so each copies out as itself. Content streams are written with those IDs immediately. The subset font is built once at the end, in the same order, so nothing has to be renumbered or rewritten.

**TrueType subset build (P1)**

1. **Closure.** Composite glyphs (`numberOfContours < 0`) pull in their component glyphs, which are appended to the subset.
2. **Rebuild `glyf` and `loca`.** Original glyph data is copied, component indices are remapped to subset IDs, and `loca` uses the long format.
3. **Rebuild metrics.** `hmtx`, `hhea.numberOfHMetrics` and `maxp.numGlyphs` are rewritten for the subset.
4. **Fix `head`.** Set `indexToLocFormat`, recompute table checksums and `checkSumAdjustment`.
5. **Keep hinting.** Copy `cvt `, `fpgm`, `prep` and `gasp` unchanged, and write `post` as format 3. Drop every other table: `cmap`, `name`, `OS/2`, `kern`, GPOS and GSUB, which the PDF does not need, and `hdmx`, `LTSH` and `VDMX`, which would no longer match the glyph count.

**CFF subset build (P3)**

1. **Write subroutines in.** Each used glyph's Type 2 program is copied with the subroutines it calls written into it, with its width set to its `hmtx` advance, and an accented glyph (seac) flattened into one outline.
2. **Rebuild as CID-keyed.** The program is a bare CID-keyed CFF whose glyph `n` is CID `n`. It keeps the source's Font DICTs that its glyphs use, with their Private DICTs and without subroutines, and has no global subroutines. A name-keyed font gets one Font DICT.

**PDF objects per font**

| Object | Key entries | Purpose |
| --- | --- | --- |
| Type 0 font | `/Encoding /Identity-H`, `/DescendantFonts`, `/ToUnicode` | The font the page resources reference |
| CIDFontType2, or CIDFontType0 for a CFF font | `/CIDToGIDMap /Identity`, which a CIDFontType0 doesn't have; `/W` widths in compact ranges | Glyph widths for the viewer |
| FontDescriptor | `/Flags`, `/FontBBox`, `/Ascent`, `/Descent`, `/CapHeight`, `/ItalicAngle`, `/StemV` | Metrics a viewer uses when substituting |
| FontFile2 stream, or FontFile3 for a CFF font | Flate-compressed subset; `/Length1` in FontFile2, `/Subtype /CIDFontType0C` in FontFile3 | The embedded font program |
| ToUnicode CMap | `bfchar`/`bfrange` from glyph ID to UTF-16 | Copy, paste, search and screen readers; a ligature maps to several characters |

**Rules**

- **Subset tag.** The font name is six capital letters, a plus sign and the PostScript name. The tag is derived from a hash of the glyph set, so deterministic mode stays byte-identical.
- **Embedding rights.** `OS/2.fsType` is honoured: restricted-licence fonts are refused, and "no subsetting" fonts are embedded whole.
- **CFF fonts (P3).** OpenType fonts with CFF outlines become CIDFontType0 with a `FontFile3` stream of subtype `CIDFontType0C`, holding a CID-keyed CFF subset with no subroutines. A font that may not be subset keeps all its glyphs, in the same form (P3 CFF fonts, collections and system fonts spec, CF-03 and CF-04).

## PDF writer

The writer streams. Each indirect object goes to the output as soon as it is complete, and only its byte offset is kept for the cross-reference table. A finished page is flushed immediately, so memory stays bounded by one page plus shared resources.

**Object model.** `PdfNull`, `PdfBoolean`, `PdfInteger`, `PdfReal`, `PdfName`, `PdfString` (literal, hex, UTF-16BE text), `PdfArray`, `PdfDictionary`, `PdfStream` and `PdfReference`. Serialization writes directly into a buffered output with no intermediate strings.

**Write order**

1. Header (`%PDF-1.7` plus a binary comment line).
2. Per page: the content stream, then the page dictionary with a reference to the page tree, reserved up front.
3. Shared resources written once at the end: subset fonts, images on first use, or, with downsampling on, at the end, once every size they are drawn at is known, graphics states.
4. Page tree (balanced for large documents), catalog, info dictionary and XMP metadata.
5. Cross-reference table and trailer with `/ID`, or, with object streams on, the last object stream and a cross-reference stream with `/ID`.

**Content streams.** A typed builder emits operators (`q`/`Q`, `cm`, `re`, `f`, `S`, `BT`/`ET`, `Tf`, `Tm`, `TJ`, `Do`, `gs`). It tracks graphics and text state, so redundant colour, font and line-width changes are skipped. Numbers use the invariant culture, at most four decimals and no exponent form.

**Coordinates.** The layout engine works in points with a top-left origin. The PDF canvas converts to PDF's bottom-left origin at the point of drawing, so element code never deals with flipped axes.

**Compression.** Content streams and font programs use FlateDecode through `System.IO.Compression.ZLibStream`, at a configurable level. JPEG images keep their own encoding.

**Versions and structure options**

- PDF 1.7 by default; PDF 2.0 as an opt-in.
- A classic cross-reference table by default. From P4, the `ObjectStreams()` setting packs every object that isn't a stream into object streams of up to 100 objects, each written when it fills, and indexes the file with a cross-reference stream (P4 object streams, colour profiles and CMYK spec, OS-01 and OS-02). It typically shrinks files with many small objects, but readers older than PDF 1.5 can't open them, so it is off unless set, which the maintainer confirmed for P4's gate (P4 image formats spec, OS-03).
- Images are de-duplicated by content hash, and fonts are shared across pages.
- The document ID is random by default and derived from a content hash in deterministic mode.

## Images and vector graphics

Images are passed through in their original encoding wherever PDF allows it. Decoding happens only when it cannot be avoided, which keeps generation fast and avoids quality loss.

| Input | Handling in the PDF | Phase |
| --- | --- | --- |
| JPEG (grey, RGB, CMYK) | Compressed data embedded unchanged as DCTDecode, without the file's metadata (Exif, thumbnails, comments); size and components read from the SOF marker; CMYK, stored inverted, gets a `/Decode` array; EXIF orientation applied as a transform | P2 |
| PNG, no transparency (grey, RGB, palette) | IDAT data embedded as-is with FlateDecode and the PNG predictor (`/Predictor 15`); palettes become an `/Indexed` colour space | P2 |
| PNG with an alpha channel or `tRNS` | Decoded, then split into a colour image and an `/SMask` alpha image, both Flate-compressed. From P5, a pixel that is fully transparent takes the colour of the nearest visible one (P5 accessible PDF spec, IM-13) | P2 |
| PNG, 16-bit or interlaced | 16-bit kept at 16 bits per component; Adam7 interlacing decoded fully | P2 |
| Embedded ICC profile | A JPEG's `APP2` chunks or a PNG's `iCCP` chunk, when its header says it is a profile of the image's colour space, written once as an `ICCBased` colour space. One that can't be used, or whose tag table lacks the tags that draw its colours, is ignored, with a diagnostic. PDF/A accepts a CMYK JPEG with a profile, and refuses one without, because it doesn't match the sRGB OutputIntent (P4 object streams, colour profiles and CMYK spec, IC-01 to IC-05; P4 image downsampling spec, IC-06) | P4 |
| Downsampling, when set | An image drawn at more than 1.5 times the setting's resolution is written once, at the largest size its draws need: a JPEG decoded by the library's own decoder, scaled by an area average and encoded again as a baseline JPEG of the setting's quality; a PNG decoded, scaled and written as a decoded PNG is. One kept smaller as it is, or that can't be decoded within 256 MiB, is written as it is (P4 image downsampling spec, DS-01 to DS-07) | P4 |
| GIF, BMP, lossless WebP, and TIFF without fax or JPEG compression | Read by the `Maviray.Pdf.Images` package, not the core (FR-35). Decoded, and written without loss, with an `/SMask` where a pixel isn't opaque (P4 image formats spec, IF-01 to IF-03) | P4 |
| Lossy WebP | Read by the package. Decoded, and written as a JPEG of quality 90, or without loss with `ExactPixels` (P4 image formats spec, IF-04 and WP-03) | P4 |
| Fax-compressed and JPEG-compressed TIFF pages | Read by the package. Their compressed data goes into the PDF unchanged where one PDF image can hold it. Otherwise the page is made into one image, as Group 4 for fax, and as a JPEG joined from its strips or encoded again (P4 image formats spec, TF-04 and TF-05) | P4 |

**Image options.** Fit modes are `Width`, `Contain` and `Stretch` (P2 images spec, IM-03). An image without a resolution of its own is drawn at 96 pixels to the inch. A PNG whose decoded samples and soft mask take more than 256 MiB is refused. From P4, `DownsampleImages(resolution, quality)` scales large photos down to a target resolution, with the quality 85 unless given, and is off unless set (FR-34; P4 image downsampling spec, NA-01).

**Vector drawing (P2).** The canvas API covers lines, rectangles, rounded rectangles, ellipses and arcs (converted to Bezier curves), and arbitrary paths. It also supports fill and stroke, dashes, caps and joins, opacity through ExtGState, and clipping. Users get it through a `Canvas` element with a fixed size, which records shapes through `CanvasBuilder`, `PathBuilder` and `CanvasShape`, and clips them to its box. Opacity belongs to each fill and stroke; a page that uses it gets a transparency group in RGB (VG-01 to VG-04). Gradients (axial and radial shadings) come later. From P3, a `Shadow` with a blur is drawn through a greyscale mask image, blurred with integers only so its bytes are the same on every platform, and shadows with the same pixels share one mask (P3 transformations and layouts spec, DC-02).

**SVG (P5).** A subset renderer is planned: paths, basic shapes, transforms, groups, fill and stroke. Text in SVG is out of scope at first.

## Document features and conformance

A contents page and `PageNumberOf` spans build on the layout passes, which know the page every section and heading lands on. Links point at named destinations, which the file resolves when it closes, so a link alone needs no layout pass. The conformance profiles mostly constrain what the writer may emit, so they are writer settings, not new elements.

| Feature | How the PDF carries it | Phase |
| --- | --- | --- |
| Metadata | Info dictionary and `/Lang` in P1; an XMP metadata stream in every file from P2 | P1, P2 |
| External hyperlinks | Link annotations with a URI action, `http`, `https`, `mailto` or `tel`, over the element's area on each page, or a span's on each line | P3 |
| Internal links | Link annotations to the named destinations in `/Names /Dests`, one for each Section element | P3 |
| Bookmarks | `/Outlines` tree built from headings, nested by level; `/PageMode /UseOutlines` opens the viewer's panel | P3 |
| Table of contents | Entries from headings, with dot leaders and page numbers settled by the layout passes, each a link | P3 |
| Page labels | `/PageLabels`, with a range for each page set that restarts the numbering, in its format | P3 |
| PDF/A-2b | All fonts embedded (already true), XMP, sRGB OutputIntent with the library's own ICC profile, no encryption, document ID. A character its font doesn't have is an error, and so is a CMYK JPEG without a colour profile and, from P4, a CMYK colour | P2 |
| PDF/A-3b and attachments | Embedded files with `/AFRelationship`, e.g. ZUGFeRD or Factur-X e-invoice XML, and the Factur-X XMP extension schema | P2 |
| Tagged PDF and PDF/UA-1 | When set, a structure tree with marked content (`BDC`/`EMC`), in the order of the document's code. Texts, headings, links, tables, lists and contents pages are tagged by themselves, pictures from their `Description`, and everything else is an artifact. Object streams are on unless switched off (P5 accessible PDF spec, UA-01 and TG-01 to TG-07) | P5 |
| PDF/A-2a and PDF/A-3a | What a document with a PDF/A conformance is written as when it is accessible, e-invoices included (P5 accessible PDF spec, UA-01) | P5 |
| Encryption | AES-256 (revision 6) with user and owner passwords and permissions | P5 |
| Digital signatures | Not planned for v1; reserving signature byte ranges is a later option | Later |

Accessibility arrives with release 0.15.0, the first of P5. Up to 0.14.0 the elements have no roles and the canvas can't mark content, although earlier drafts of this document said so. What helps is there: headings with levels, links, a table's header rows, and the language of a document and of a span. So adding PDF/UA needs no API break. Saving an accessible document fails while something is missing that a program can check, such as a title or a picture's description. It matters for documents that go to consumers, for whom the European Accessibility Act asks for accessible ones.

## Performance, memory and threading

One document is generated on one thread, and many documents can be generated in parallel. Throughput on servers therefore comes from concurrency across documents, not from parallel layout inside one document.

**Memory**

- The streaming writer flushes each page, so peak memory is roughly the largest page plus fonts and unique images.
- Parsers use `Span<T>` and `ReadOnlyMemory<T>` over the original font bytes. Buffers come from `ArrayPool<T>`.
- Hot paths (measure, text layout, content-stream writing) avoid LINQ, boxing and per-glyph allocations.

**CPU**

- Measure results and text line layouts are cached (see Layout engine).
- The layout pass skips glyph encoding and image work. When no total-pages span, page component, page condition, table of contents or `PageNumberOf` span is used, it is skipped entirely.
- Flate compression of finished pages can run on a background worker while layout continues. This is optional and only applies to large documents.

**Threading**

- `FontRegistry` and loaded fonts are immutable after registration and safe to share.
- Per-document state (subset builders, image cache, writer) is never shared.
- No static mutable state outside the registry.

**Benchmarks (BenchmarkDotNet).** Four scenarios set the targets after the baseline that release 0.7.0 measures:

1. A one-page invoice.
2. A 100-page text report with headers, footers and page totals.
3. A table of 5,000 rows across pages.
4. An image-heavy catalogue of 50 pages.

PDFsharp/MigraDoc on the same scenarios is the reference point, measuring time, allocations and file size. QuestPDF isn't one, at the maintainer's decision of 2026-12-06. The scenarios live in `benchmarks/Maviray.Pdf.Benchmarks`, and run on demand on one machine, because shared CI runners are too noisy for timings. CI guards each scenario's allocations against a ceiling instead. Release 0.7.0 measured the baseline and proposed the targets, which the maintainer approved (P3 kerning, ligatures and benchmarks spec, BM-01 to BM-04).

**P3's targets.** P3's gate is met when each scenario meets its three, on the maintainer's development machine for the time, and in CI's allocation guard for the allocations. They come from release 0.7.0's [run after shaping](../qa/reports/2026-12-06-benchmark-run-after-shaping.md): its time plus 25%, its allocation ceiling, CI's figure plus 10%, and its file size plus 10%. P3's gate was met on 2026-12-20, in release 0.11.0's [benchmark run](../qa/reports/2026-12-20-benchmark-run.md).

| Scenario | Mean time | Allocated in one run | File size |
| --- | --- | --- | --- |
| Invoice | 1.12 ms | 1,339,035 bytes | 20,900 bytes |
| Report | 168 ms | 155,738,933 bytes | 355,000 bytes |
| Table | 461 ms | 349,650,779 bytes | 271,000 bytes |
| Catalogue | 1,620 ms | 679,632,360 bytes | 26,600,000 bytes |

## Testing and validation

Every layer is tested on its own, and every generated file is checked by tools we did not write. A PDF that only opens in our own tests proves nothing; it has to pass independent validators and render the same in several viewers.

| Layer | What is checked | How |
| --- | --- | --- |
| PDF objects and writer | Serialization, offsets, xref correctness, and from P4 object streams and cross-reference streams | Unit tests; `qpdf --check` on every generated file in CI, and from P4 every gate file written with object streams on too |
| Font parser | Tables, cmap formats 4 and 12, metrics; from P3, CFF tables and glyph programs, and collections | Unit tests against a corpus of open fonts (Noto, DejaVu, Inter, Roboto), and from P3 CFF fonts and collections of them |
| Font subsetter | Subset loads and matches original glyph outlines and widths, TrueType and, from P3, CFF | Re-parse with our parser and with fontTools (`ttx`) in CI |
| Layout engine | Positions and sizes of every element | A recording canvas captures draw calls; assertions run without any PDF |
| Whole documents | No unintended change in output | Deterministic mode plus snapshot tests (Verify) on the PDF bytes |
| Rendering | Same look across viewers | Every page of every gate document rasterized with pdftoppm and PDFium in CI, and compared to PNGs approved under the renderers, Ubuntu packages and platform CI pins (VR-01 to VR-04). The viewer check covers Acrobat, Firefox and Preview |
| Text engine | NFC normalization and line-break opportunities | Unicode's `NormalizationTest.txt` and `LineBreakTest.txt`, every test, in both globalization modes |
| Text extraction | ToUnicode correctness for German, Turkish, Cyrillic, Greek | `pdftotext` output compared to the source strings |
| Conformance | PDF/A and PDF/UA rules; Factur-X metadata and XML | veraPDF in CI from P2, from P5 also as PDF/UA-1, and Mustang for e-invoices |
| Tags | What a screen reader is given, and in which order | From P5, the tags of the gate's accessible files read back by poppler's `pdfinfo -struct-text`, and compared with ones written by hand |
| Untrusted input | Font and image parsers, and from P4 the JPEG decoder and the `Maviray.Pdf.Images` package's decoders, do not crash or hang | Damage tests in every build; fuzzing with SharpFuzz and libFuzzer on every change to a parser and weekly, its findings replayed in every build. From P4, both also write each JPEG with downsampling on |
| Image codecs | From P4, the JPEG decoder's samples, the encoder's output and downsampled images | Every test JPEG decoded and compared with Pillow; the encoder's output read by Pillow and qpdf; the gate's downsampled images compared with an exact area average of their files; each kind of WebP, GIF, BMP and TIFF file decoded and compared with Pillow, and a lossy WebP's samples with those of libwebp's `dwebp` |
| Platforms | Same output everywhere | CI matrix: Windows, Linux, macOS; x64 and ARM64; Native AOT publish; Blazor WebAssembly smoke test |

A manual check on every release covers the viewers that cannot run in CI: Adobe Acrobat and macOS Preview. Preview needs a Mac, so a release checked without one says in its report that Preview wasn't checked. From P5, the check also covers listening to the accessible gate files in Acrobat Reader on Windows, with the free screen reader NVDA.

## Packaging, platforms and licensing

Maviray.Pdf ships as one core NuGet package with no runtime dependencies. Optional features go in add-on packages so the core stays small and AOT-friendly.

**Packages**

- `Maviray.Pdf`: API, layout, text, fonts, images, PDF writer.
- `Maviray.Pdf.Fonts.System`: optional discovery of installed system fonts, for desktop and server only. It arrives with release 0.11.0 in P3 (FR-33). It reads the standard font folders of Windows, macOS and Linux, in managed code, lists the installed families, and registers a family by its name (P3 CFF fonts, collections and system fonts spec, SF-01 to SF-04).
- `Maviray.Pdf.Fonts.Default`: optional Noto Sans in regular, bold, italic and bold italic, under the SIL Open Font License, with the licence file in the package. A first document then works with zero setup. It arrives with P1.
- `Maviray.Pdf.Hyphenation`: optional hyphenation patterns for German, British and American English, Russian and Turkish: hyph-utf8's files, unchanged, with their MIT, LPPL and permissive notices. It arrives with P3 (FR-18).
- `Maviray.Pdf.Images`: optional decoders for WebP, GIF, BMP and TIFF files, in managed code, which `ImageFormats.Register()` switches on. It arrives with release 0.14.0 in P4 (FR-35; P4 image formats spec, IF-01).
- Later: `Maviray.Pdf.Svg` (P5), and a previewer tool with hot reload (P5).
- After v1, in P6: `Maviray.Pdf.Operations`, which reads existing PDFs with its own managed, fuzzed parser to merge, overlay, select and encrypt them (FR-37), and `Maviray.Pdf.Export`, which draws a document's pages as PNG, SVG or XPS through canvases of its own (FR-38).

Every package carries `THIRD-PARTY-NOTICES.md`. It holds the Unicode License for the Unicode data that the text engine's tables are generated from.

**Publishing.** CI publishes packages to GitHub Packages, in the Maviray organisation's feed, the same as Maviray's other libraries. nuget.org isn't used for now (see Open questions). A merge into `main` publishes a release; a repository admin can publish a pre-release from any branch. Versions follow Semantic Versioning, calculated from git history. [Versions and packages](../versions-and-packages.md) has the details.

**Naming.** Every project, package and namespace sits under `Maviray.Pdf`. The core project is `Maviray.Pdf`, and every other project is `Maviray.Pdf.<Name>`, including tests and benchmarks (for example `Maviray.Pdf.Tests`). Inside the core, each layer has its own namespace (see Architecture).

**Platforms.** The target is net10.0, the current long-term support release. .NET 8 reached end of support on 10 November 2026, and .NET Framework 4.8 (netstandard2.0) is not supported. The core uses no platform APIs beyond the base class library, so every OS, architecture, Native AOT and WebAssembly work by construction.

**Licensing model**

The decision is a revenue-gated licence: free below an annual revenue threshold, and a paid commercial licence above it. The table records the options that were considered.

| Model | Example in the market | Effect |
| --- | --- | --- |
| MIT or Apache 2.0 | PDFsharp | Widest adoption; no direct revenue |
| AGPL plus commercial licence | iText | Free for open source; companies buy to avoid AGPL obligations |
| Free under a revenue threshold, paid above it | QuestPDF | Free for small users; enterprises pay |
| Commercial only | Most component vendors | Revenue from day one; hardest adoption |

The terms are in `LICENSE` (Maviray.Pdf Licence 1.0):

- **Free use.** Organisations with annual gross revenue below EUR 1,000,000, individuals for personal non-commercial use, registered charities and non-profits, and a 30-day evaluation outside production.
- **Commercial licence.** Everyone else. An organisation that crosses the threshold has 90 days after that financial year to switch.
- **Protections.** The library can't be resold or repackaged as a PDF library or hosted PDF-generation service. Only Maviray may publish its source outside GitHub forks.
- **Generated documents.** These carry no restrictions.

Version 1.0 was written without legal review. Each release ships with the licence version it was published under, so a reviewed version can replace 1.0 for later releases.

**Source availability.** The repository is public on GitHub, and the source is available under the Maviray.Pdf Licence, which is not an open-source licence:

- Anyone can read the source and fork it on GitHub. Only Maviray may publish it anywhere else.
- Issues and pull requests from outside contributors are welcome. By contributing, contributors let Maviray use their work under any licence, including commercial ones (licence section 10).
- Every merge into `develop` or `main` needs the maintainer's approval.

Internal engineering material is kept in private repositories and is never committed here.

**Clean-room rule.** QuestPDF's Community License (version 3.0, effective 6 July 2026) is source-available, not open source, and does not grant MIT terms ([source](https://www.questpdf.com/license/community.html)). Maviray.Pdf takes inspiration from its public API and documentation only. Nobody working on Maviray.Pdf reads or ports QuestPDF source code, and design decisions are recorded independently, starting with this document. The licence text is written independently too, not adapted from QuestPDF's.

**Font licences.** Users are responsible for the embedding rights of the fonts they register. The library enforces `OS/2.fsType` (see Font subsetting and embedding).

## Risks and mitigations

Scope is the biggest risk. Each phase therefore ends in a working, usable library, and the roadmap gates keep later features from leaking into earlier phases.

| Risk | Impact | Mitigation |
| --- | --- | --- |
| Feature creep towards full QuestPDF parity | High | v1 is defined by one real document (see Driving document); phase gates; non-goals list; e-invoice XML stays the caller's |
| Solo side project stalls before it is useful | High | P1 is small and usable on its own; dogfood it on a real internal document early |
| Layout engine loops forever or splits content unpredictably | High | Strict measure contract, no-progress detection, element-path errors, recording-canvas tests |
| Text shaping scope grows (complex scripts, variable fonts) | High | v1 limited to Latin, Cyrillic and Greek; `IShaper` seam for later; clear NotSupported errors |
| Viewer incompatibilities (Acrobat, PDFium, pdf.js, Preview) | Medium | Multi-viewer rendering checks from P0; qpdf on every file |
| Font edge cases: CFF, broken tables, odd cmaps | Medium | glyf fonts first, then CFF in P3, with limits on its glyph programs; open-font test corpus; fuzzing |
| Slower than Skia-based libraries | Medium | Benchmarks from release 0.7.0, and an allocation guard in CI; caching; streaming writer; profiling before optimizing |
| IP dispute over similarity to QuestPDF | Medium | Clean-room rule; independent design record; distinct naming where practical |

## Open questions

Every question that blocks P0, P1 or P2 is decided. The two still open are deferred to the release that needs them, and each is answered before that release starts.

- [x] **Driving use case for v1.** Decided: a multi-page German invoice to business customers. See Driving document.
- [x] **Licence model.** Decided: revenue-gated, free below an annual revenue threshold and paid above it. See Packaging and licensing.
- [x] **Licence legal review.** Decided: name the legal entity in the licence once it is formed, and have the licence reviewed before the first commercial licence is sold. Until then, version 1.0 in `LICENSE` stays as written, with "Maviray" as the Licensor.
- [x] **Source availability.** Decided: a public repository, source-available under the Maviray.Pdf Licence, with outside contributions accepted under licence section 10.
- [x] **Public package feed.** Decided for now: GitHub Packages only, in the Maviray feed that Maviray's other libraries use. Outside users need a GitHub token with `read:packages` to install from it, so revisit this before the first commercial release.
- [x] **Product name.** Decided: Maviray.Pdf. Every project, package and namespace sits under it.
- [x] **Target frameworks.** Decided: net10.0 only. .NET 8 reached end of support on 10 November 2026, and netstandard2.0 is not needed.
- [x] **Public surface of P0.** Decided: only the fluent API is public, so the P0 layers are internal and P0 ships no public API. Release 0.1.0 carries P0 and P1 together. See Architecture.
- [x] **PDF/A-3 timing.** Decided: PDF/A-2b and PDF/A-3b move from P4 into P2, because the driving document is a German invoice. The library embeds the XML the caller supplies.
- [x] **Accessibility timing.** Decided: PDF/UA stays in P5 unless a customer needs it earlier. No customer has, and the maintainer made it P5's first release, 0.15.0, on 2026-12-30.
- [ ] **Complex scripts.** Deferred until after v1. The `IShaper` interface keeps all three options open: never, a managed shaper, or an optional HarfBuzz plug-in that gives up "fully managed" for those who opt in.
- [x] **Default font.** Decided: Noto Sans in `Maviray.Pdf.Fonts.Default`, from P1. It covers Latin, Cyrillic and Greek under the SIL Open Font License.
- [x] **API naming.** Decided: keep QuestPDF's shape and its generic layout terms, and give names that are distinctive to QuestPDF names of our own. The functional specification fixes the names. See Public API design.
- [x] **Default unit.** Decided: points, with an overload that takes a `Unit` for every size.
- [x] **Hyphenation languages.** Decided: German (reformed orthography), British and American English, Russian and Turkish, from hyph-utf8's files. Their licences, MIT, LPPL and a permissive notice, allow shipping them unchanged in a package of their own (P3 hyphenation spec, HY-03).
- [ ] **Previewer.** Deferred to its own release in P5. It would be a separate tool, not part of the core package.

## Roadmap

Seven phases take Maviray.Pdf from a spike to a full-featured library. Each phase ends at a gate with a testable criterion. The implementation plan should split each phase into issues and add estimates once the open questions are settled.

| Phase | Scope | Gate |
| --- | --- | --- |
| **P0 · Foundations** | PDF object model and streaming writer; content-stream builder; standard-14 Helvetica text and rectangles. Solution layout and CI with qpdf checks and pdftoppm renders. | Hello-world opens cleanly in Acrobat, Chrome and Firefox; qpdf reports no errors. macOS Preview is checked with release 0.1.0, if a Mac is available |
| **P1 · MVP layout** | Fluent API; page with header, content and footer; metadata; deterministic mode. Column, Row, Padding, Align, Background, Border, Line, PageBreak. Rich text wrapping across pages; TrueType subsetting with ToUnicode; page numbers. The `Maviray.Pdf.Fonts.Default` package. | The driving invoice, built from Columns and Rows, runs to 10 pages; its German, Turkish and Cyrillic text copies out correctly |
| **P2 · Business documents** | Table with repeated headers, spans and split rows; JPEG and PNG images. KeepTogether, RequireSpace, components, font fallback, justified text, vector canvas. PDF/A-2b and 3b with XMP, sRGB OutputIntent and embedded files (ZUGFeRD / Factur-X). Visual regression suite, veraPDF and parser fuzzing in CI; public API documented. | The driving invoice matches its approved renders in every viewer, and its PDF/A-3b version with embedded XML passes veraPDF |
| **P3 · Typography, navigation and layout** | Kerning and ligatures, hyphenation, CFF (.otf) fonts and font collections. Hyperlinks, bookmarks, table of contents; benchmark baseline and targets. Transformations; multi-column and inline flow; page layers and pages that grow with their content; rounded corners and shadows. Inline elements, paragraph spacing and indent, line limits; subscript, superscript, span backgrounds and underline styles; page numbers per section. The `Maviray.Pdf.Fonts.System` package. | Performance targets met on all four benchmark scenarios |
| **P4 · Output and colour** | Cross-reference streams and object streams. ICC profiles embedded from images; CMYK colour. Images downsampled to a target resolution; WebP, GIF, BMP and TIFF decoders. | Every sample passes qpdf and veraPDF with cross-reference and object streams on |
| **P5 · Advanced** | Tagged PDF and PDF/UA, AES-256 encryption, SVG subset. Right-to-left and complex scripts; colour fonts and emoji; previewer tool. | The accessible gate files pass veraPDF's PDF/UA-1 checks, and the maintainer has listened to them |
| **P6 · Existing documents and other outputs** | `Maviray.Pdf.Operations`: a managed, fuzzed reader for existing PDFs; merge, overlay and underlay, select pages, encrypt and decrypt. `Maviray.Pdf.Export`: pages as PNG, SVG and XPS through canvases of its own. | The driving invoice merged with an existing PDF and encrypted passes qpdf, and its PNG pages match its approved renders |

P1 is the first release worth dogfooding. Release 0.1.0 carries P0 and P1 together, because P0 has no public API. P2 ships in several releases. 0.2.0 carries its PDF/A and e-invoice part, which needs no tables or images and has a date: the German e-invoice rules of January 2027. 0.3.0 carries tables and keep-together, 0.4.0 images and the fuzzing of the parsers, 0.5.0 components, page conditions, tallies and layers, and 0.6.0 justified text, widow and orphan control, font fallback, the vector canvas and the rendering checks. P2's gate is checked when its last part, 0.6.0, ships. P3 ships in several releases too, in the order the maintainer chose on 2026-12-06: 0.7.0 the benchmarks, kerning and ligatures; 0.8.0 links, bookmarks, a table of contents and page numbering; 0.9.0 hyphenation and richer paragraphs and spans; 0.10.0 transformations and the new layouts; and 0.11.0 CFF fonts, font collections, the system fonts package and P3's gate. P4 ships in three, in the order the maintainer chose on 2026-12-21: 0.12.0 object streams, colour profiles from images and CMYK colours; 0.13.0 images downsampled to a target resolution; and 0.14.0 the WebP, GIF, BMP and TIFF decoders and P4's gate. P5 ships in several releases as well. 0.15.0 carries accessible PDFs, which the maintainer chose on 2026-12-30, and with them P5's gate. The author proposes AES-256 encryption next, then SVG, right-to-left and complex scripts, colour fonts, and the previewer; the maintainer settles each when its release starts. The phases have no dates yet. Size them after P0, when the real pace of the writer and font work is known.

## References

- [ISO 32000-2:2020 (PDF 2.0) and ISO 14289 (PDF/UA)](https://pdfa.org/sponsored-standards): the core PDF and accessibility standards, free from the PDF Association.
- [OpenType specification 1.9.1, font file structure](https://learn.microsoft.com/en-us/typography/opentype/spec/otff): table directory, checksums and the tables the parser and subsetter handle.
- [UAX #14: Unicode Line Breaking Algorithm](https://www.unicode.org/reports/tr14/): break opportunities for the line breaker.
- [UAX #15: Unicode Normalization Forms](https://www.unicode.org/reports/tr15/) and [UAX #29: Unicode Text Segmentation](https://www.unicode.org/reports/tr29/): NFC and grapheme clusters.
- [Unicode Character Database 16.0.0](https://www.unicode.org/Public/16.0.0/ucd/): the data the text engine's tables are generated from.
- [veraPDF](https://verapdf.org/home/): open-source validator for every PDF/A level and PDF/UA machine checks, used in CI from P2.
- [QuestPDF Community License 3.0](https://www.questpdf.com/license/community.html): the licence terms behind the clean-room rule.
