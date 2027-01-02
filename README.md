# Maviray.Pdf

A fully managed .NET library for generating PDF documents from C# code. You compose documents through a fluent layout API, and every layer is written in C#: the PDF writer, the font parser and subsetter, text layout, image handling and the layout engine.

> **Status: early development.** The published version is [0.14.2](docs/releases/0.14.2/README.md). It fixes layouts whose content could go missing without an error, such as a `ShrinkToFit` in a centred column, and some that failed at a page end. [0.14.1](docs/releases/0.14.1/README.md) added a plugin for Claude Code, whose skill tells an agent how to use the library: see [Claude Code skills](#claude-code-skills). It also removed a faint dark line that viewers could show around a transparent PNG. The API is that of [0.14.0](docs/releases/0.14.0/README.md), the third and last release of phase P4, which added the `Maviray.Pdf.Images` package. It reads WebP, GIF, BMP and TIFF files: after one call of `ImageFormats.Register()`, when the application starts, `Image` takes them as it takes JPEG and PNG files. `Tiff` draws any page of a TIFF, such as a scan of a contract, and `TiffFile.PageCount` counts its pages. A lossy WebP is written as a JPEG, or without loss with the `ExactPixels()` setting. With 0.14.0, P4's gate was met: every sample document passes qpdf with object streams on, and veraPDF where it is PDF/A. [0.13.0](docs/releases/0.13.0/README.md), the second, added the `DownsampleImages` setting, which takes a resolution, such as 150 pixels per inch, and scales down each image drawn at more than 1.5 times that, so a file holds the pixels its pages can show. A JPEG stays a JPEG, decoded and encoded again in C#, and a PNG stays lossless. The setting is off unless set. Since 0.13.0, a colour profile without the tags that draw its colours is ignored, with a diagnostic. [0.12.0](docs/releases/0.12.0/README.md), the first release of P4, added the `ObjectStreams()` setting, which packs a file's small objects into compressed object streams, indexed by a cross-reference stream, and often makes the file smaller. The ICC profile a JPEG or PNG carries is embedded with the image, so a viewer that manages colour draws the image in its own colours, and PDF/A accepts a CMYK JPEG that has one. `Color.FromCmyk` gives text, fills, strokes, borders, backgrounds and shadows a CMYK colour, in percent, written as the values given. PDF/A refuses CMYK colours. [0.11.0](docs/releases/0.11.0/README.md), the fourth and last release of P3, added fonts with CFF outlines, as most `.otf` files have, embedded as subsets of the glyphs a document uses. A face of a font collection, a `.ttc` or `.otc` file, registers by its index, and `FontRegistry.ReadFaces` lists a file's faces. The `Maviray.Pdf.Fonts.System` package finds the fonts installed on Windows, macOS and Linux, and `RegisterSystemFamily` registers an installed family by its name. With 0.11.0, P3's gate was met: the four benchmark scenarios meet their targets for time, allocations and file size. [0.10.0](docs/releases/0.10.0/README.md), the third, added transformations: content can be rotated, turned a quarter left or right, scaled, flipped, moved, shrunk to fit its box, and held to an aspect ratio. `CornerRadius` rounds the corners of borders and backgrounds, and `Shadow` casts a shadow, sharp or blurred. A page set can have a background and a foreground that cover the whole page, and `AutoHeight()` makes each page as tall as its content, up to the page's size. `Columns` flows content through columns, and `Wrap` sets items from line to line, as words are set. [0.9.0](docs/releases/0.9.0/README.md), the second, added hyphenation in German, English, Russian and Turkish: `RegisterDefaultPatterns()`, from the `Maviray.Pdf.Hyphenation` package, registers the patterns, a span's or the document's language picks them, and a word is split only when it doesn't fit whole. One text can hold paragraphs spaced apart and indented on their first lines, be cut to a number of lines that ends in an ellipsis, and set any element in its lines as a word. A span can be superscript or subscript, have a background, and be underlined or struck through in five styles and a colour of its own. [0.8.0](docs/releases/0.8.0/README.md), the first release of P3, took in the work of [0.7.0](docs/releases/0.7.0/README.md), which wasn't published on its own. `Link` and `Hyperlink` make a container or a span a link to a named `Section` or to a web address. `Heading` makes a nested bookmark and an entry in a ready-made contents page, `TableOfContents()`, with dot leaders and page numbers, and `PageNumberOf` prints the number of the page a section is on. `PageNumbers` restarts a page set's numbers in Roman numerals or letters, and the viewer's page box shows the same labels. Text is kerned and ligated by default, and benchmarks compare the library with PDFsharp/MigraDoc, with a guard on its allocations in CI. [0.6.0](docs/releases/0.6.0/README.md) completed phase P2. `Justify()` sets a paragraph flush at both edges, and a paragraph that breaks across pages keeps at least two lines on each side of the break. A style can name fallback families, for the characters its own family lacks. `Canvas` draws lines, rectangles, ellipses, arcs and paths, filled and stroked, with dashes, opacity and clipping. [Justified text, fallback fonts and a canvas](#justified-text-fallback-fonts-and-a-canvas) shows all three. In CI, poppler and PDFium render every page of the gate documents, and each render is compared with one approved before. [0.5.0](docs/releases/0.5.0/README.md) added content that knows the page it lands on: components, conditions on the page, tallies for a running subtotal such as an invoice's `Zwischensumme` and `Übertrag`, and layers for a watermark or a background. [0.4.0](docs/releases/0.4.0/README.md) added JPEG and PNG images: `Image` draws a file's bytes or a file as wide as its space, fitted into a box or stretched to it, with transparency, and Exif orientations turned upright. The parsers of fonts, JPEGs and PNGs are fuzzed. [0.3.0](docs/releases/0.3.0/README.md) added tables, which [A first document](#a-first-document) shows: fixed and flexible columns, header and footer rows on every page, cells that span columns and rows, and rows that split across pages. `KeepTogether` and `RequireSpace` keep content on one page. [0.2.0](docs/releases/0.2.0/README.md) added PDF/A-2b and PDF/A-3b, attached files and e-invoices in the Factur-X / ZUGFeRD format, which [An e-invoice](#an-e-invoice) shows. [0.1.0](docs/releases/0.1.0/README.md), the first with a public API, brought the PDF writer, embedded TrueType fonts, text layout and the fluent layout API. Before 1.0, any release may change the API. The [design document](docs/design/Maviray.Pdf-Design-Document.md) is a draft (v0.22).

## Why fully managed

- **No native dependencies.** One package runs wherever .NET 10 runs: Windows, Linux and macOS on x64 and ARM64, containers, Azure App Service and Functions, Native AOT and Blazor WebAssembly.
- **No runtime package dependencies.** The core uses only the .NET base class library.
- **Full control of the output.** Our own writer decides file size, deterministic output, PDF/A and tagged PDF. No rendering backend gets in the way.
- **Our own IP.** We can license the library on any terms.

The cost is that we own the hard parts a native backend would otherwise supply: font subsetting, text shaping and line breaking. Scope is the main risk, so the roadmap is split into phases that each end in a usable library.

## What v1 covers

Version 1 targets data-driven business documents in European languages: invoices, reports, contracts, certificates and policy summaries.

- Code-first documents built from data, with reusable components and no templates or markup.
- Automatic paging, with repeating headers, footers, page numbers and table headers.
- Embedded, subsetted fonts. Copy, paste and search work for Latin (including German, Turkish and Azerbaijani), Cyrillic and Greek text.
- Tables, images and vector drawing. The core reads JPEG and PNG files, and an add-on package WebP, GIF, BMP and TIFF files.
- Small, standards-conformant files: every file passes `qpdf --check`, and PDF/A output passes veraPDF.
- Memory bounded by the page being written, not by the whole document.

**Not in v1:**

- HTML or CSS conversion.
- Reading, editing, merging or splitting existing PDFs. They follow v1, in a package of their own (P6).
- Rendering existing PDFs to images. Writing a document built with the library as images, SVG or XPS follows v1, in a package of its own (P6).
- Right-to-left and complex scripts (Arabic, Hebrew, Indic).
- Form fields and digital signatures.
- A visual designer.

## Planned API

This is the v1 API as the design document (draft v0.23) describes it. Release 0.14.2 has pages, containers, text, fonts, tables, keep-together, images, PDF/A and e-invoices, which is all the example below uses, and components, page conditions, tallies, layers, justified text, font fallback, the vector canvas, kerning and ligatures, links, bookmarks, contents pages, page numbering, hyphenation, paragraph spacing and indents, line limits, inline elements, span styles, transformations, rounded corners, shadows, page layers, pages as tall as their content, columns, wraps, CFF fonts, font collections, installed fonts, object streams, colour profiles from images, CMYK colours, images scaled down to a target resolution, and WebP, GIF, BMP and TIFF images besides.

```csharp
FontRegistry.Default.Register("Inter", File.OpenRead("Inter-Regular.ttf"));
FontRegistry.Default.Register("Inter", File.OpenRead("Inter-Bold.ttf"), FontWeight.Bold);

Document.Create(doc =>
{
    doc.Metadata(m => m.Title("Invoice 2026-0042").Language("en-GB"));

    doc.Page(page =>
    {
        page.Size(PageSize.A4);
        page.Margin(20, Unit.Millimetre);
        page.DefaultTextStyle(t => t.FontFamily("Inter").FontSize(10));

        page.Header().Row(row =>
        {
            row.Flex().Text("Invoice").FontSize(20).Bold();
            row.Fixed(120).Image(logoBytes);
        });

        page.Content().PaddingVertical(12).Column(col =>
        {
            col.Spacing(8);
            col.Item().Text(customer.Name).Bold();
            col.Item().Table(table =>
            {
                table.Columns(c => { c.Flex(3); c.Fixed(80); });
                table.Header(h => { h.Cell().Text("Item"); h.Cell().AlignRight().Text("Amount"); });
                foreach (var line in invoice.Lines)
                {
                    table.Cell().Text(line.Description);
                    table.Cell().AlignRight().Text(line.Amount.ToString("C"));
                }
            });
        });

        page.Footer().AlignCenter().Text(t =>
        {
            t.Span("Page "); t.PageNumber(); t.Span(" of "); t.PageCount();
        });
    });
}).Save(outputStream);
```

## Architecture

The library is one assembly, `Maviray.Pdf`, organised in layers. Dependencies point only downward, so each layer can be tested on its own. Each layer has its own namespace under `Maviray.Pdf`.

| Layer | Namespace | Responsibility |
| --- | --- | --- |
| Fluent API | `Maviray.Pdf` | Builds the element tree; holds no layout logic |
| Element tree | `Maviray.Pdf.Elements` | Column, Row, Text, Table, Image and the other elements |
| Layout engine | `Maviray.Pdf.Layout` | Measures and draws elements, and runs the paging loop |
| Canvas | `Maviray.Pdf.Drawing` | Drawing API in points with a top-left origin; the seam between layout and output |
| PDF writer | `Maviray.Pdf.Writer` | Objects, content streams, compression and cross-reference table; writes each page out as soon as it is finished |

Three shared services sit alongside the layers:

- **Text engine** (`Maviray.Pdf.Text`): itemizing, shaping and line breaking.
- **Font engine** (`Maviray.Pdf.Fonts`): OpenType parsing and subsetting.
- **Image codecs** (`Maviray.Pdf.Imaging`): JPEG pass-through and PNG decoding, and a JPEG decoder and encoder for images that are scaled down. The `Maviray.Pdf.Images` package adds the decoders of WebP, GIF, BMP and TIFF.

Every other project follows the same pattern, `Maviray.Pdf.<Name>`. That covers add-on packages such as `Maviray.Pdf.Fonts.System` and test projects such as `Maviray.Pdf.Tests`.

The [design document](docs/design/Maviray.Pdf-Design-Document.md) covers the details: the layout contract, the text pipeline, font subsetting, the writer and the test strategy.

## Roadmap

| Phase | Delivers |
| --- | --- |
| P0 · Foundations | PDF object model, streaming writer, content-stream builder, text in the standard 14 fonts; solution layout and CI |
| P1 · MVP layout | Fluent API, pages with header and footer, core containers, rich text across pages, TrueType subsetting, page numbers |
| P2 · Business documents | Tables, images, keep-together rules, components, font fallback, justified text, vector canvas, PDF/A-2b and PDF/A-3b with embedded e-invoice XML (ZUGFeRD, Factur-X) |
| P3 · Typography, navigation and layout | Kerning, ligatures, hyphenation, OpenType CFF fonts and font collections, links, bookmarks, table of contents; transformations, multi-column and inline flow, rounded corners and shadows, paragraph spacing and indent, subscript and superscript, system fonts |
| P4 · Output and colour | Cross-reference streams and object streams, ICC profiles from images, CMYK colour, images downsampled to a target resolution, WebP, GIF, BMP and TIFF |
| P5 · Advanced | Tagged PDF and PDF/UA, AES-256 encryption, SVG subset, right-to-left and complex scripts, colour fonts and emoji |
| P6 · Existing documents and other outputs | Reading, merging, overlaying and encrypting existing PDFs; pages written as PNG, SVG and XPS |

Each phase ends at a gate with a testable criterion; the design document lists them. Phases have no dates yet. P2 shipped in five releases: 0.2.0 brought PDF/A-2b and PDF/A-3b with embedded e-invoice XML, 0.3.0 tables and keep-together, 0.4.0 JPEG and PNG images, with the parsers fuzzed, 0.5.0 components, page conditions, tallies and layers, and 0.6.0 justified text, widow and orphan control, font fallback, the vector canvas and the rendering checks. P3 shipped in four: 0.8.0 brought kerning and ligatures, the benchmarks, links, bookmarks, contents pages and page numbering; 0.9.0 hyphenation, paragraph spacing and indents, line limits, inline elements, superscripts and subscripts, span backgrounds and line styles; 0.10.0 transformations, rounded corners and shadows, page layers, pages as tall as their content, columns and wraps; and 0.11.0 CFF fonts, font collections and the system fonts package, and met P3's gate. P4 shipped in three: 0.12.0 brought object streams, the colour profiles of JPEG and PNG images, and CMYK colours; 0.13.0 images scaled down to a target resolution; and 0.14.0 WebP, GIF, BMP and TIFF images, and met P4's gate. 0.14.1 added the plugin for Claude Code, and 0.14.2 fixes for lost content, and neither changes the API.

## Dependency policy

- **The core package ships with nothing else.** It references no NuGet packages and no native libraries, and makes no P/Invoke calls.
- **Trimming and Native AOT stay safe.** No runtime reflection and no dynamic code generation.
- **Tooling is allowed, because it never ships.** Test, benchmark and fuzzing tools are fine in test projects.
- **External validators check our output in CI.** These are qpdf, poppler (`pdftoppm`, `pdftotext`, `pdffonts`) and PDFium through pypdfium2, fontTools for the font parser, Pillow for the images, veraPDF for PDF/A, and Mustang for e-invoices. poppler and PDFium render every page of the gate documents, and each render is compared with one approved before.
- **Optional features go in add-on packages,** such as `Maviray.Pdf.Fonts.System` for system font discovery and `Maviray.Pdf.Images` for more image formats. This keeps the core small.

## Getting started

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). The library targets `net10.0`, the current long-term support release, and `global.json` pins the SDK version.

To build the solution and run the tests, from the repository root:

```bash
dotnet build
dotnet test
```

Packages are published to GitHub Packages. [Versions and packages](docs/versions-and-packages.md) explains how to add the feed and how versions are numbered.

### A first document

This method writes a one-page invoice. It needs the `Maviray.Pdf` and `Maviray.Pdf.Fonts.Default` packages, and `using Maviray.Pdf;`. `RegisterNotoSans()` adds Noto Sans, the family of the default text style, to the process-wide font registry; a second call does nothing. Noto Sans is licensed under the SIL Open Font License.

```csharp
static void SaveInvoice(string path)
{
    FontRegistry.Default.RegisterNotoSans();

    (string Item, string Amount)[] lines =
    [
        ("Server maintenance, November", "€1,200.00"),
        ("Backup storage, 2 TB", "€80.00"),
        ("Support, 6 hours × €95.00", "€570.00"),
    ];

    Document.Create(document =>
    {
        document.Metadata(metadata => metadata.Title("Invoice 2026-0042").Author("Maviray GmbH").Language("en-GB"));
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontSize(10));

            page.Header().PaddingBottom(12).Text("Invoice 2026-0042").FontSize(20).Bold();

            page.Content().Column(column =>
            {
                column.Spacing(6);
                column.Item().Text("Maviray GmbH · Musterstraße 1 · 10115 Berlin").FontColor(Color.FromHex("#666666"));
                column.Item().PaddingTop(12).Table(table =>
                {
                    table.Columns(columns => columns.Flex().Fixed(100));
                    table.Header(header =>
                    {
                        header.Cell().BorderBottom(1, Color.Black).Text("Item").Bold();
                        header.Cell().BorderBottom(1, Color.Black).AlignRight().Text("Amount").Bold();
                    });
                    foreach (var (item, amount) in lines)
                    {
                        table.Cell().PaddingTop(6).Text(item);
                        table.Cell().PaddingTop(6).AlignRight().Text(amount);
                    }
                });

                column.Item().BorderTop(1, Color.Black).AlignRight().Text("Total: €1,850.00").Bold();
            });

            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Page ");
                text.PageNumber();
                text.Span(" of ");
                text.PageCount();
            });
        });
    }).Save(path);
}
```

### An e-invoice

To make the invoice an e-invoice in the Factur-X / ZUGFeRD format, give the document its XML, in the callback of `Document.Create`:

```csharp
document.EInvoice(File.ReadAllBytes("factur-x.xml"));
```

The library attaches the XML as `factur-x.xml`, names its profile in the metadata and makes the file PDF/A-3b. Creating and checking the XML is yours: it is a UN/CEFACT Cross Industry Invoice in the profile MINIMUM, BASIC WL, BASIC, EN 16931 or EXTENDED, and it agrees with what the pages print. The library reads only the profile from it. In Germany, MINIMUM and BASIC WL don't count as e-invoices.

For PDF/A without an e-invoice, set `Conformance(PdfConformance.PdfA2b)` or `PdfA3b` in `document.Settings`. `document.Attachment` attaches other files.

### Justified text, fallback fonts and a canvas

This method writes a page of terms, with the same two packages:
- **`Justify()`** fills a paragraph's lines to both edges, but for its last line. A paragraph that breaks across pages keeps at least two lines on each side of the break, which `Orphans` and `Widows` change.
- **`FontFamily`** can name fallback families. Noto Sans lacks ✓, ✗ and ≤, so they come from the first fallback that has them. The method is given the path of such a font, such as DejaVu Sans, and registers both families in a registry of the document's own.
- **`Canvas`** draws lines, rectangles, ellipses, arcs and paths in a box of a fixed size, filled and stroked, with dashes, opacity and clipping.

```csharp
static void SaveTerms(string path, string symbolFontPath)
{
    var fonts = new FontRegistry().RegisterNotoSans().Register("DejaVu Sans", symbolFontPath);

    Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(fonts));
        document.Page(page =>
        {
            page.Size(PageSize.A4);
            page.Margin(20, Unit.Millimetre);
            page.DefaultTextStyle(style => style.FontFamily("Noto Sans", "DejaVu Sans").FontSize(10));

            page.Content().Column(column =>
            {
                column.Spacing(12);
                column.Item().Text(text =>
                {
                    text.Justify();
                    text.Span("The contractor performs the agreed services with due care and to the state of the art. "
                        + "Changes to their scope must be agreed in writing, and are invoiced separately. "
                        + "Invoices are due within thirty days of receipt, without deduction.");
                });
                column.Item().Text("Delivery ✓, installation ✗, payment ≤ 30 days");
                column.Item().Canvas(160, 60, canvas =>
                {
                    canvas.Rectangle(0.5, 0.5, 159, 59, cornerRadius: 6)
                        .Fill(Color.FromHex("#EEF2F7"))
                        .Stroke(Color.FromHex("#3366AA"));
                    canvas.Line(12, 40, 148, 40).Stroke(Color.Black, 0.5).Dash(3, 2);
                    canvas.Ellipse(112, 6, 36, 36).Fill(Color.FromHex("#CC3333"), opacity: 0.6);
                });
            });
        });
    }).Save(path);
}
```

## Claude Code skills

The plugin `maviray-pdf` teaches [Claude Code](https://code.claude.com/docs/en/overview) how to use this library in your own project. Its skill covers the set-up, a whole invoice to start from and the common mistakes, and has pages on layout, text, images, navigation, e-invoices and installing, and on every public type and member. The marketplace [Maviray/claude-plugins](https://github.com/Maviray/claude-plugins) lists it.

**For a team,** commit this to the project's `.claude/settings.json`:

```json
{
  "extraKnownMarketplaces": {
    "maviray": { "source": { "source": "github", "repo": "Maviray/claude-plugins" } }
  },
  "enabledPlugins": {
    "maviray-pdf@maviray": true
  }
}
```

Each developer trusts the folder when Claude Code asks, and then installs the plugin once in their clone:

```bash
claude plugin install maviray-pdf@maviray --scope project
```

**For yourself,** in Claude Code:

```text
/plugin marketplace add Maviray/claude-plugins
/plugin install maviray-pdf@maviray
```

The plugin follows this repository's `main` branch, so it describes the latest release. Update it when you update the packages:

```bash
claude plugin marketplace update maviray
claude plugin update maviray-pdf@maviray
```

## Repository layout

| Path | Contents |
| --- | --- |
| `src/Maviray.Pdf/` | The library |
| `src/Maviray.Pdf.Fonts.Default/` | The default fonts package: Noto Sans and `RegisterNotoSans()` |
| `src/Maviray.Pdf.Hyphenation/` | The hyphenation patterns package: hyph-utf8's patterns for German, British and American English, Russian and Turkish, and `RegisterDefaultPatterns()` |
| `src/Maviray.Pdf.Fonts.System/` | The system fonts package: `FontCatalog.Installed`, the fonts installed on Windows, macOS and Linux, and `RegisterSystemFamily` |
| `src/Maviray.Pdf.Images/` | The image formats package: decoders of WebP, GIF, BMP and TIFF, `ImageFormats.Register()`, `Tiff` for any page of a TIFF, and `ExactPixels()` |
| `tests/Maviray.Pdf.Tests/` | Its tests |
| `tests/Maviray.Pdf.Fuzz/` | The fuzzing harness for the parsers of fonts and of all six image formats |
| `benchmarks/` | The benchmarks against PDFsharp/MigraDoc, and the allocation ceilings CI checks |
| `tests/Maviray.Pdf.Benchmarks.Tests/` | The benchmarks' tests and the allocation guard |
| `plugins/maviray-pdf/` | The plugin for Claude Code, with the skill `maviray-pdf` |
| `docs/` | The design document (draft v0.23), the release records, the QA material, and how versions and packages work |
| `.github/` | The build check for pull requests, package publishing, the fuzzing of the parsers, and the actions that install the validators |
| `GitVersion.yml` | The version rules |
| `global.json`, `nuget.config`, `Directory.Packages.props` | The SDK version, the package source and the package versions |
| `CONTRIBUTING.md` | How to report issues and contribute |
| `LICENSE` | Maviray.Pdf Licence (revenue-gated) |

## Contributing

Issues and pull requests are welcome. Pull requests target `develop`, and every merge into `develop` or `main` needs the maintainer's approval.

Read [CONTRIBUTING.md](CONTRIBUTING.md) before you start. It covers branches, tests, signed commits and the clean-room rule. It also covers the terms under which contributions are accepted.

## Licence

Maviray.Pdf is licensed under the [Maviray.Pdf Licence](LICENSE), a revenue-gated licence. The source is public, so you can read it and debug into it, but the licence is not an open-source licence. Use is free in these cases:

- Organisations with annual gross revenue below EUR 1,000,000.
- Individuals, for personal, non-commercial use.
- Registered charities and non-profits.
- A 30-day evaluation that doesn't go into production.

Everyone else needs a commercial licence; contact devops@maviray.com. Documents you generate with the library are yours, with no restrictions.
