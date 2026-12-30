# Viewer check

Status: 2026-12-30

A check by hand that the gate files open cleanly and read correctly in the viewers CI can't run. It is repeated for each release (design document, Testing and validation).
- **The hello-world file** is the P0 gate.
- **The fonts file**, the P1 fonts gate (fonts spec F-15), joins the 0.1.0 release check. It can be checked as soon as the fonts work merges, but it isn't a merge condition.
- **The text file**, the P1 text gate (text spec T-15), joins the 0.1.0 release check the same way.
- **The invoice file**, the P1 layout gate (layout spec L-17), joins it too.
- **The e-invoice file**, the P2 e-invoice gate (e-invoices spec E-10), joins the 0.2.0 release check.
- **The image sampler**, a test document with every kind of JPEG and PNG the library reads (images spec IM-11), joins the 0.4.0 release check.
- **The composition sampler**, a test document with components, page conditions, tallies and layers (composition spec CO-11), joins the 0.5.0 release check.
- **The typography sampler**, a test document with justified text, widow and orphan control and fallback fonts (P2 text, canvas and rendering spec, GT-02), joins the 0.6.0 release check.
- **The canvas sampler**, a test document with every shape, paint and clip of the vector canvas (GT-02), joins it too.
- **The shaping sampler**, a test document with kerning and ligatures (P3 kerning, ligatures and benchmarks spec, RG-02), joins the 0.8.0 release check, which ships 0.7.0's work.
- **The navigation sampler**, a test document with links, bookmarks, a contents page and page labels (P3 links, bookmarks, contents and page numbering spec, RG-02), joins the 0.8.0 release check.
- **The paragraph sampler**, a test document with hyphenation in five sets of patterns, paragraphs, a line limit, inline elements and styled spans (P3 hyphenation, paragraphs and spans spec, RG-02), joins the 0.9.0 release check.
- **The layout sampler**, a test document with transformations, rounded corners and shadows, page layers, pages as tall as their content, columns and wraps (P3 transformations and layouts spec, RG-02), joins the 0.10.0 release check.
- **The font sampler**, a test document with OpenType fonts with CFF outlines, a CJK font with Latin words by fallback, faces from collections, and the same text in CFF and TrueType (P3 CFF fonts, collections and system fonts spec, RG-02), joins the 0.11.0 release check.
- **The colour sampler**, a test document with CMYK colours and images with ICC profiles (P4 object streams, colour profiles and CMYK spec, RG-02), joins the 0.12.0 release check.
- **The invoice file written with object streams on** joins it too. It must look as the invoice does (RG-02).
- **The downsampling sampler**, a test document whose images are scaled down to 150 pixels per inch (P4 image downsampling spec, RG-02), joins the 0.13.0 release check.
- **The image formats sampler**, a test document with WebP, GIF, BMP and TIFF images (P4 image formats spec, RG-02), joins the 0.14.0 release check.
- **Since 0.8.0, which ships 0.7.0's work, text is kerned and ligated by default** (0.7.0's RG-01), so every file but hello world, the fonts file and the image sampler sets its letters a little differently from 0.6.0's.
- **Since 0.4.0, the invoice and e-invoice files carry a logo** with transparency (images spec IM-11), the image viewers differ most on.
- **Since 0.5.0, they carry their subtotal from page to page** (composition spec CO-11): a `Zwischensumme` row at the end of every page but the last, and an `Übertrag` row at the start of every page but the first.

This checklist is never ticked. For each run, copy the report template at the end to `docs/qa/reports/YYYY-MM-DD-viewer-check-run.md`, record the verdicts there, and commit it.

## The files

1. Open the latest successful *Build* run of the pull request being checked, on the repository's **Actions** tab. *Build* runs only for pull requests.
2. Download the `generated-pdfs` artifact and unzip it. Artifacts expire after 14 days. If it's gone, re-run the job.
3. Open the files under `Maviray.Pdf.Tests/bin/Release/net10.0/generated/`. If a path differs, search the unzipped folder for the file name.
   - The hello-world file: `HelloWorldTests/HelloWorldPassesEveryValidator.pdf`.
   - The fonts file: `FontsGateTests/FontsGatePassesEveryValidator.pdf`. Its expected text, `FontsGatePassesEveryValidator.txt`, is beside it.
   - The text file: `TextGateTests/TextGatePassesEveryCheck.pdf`. Its expected text, `TextGatePassesEveryCheck.txt`, is beside it.
   - The invoice file: `InvoiceGateTests/InvoiceGatePassesEveryCheck.pdf`. The strings its first page must copy out, `InvoiceGatePassesEveryCheck.txt`, are beside it.
   - The invoice file written with object streams: `InvoiceGateTests/InvoiceGateWithObjectStreamsPassesEveryCheck.pdf`. It is checked as the invoice file is, with the invoice's `InvoiceGatePassesEveryCheck.txt`.
   - The e-invoice file: `EInvoiceGateTests/EInvoiceGatePassesEveryCheck.pdf`. Beside it are the strings its first page must copy out, `EInvoiceGatePassesEveryCheck.txt`, and the XML it carries, `EInvoiceGatePassesEveryCheck.xml`.
   - The image sampler: `ImageSamplerTests/EachImageRendersAsPillowReadsIt.pdf`, the copy whose renders the tests compare with Pillow. It has no text.
   - The composition sampler: `CompositionSamplerTests/TheCompositionSamplerPassesItsChecks.pdf`.
   - The typography sampler: `TypographySamplerTests/TheTypographySamplerPassesItsChecks.pdf`. Its first page's words, one to a line, `TheTypographySamplerPassesItsChecks.txt`, are beside it.
   - The canvas sampler: `CanvasSamplerTests/TheCanvasSamplerPassesItsChecks.pdf`.
   - The shaping sampler: `ShapingSamplerTests/TheShapingSamplerPassesItsChecks.pdf`. Its first page's words, one to a line, `TheShapingSamplerPassesItsChecks.txt`, are beside it.
   - The navigation sampler: `NavigationSamplerTests/TheNavigationSamplerPassesItsChecks.pdf`.
   - The paragraph sampler: `ParagraphSamplerTests/TheParagraphSamplerPassesItsChecks.pdf`. Its 25 hyphenated words, each after the word before it and split at `|` where its line ends, one to a line, `TheParagraphSamplerPassesItsChecks.txt`, are beside it.
   - The layout sampler: `LayoutSamplerTests/TheLayoutSamplerPassesItsChecks.pdf`.
   - The font sampler: `FontSamplerTests/TheFontSamplerPassesItsChecks.pdf`. Its source strings, one to a line, page 1's and then, after a blank line, page 2's, `TheFontSamplerPassesItsChecks.txt`, are beside it.
   - The colour sampler: `ColourSamplerTests/TheColourSamplerPassesItsChecks.pdf`. Its source strings, one to a line, page 1's and then, after a blank line, page 2's, `TheColourSamplerPassesItsChecks.txt`, are beside it.
   - The downsampling sampler: `DownsamplingSamplerTests/TheDownsamplingSamplerPassesItsChecks.pdf`. Its source strings, one to a line, page 1's and then, after a blank line, page 2's, `TheDownsamplingSamplerPassesItsChecks.txt`, are beside it. So is the same document with its images as they are in their files, `TheDownsamplingSamplerPassesItsChecks-without.pdf`, to compare it with.
   - The image formats sampler: `ImageFormatsSamplerTests/TheImageFormatsSamplerPassesItsChecks.pdf`. Its source strings, one to a line, page 1's and then, after a blank line, page 2's, `TheImageFormatsSamplerPassesItsChecks.txt`, are beside it. So are the images' own files, to compare its pictures with: `Sampler.` and a name, such as `Sampler.lossy.webp`.
4. Note each PDF's SHA-256 for the report: `Get-FileHash <path> -Algorithm SHA256` in PowerShell. The writer's output is deterministic, so a later commit that produces the same hash is covered by the same verdicts.

The other files in the artifact belong to other tests. Some are broken on purpose, to prove that the validators catch errors, so don't use them for this check.

## What the hello-world page should look like

The page is A4 in portrait (210 × 297 mm) and white. It holds exactly these four things, and nothing else:

| Element | What it looks like | Where |
| --- | --- | --- |
| `Hello, world` | Large sans-serif text (Helvetica 24 pt, or the viewer's stand-in for Helvetica) | Left edge 2.5 cm from the page's left edge; baseline about 3.2 cm from the top |
| `Grüße aus Köln – 25 €` | The same font, smaller (14 pt) | Directly below, same left edge; baseline about 4.3 cm from the top |
| Blue rectangle | Solid blue, about 7.1 × 3.5 cm: twice as wide as tall | Left edge in line with the text; top about 6.4 cm from the page's top |
| Red rectangle | The same size, as a thick red outline (about 1.4 mm) with a white inside | To the right of the blue one, with about 1 cm between them, and level with it |

## What the fonts page should look like

The page is A4 in portrait and white.
- **Text:** 24 lines of Noto Sans at 14 pt, and nothing else.
- **Position:** each line starts 2.5 cm from the page's left edge. The first baseline is about 1.8 cm from the top, and the last about 22.6 cm from the top.
- **Blocks:** the lines form four blocks of six, in regular, bold, italic and bold italic, from the top. A small gap separates the blocks.
- **Lines in each block:**

  | Language | Line |
  | --- | --- |
  | German | `Grüße aus Köln: Äpfel, Öl und Übermaß` |
  | Turkish | `Iğdır'da ılık bir gün; İstanbul, Şişli` |
  | Azerbaijani | `Əli Gəncədə yaşayır` |
  | Russian | `Счёт № 42 от 20 ноября` |
  | Ukrainian | `Ґанок, їжак і євро` |
  | Greek | `Τιμολόγιο για την Αθήνα` |

- **What to look out for:**
  - No character shows as an empty box or a question mark.
  - Every accent sits on its own letter: the dot of `İ`, `ı` with no dot, the breve of `ğ`, the cedilla of `Ş`, the upturn of `Ґ`, the two dots of `ї` and `ё`, and the Greek tonos.
  - The schwa `Ə` and `ə` show as letters of their own, not as an `e` turned around or a box.
  - The italic blocks lean, and the bold blocks are heavier.

## What the text page should look like

The page is A4 in portrait and white.
- **Text:** six paragraphs of Noto Sans at 10 pt, one below the other, and nothing else. Every paragraph's left edge is 2.5 cm from the page's left edge.
- **Position:** the first paragraph starts about 1.3 cm from the top, and the last ends about 28.3 cm from the top. A small gap separates the paragraphs.
- **The paragraphs, from the top:**

  | Paragraph | What it looks like |
  | --- | --- |
  | 1 | German prose about an invoice, 13 lines, ragged on the right, in a column about 7.8 cm wide |
  | 2 | The same prose in 18 lines, each centred in a column about 5.6 cm wide |
  | 3 | The same 18 lines, each flush with the right edge of that column, about 8.2 cm from the page's left edge |
  | 4 | Five lines in German, with a bold `Wichtig:`, an italic sentence, a larger `1.234,56 €`, an underlined `ist bis zum 30. Dezember`, a struck-through `nicht bis zum 15.` and a spaced-out `BEZAHLT`. After `folgt.` a new line starts, and a Turkish, a Russian and a Greek sentence run on across the last three lines |
  | 5 | `DE893704004` and, on the next line, `40532013000` |
  | 6 | `Köln, München` |

- **What to look out for:**
  - Line 11 of the first paragraph ends with `Kunden-`, and the next line starts with `nummer`. No hyphen shows inside `Kundenbetreuung`.
  - `z. B.`, `1.234,56 €` and `20 €` never break across two lines.
  - In the fourth paragraph, the underline runs under `ist` at the end of the third line, but not under the space after it, and goes on under `bis zum 30. Dezember` at the start of the fourth. The strike runs through `nicht bis zum 15.` at the end of the fourth line.
  - No character shows as an empty box or a question mark, and every accent sits on its own letter: the dots of `İ` and `ö`, `ı` with no dot, the cedilla of `ş`, the two dots of `ё`, and the Greek tonos.

## What the invoice should look like

Ten A4 pages in portrait, white, in Noto Sans. Nothing reaches into the 2 cm margin on any side.
- **The header, on every page:**
  - `Maviray GmbH`, large and bold, on the left;
  - `Rechnung RE-2026-0042` in bold, with `Rechnungsdatum: 24.11.2026` below it, both flush right before the logo;
  - the logo at the top right, flush with the right margin, about 3.4 cm wide and as tall as the two lines of text beside it: a teal disc, then three dark grey bars, each paler than the one above it, on white.
- **Page 1, below the header:** the two addresses side by side, each under a small grey label: `Absender`, Maviray GmbH in Köln, on the left, and `Rechnungsempfänger`, Yıldız Lojistik GmbH in Düsseldorf, on the right. The items follow them.
- **The items, a table, on every page:**
  - its column headings, `Pos.`, `Beschreibung`, `Menge`, `Einheit`, `Einzelpreis`, `USt.` and `Betrag`, in bold over a thin black rule. They come below the addresses on page 1, and at the top of the content on the other pages. `Menge` and the last three are flush right;
  - then the items, one line each:
    - the position, and the description, which ends with `Los` and the position in three digits;
    - the quantity, flush right, and its unit;
    - then, flush right, the unit price, the VAT rate (`19 %` or `7 %`) and the amount.
  - Page 1 holds items 1 to 37, pages 2 to 9 hold 41 items each, and page 10 holds items 366 to 385.
- **The subtotal rows,** each with its amount flush right under the items' amounts:
  - **`Übertrag`,** on pages 2 to 10, right below the headings: the sum carried from the page before;
  - **`Zwischensumme`,** on pages 1 to 9, right after the page's last item: the sum of every item on that page and the pages before. The amounts, from page 1 to page 9:

    | Page | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 |
    | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
    | `Zwischensumme` | 12.111,00 € | 24.679,20 € | 37.616,00 € | 50.167,20 € | 62.902,00 € | 75.608,50 € | 90.861,30 € | 103.438,60 € | 116.019,40 € |

  - Page 1 has no `Übertrag`, and page 10 has no `Zwischensumme`. Neither leaves an empty line.
- **Page 10, after the items:** a black rule, then the totals, flush right:
  - `Nettobetrag` `122.279,80 €`;
  - `Umsatzsteuer 19 %` `22.291,39 €`;
  - `Umsatzsteuer 7 %` `346,97 €`;
  - `Gesamtbetrag` `144.918,16 €`, in bold.
  - The rest of the page is empty down to the footer.
- **The footer, on every page:** a thin grey rule, the bank details and the company registration in small grey type, and `Seite n von 10` centred below them.
- **What to look out for:**
  - No item is missing or repeated where a page ends: the last position on one page and the first on the next are consecutive.
  - Each page's `Übertrag` is the `Zwischensumme` of the page before.
  - No character shows as an empty box or a question mark.
  - Every accent sits on its own letter:
    - the dot of `İ` in `İnönü`, and `ı` with no dot in `Yıldız` and `Kılıç`;
    - the cedillas of `ş` and `ç`, and the breve of `ğ` in `Iğdır`;
    - the two dots of `ё` in `Ковалёва` and `Соловьёв`, and the breve of `й` in `Юрий`.
  - The guillemets « and » stand around `Сети и связь`.
  - The logo has no box around it: a magenta or black box behind it, or three bars of one shade, means the viewer lost its transparency.

## What the e-invoice should look like

Its ten pages are the invoice's, as the section above describes them. The file is also PDF/A-3b and carries the invoice as XML, and only Acrobat shows that for certain:
- **A bar above the page** says that the file claims compliance with the PDF/A standard and was opened read-only. It belongs to the file and isn't an error. If it's missing, look at *Preferences › Documents › View Documents in PDF/A Mode*, which must be "Only for PDF/A documents".
- **The attachments panel** lists exactly one file, `factur-x.xml`. It's behind the paperclip, or under *View › Show/Hide*, whose submenu is called *Side Panels* or *Navigation Panes* in different versions.

Chrome and Firefox show the ten pages and no message. Whether they list the attachment is recorded in the notes, and doesn't count.

## What the image sampler should look like

Five pages of 595 × 842 pt, white, with images and nothing else, inside a margin of 36 pt. The images are made for the tests. Each is 48 × 32 pt, about 1.7 × 1.1 cm, unless this section gives another size. Most show four quadrants, from the top left in reading order: red, green, blue and yellow.
- **Page 1:** eight JPEGs down the left, with the Exif orientations 1 to 8. Each is stored turned, so that its orientation turns it back. All eight look the same: red, green, blue and yellow, upright.
- **Page 2:** eight JPEGs down the left:
  - first, grey: a dark grey, a lighter grey, almost black and almost white;
  - then three in red, green, blue and yellow: RGB, an extended frame, and RGB without its markers;
  - then two in cyan, magenta, yellow and black: CMYK with and without an Adobe marker. Four quadrants close to black instead means the viewer read the CMYK inverted;
  - last, two in red, green, blue and yellow: progressive, and one whose camera metadata was left out.
- **Page 3:** the RGB JPEG four times, down the left: 60 × 40 pt (fitted into 100 × 40), 100 × 40 (stretched, wider than its shape), 96 × 64 (as wide as given) and 24 × 16 (its own size, at 144 dpi).
- **Page 4:** 18 PNGs, eight to a row, in this order:
  - grey at 1, 2, 4, 8 and 16 bits: black, dark grey, light grey and white. At 1 bit, black, white, white and black;
  - RGB at 8 and 16 bits, then a palette at 1, 2, 4 and 8 bits: red, green, blue and yellow. At 1 bit, red, green, green and red;
  - grey with alpha at 8 and 16 bits, and RGB with alpha at 8 and 16 bits: the top left quadrant solid, the top right paler, the bottom left paler still, and the bottom right white;
  - a palette with transparency: red and yellow solid, green pale, blue white;
  - grey with its dark grey quadrant white, and RGB with its green quadrant white.
- **Page 5:** the first 15 PNGs of page 4, interlaced, looking just like them. Below them, one RGB PNG at 24 × 16 pt, its own size from its 144 dpi.
- **What to look out for:** a transparent part shows white, with no box, frame or black around it. No image is turned, mirrored or inverted, and none runs into the next image. A soft edge between an image's own quadrants is a viewer's smoothing when it zooms, and is fine.

## What the composition sampler should look like

Four pages of 420 × 600 pt, about 14.8 × 21.2 cm, in Noto Sans at 10 pt, inside a margin of 30 pt. The page is white, and the content area between the header and the footer is light blue-grey. A large grey `SAMPLE` stands over the text, centred, just above the middle of the content area, and hides the parts of the text below it.
- **The header, on every page:**
  - `Header component: page n of 4`;
  - on page 1 only, `Letterhead: first page only` on the left. On pages 2 and 4 only, `Header: even page` on the right. Page 3 has an empty line there;
  - `Header: a document of three pages or more`.
- **The footer, on every page:** `Footer component: a=… b=…`, which reads `a=10 b=2` on page 2 and `a=0 b=0` on the others. Below it, on pages 1 to 3 only, `Footer: continued on the next page`.
- **At the bottom right of the content area, on every page:** `Layer component: page n`.
- **Page 1:**
  - `Components` in bold;
  - `Stamp: approved` twice;
  - a black frame holding `Frame around a component:` and a third `Stamp: approved`;
  - `Content component: page 1 of 4`, `Content: first page` and `Tallies` in bold;
  - then a long paragraph of sentences `Split01 …` to `Split30 …`, which goes on to page 2.
- **Page 2:**
  - the paragraph's end, to `Split40`;
  - `Tally b of two, on the page where a's paragraph ends`, and `Table` in bold;
  - the table: `Table header: even page`, the headings `Row` and `Note` in bold, rows `Row 01` to `Row 22`, each with `a table row`, and `Table footer: the table goes on`.
- **Page 3:** the headings, rows `Row 23` to `Row 58`, and `Table footer: the table goes on`.
- **Page 4:** `Table header: even page`, the headings, rows `Row 59` to `Row 62`, and `Content: last page`. There is no table footer.
- **What to look out for:**
  - `SAMPLE` stands at exactly the same place on all four pages. Flip between them: it mustn't move. The blue-grey area's lower edge does move: on page 4 it reaches 12 pt lower, because the footer is a line shorter there.
  - The light blue-grey area is under the text, not over it.
  - No table row is missing or repeated where a page ends.

## What the typography sampler should look like

Seven A5 pages in portrait, 148 × 210 mm, white, in Noto Sans at 10 pt, inside a margin of 36 pt, about 1.3 cm.
- **Page 1,** headed `Justified text` in bold:
  - **Four paragraphs,** under small grey labels: `German`, `Turkish`, `Russian` and `Greek`. Their lines reach both margins, but for each paragraph's last line. In the German paragraph, the lines that end with `vierzehn Tagen.` and with `Umbruch.` end short too, because a line break follows each.
  - **The underline:** in the German paragraph, `Zahlungen sind innerhalb von dreißig Tagen ohne Abzug fällig` is underlined across two lines. The underline runs on under the widened spaces between its words.
  - **The spaces:** in `12 345,67 €`, the gap inside `12 345` stays narrow, while the other spaces on its line widen. The gap in `z. B.` widens like the others on its line.
  - **The narrow column,** under `A narrow column, 160 pt wide`, about 5.6 cm wide:
    - `Versicherungssumme` stands alone on its line, short of the column's edge;
    - `1 234 567 890 123 456 789 Euro für`: the number's groups keep their narrow gaps, while the spaces before `Euro` and `für` widen to reach the edge;
    - `alle Verträge dieser Art und jede` reaches the edge;
    - `Laufzeit.` ends the column.
- **Page 2,** headed `Fallback fonts` in bold:
  - **A paragraph in German** with ✓, ✗, ≤, ≥ and → in it. Those after `Fett:` are bold. It also holds `v` with a small arrow above it, and `中` as an empty box, because neither font has it.
  - **A table** of three columns, `Leistung`, `Standard` and `Premium`, with ✓, ✗, ≤, ≥ and → in its cells. Its header and its last row, `Empfehlung`, `✗ nein` and `✓ ja`, are bold.
  - **The symbols** come from another font, DejaVu Sans, so they look a little different from the text around them. They sit on the same baseline, and the lines that hold them are as far apart as the lines that don't.
- **Pages 3 to 7:** four cases of a paragraph that meets a page break. Each case starts with a light grey box that fills most of a page, with its label at the top. Its lines, `Case n, line k of m`, follow the box:

  | Page | What it holds |
  | --- | --- |
  | 3 | Case 1's box, and its lines 1 to 4 at the foot |
  | 4 | Case 1's lines 5 and 6, then case 2's box, and its lines 1 to 5 |
  | 5 | Case 2's line 6, then case 3's box, with nothing below it |
  | 6 | Case 3's lines 1 to 6, then case 4's box, with nothing below it |
  | 7 | Case 4's lines 1 to 3 |

- **What to look out for:**
  - No character shows as an empty box or a question mark, but `中`.
  - Every accent sits on its own letter: the dot of `İ`, `ı` with no dot, the cedilla of `ş`, the breve of `ğ`, the two dots of `ё`, and the Greek tonos.
  - No line of a case is missing or repeated where a page ends.

## What the canvas sampler should look like

Two A5 pages in portrait, white, inside a margin of 36 pt. Page 1 holds six rows of drawings, each under a bold label, and page 2 one framed drawing.
- **`Lines: caps, joins and dashes`:**
  - **Caps:** three thick black bars, one above the other, between two thin red guides. The first ends square at the guides, the second in half circles past them, and the third square, past them by half its thickness.
  - **Joins:** three thick blue peaks, each an upturned V. The first has a sharp tip, the second a rounded one, and the third a tip cut straight across.
  - **Dashes:** three lines across the row: black dashes, black dots, and blue dashes that alternate long and short.
- **`Shapes: rectangles, ellipses and arcs`:**
  - a blue rectangle;
  - a pale rectangle with rounded corners and a blue outline;
  - a tall, narrow red bar whose ends are half circles;
  - a green circle above an ellipse outlined in black;
  - four arcs: a quarter circle at the lower right of its centre, in black; an upper half circle, in black; three quarters of a circle, in blue; and a yellow wedge, three eighths of a circle, outlined in black.
- **`Paths: closed, and with curves`:** a yellow five-pointed star with a black outline, a blue wave with round ends, and a red heart.
- **`Opacity: overlapping fills and strokes`:**
  - three see-through circles, red, green and blue, whose overlaps mix their colours;
  - a blue rectangle with a see-through yellow band across it, olive where the two overlap;
  - a see-through green square inside a see-through red frame, darker where the frame lies over the square.
- **`Clipping: by an ellipse, nested, and at the canvas's edge`:**
  - blue stripes inside an oval;
  - a red shape with straight sides and round ends, where a circle and a narrower rectangle overlap;
  - a yellow rectangle cut off by the row's bottom edge;
  - a green oval cut off by the row's right and bottom edges.
- **`A canvas of 60 × 15 mm`:** a thin black frame, 6 cm wide and 1.5 cm tall, with five ticks along its top, 1 cm apart, and a pale band along its bottom.
- **Page 1 ends** with `The next canvas is taller than the rest of this page, so it starts page 2.`, with nothing drawn below it.
- **Page 2,** at its top: a blue frame with rounded corners, about 11.7 × 5.4 cm, a dashed blue frame inside it, and a red disc with a yellow ring towards its right.
- **What to look out for:**
  - the round and square caps reach past the red guides, and the butt cap doesn't;
  - the three peaks' tips differ: sharp, rounded and cut;
  - the narrow red bar's ends are half circles: its corner radius is cut to half its width;
  - each overlap of the three circles shows a mix of their colours, not one circle's colour;
  - nothing is drawn past the clipping row's right edge, or below its bottom edge.

## What the shaping sampler should look like

Two A5 pages in portrait, white, in Noto Sans at 12 pt, inside a margin of 36 pt, about 1.3 cm.
- **Page 1:**
  - **`Kerning`,** in bold, then four lines of `AV To Ty Wa LT ТА Ту Τα Το`: regular, regular again, bold, bold again. Each second line is set without kerning, so it runs a little wider: its `AV`, `To`, `Ty` and `Wa` stand further apart. Then `AVATAR` twice, the second a little wider.
  - **`Ligatures`,** in bold, then `fi fl ff ffi ffl office waffle fluffy`, in regular and in bold. Each `fi`, `fl`, `ff`, `ffi` and `ffl` is one glyph: the `f`'s top joins the next letter, and in `fi` the `i` keeps its dot.
  - **`No ligatures`,** in bold, then `Auflage Auflage Auflage` and `office office`. Here the letters are set one by one. The first `office` is spaced out a little.
  - **`Turkish`,** in bold, then `fiyat fırın`. The `i` of `fiyat` keeps its dot, and the `ı` of `fırın` has none.
- **Page 2:**
  - **`Justified`,** in bold, then a paragraph about 8.8 cm wide. Its lines reach both of its edges, but for the last, `zu Lieferung und Zahlung.`
  - **`A narrow column, 30 pt wide`,** then `Schifffahrtsgesellschaft` cut over five lines, about 1.1 cm wide: `Schi`, `fffah`, `rtsge`, `sells` and `chaft`. A cut after the first `f` would fall inside the `ff` ligature, so the first line ends before it.
- **What to look out for:** no character shows as an empty box or a question mark, and no two letters overlap.

## What the navigation sampler should look like

Eleven A5 pages in portrait, white, in Noto Sans at 11 pt, inside a margin of 36 pt, about 1.3 cm. Headings are bold, and links are blue and underlined. Each page's number is centred at its foot.
- **Page i:** `Navigation sampler`, large and bold, a third of the way down, and `Links, bookmarks, a contents page and page labels` below it.
- **Pages ii and iii, the contents:** `Contents`, large and bold, then 45 entries, each with a row of dots and a page number at the right edge.
  - The top-level entries are bold, and those below them are indented by one or two steps.
  - `A heading whose title is too long for one line of the contents page, so its entry wraps` takes two lines, with its dots and number on the second.
  - The list runs onto page iii from `Returns, part 3`.
  - Its numbers are the pages' own: `ii` for `Contents`, `1` to `6` in the body, and `A` and `B` for the appendix.
- **Page 1:**
  - `Introduction`, with links to the payment terms, to page `3` and to the glossary;
  - `Web links`, with `our website`, `info@example.com` and `bücher.example`;
  - a link that wraps over two lines, then headings on the third and fourth levels, and a heading with a long title;
  - under `Overlapping links`, a pale blue box, with a link inside it;
  - under `A link over a page break`, a link that runs to the foot of the page.

  Its footer reads `Page 1 of 6`, and the body's other pages count on to `Page 6 of 6`.
- **Page 2:** the rest of that link, then `and then the paragraph ends`.
- **Page 3:**
  - `Payment terms`, with a link back to the introduction on page 1, then four short sections;
  - the invoices' small logo, which links to the web;
  - a table of two cells, whose right cell, `the glossary`, is a link.
- **Pages 4 to 6:** the chapters `Delivery`, `Returns`, `Support` and `Privacy`, each with three parts and a detail under each.
- **Page A:** `Appendix: glossary`, with two definitions.
- **Page B:** `Appendix: addresses`, with a link to the payment terms on page 3.
- **What to look out for:** no link has a border or a box round it, and no character shows as an empty box or a question mark.

## What the paragraph sampler should look like

Four A5 pages in portrait, white, in Noto Sans at 11 pt, inside a margin of 36 pt, about 1.3 cm. Headings are bold.
- **Pages 1 and 2:** `Paragraph sampler`, large and bold, and `Hyphenation`, then five specimens, two on page 1 and three on page 2. Each has its language's name in bold at the left, with its tag under it in small type, and a paragraph about 7.8 cm wide at the right. Each paragraph's lines reach both of its edges, but for its last, and many end in a hyphen:
  - **`Deutsch`, `de-DE`:** `Be-`, `Rechnungs-`, `an-`, `Zahlungsbedingun-`, `gesetzli-` and `Bestim-`. `Rechnungs-` is where the text itself allows a break, though `Rechnungsan-` would have fit.
  - **`English (UK)`, `en-GB`:** `jus-`, `or-` and `no-`.
  - **`English (US)`, `en-US`:** `di-`, `charac-` and `pur-`. `internationalization` starts its line, whole, and the line before it, `conventions. The technical term`, is spaced out wide.
  - **`Русский`, `ru-RU`:** eight, from `распро-` to `разме-`.
  - **`Türkçe`, `tr-TR`:** `te-`, `si-`, `ko-`, `Işık-` and `yıl-`. The `I` of `Işıklandırma` has no dot, and the `İ` of `İstanbul` has one.
- **Page 3:**
  - **`Paragraphs`:** three paragraphs, each with its first line indented by about 6 mm and a little space above it. The second holds three lines of its own, `Maviray Example Ltd`, `221 Sample Street, London` and `The lines after it are not indented, …`, which are neither indented nor spaced apart.
  - **`A line limit`:** three lines, the last ending in `nor the one…`, short of the right edge.
  - **`Inline elements`:** a small square of red, green, blue and yellow standing on the baseline after `baseline`; `sits`, small, in a thin red frame centred on the line's lowercase letters; and the invoices' logo, a teal circle and grey bars, hanging from the top of its line, which grows below it. Under them, a text whose second line starts at the left edge with a `1` in a thin red frame.
- **Page 4, `Spans`:**
  - `H₂SO₄`, with its `2` and `4` small and lowered, `10 m³`, with its `3` small and raised, and a raised `1` after `sentence.`;
  - a pale yellow background behind `A background follows this span …`, from the end of one line onto the start of the next;
  - `Underlines:`, then `solid`, `double`, `dotted`, `dashed` and `wavy`, each underlined in red in the style it names, and `Strikethroughs:`, then the same words, each struck through in red.
- **What to look out for:** no character shows as an empty box or a question mark, and no letter is clipped.

## What the layout sampler should look like

Twelve pages, white, in Noto Sans, dark grey. Headings and labels are bold, and the labels dark blue.
- **The first nine pages** are A5 in portrait, inside a margin of 36 pt, about 1.3 cm. On each:
  - a thin dark blue frame, about 5 mm inside the page's edges;
  - `Layout sampler, page n`, centred at the foot;
  - `SAMPLE`, in large pale pink letters, rising to the right across the page's middle, over everything else.
- **The last three pages** are receipts, 80 mm wide, with no frame and no `SAMPLE`.
- **Page 1:** `Layout sampler`, large and bold, a sentence, and `Transformations`:
  - a pale blue block, with a dark blue border, the size of a thin grey frame that stays upright, turned 12 degrees anticlockwise about its centre, so that its corners stick out of the frame. It holds `A rotated block` on a pale pink band, a sentence, and the link `example.com/rotated`, white on dark blue;
  - under `Mirrored and moved`, three boxes:
    - `Mirrored left to right`, its letters reversed as in a mirror;
    - `Mirrored top to bottom`, upside down;
    - a pale pink `Moved 10 right and 8 down`, out of its thin grey frame to the right and below;
  - under `Shrunk to fit a box 60 pt high`, a pale pink box. Its three sentences are a little smaller than the rest of the text, and every word is inside the box;
  - the label `An image in a box of 3:2`.
- **Page 2:**
  - the image, in red, green, blue and yellow quarters, 1.5 times as wide as tall;
  - under `A table with turned headings`, a table of four articles whose `Quantity`, `Unit` and `VAT` headings read upward;
  - under `A table scaled to 80 %, over a page break`, a table as wide as the first, but with smaller text and lower rows, numbered `1` to `10`.
- **Page 3:** the scaled table's headings again, and rows `11` to `36`.
- **Page 4:** `Rounded corners and shadows`:
  - under `Rounded borders and backgrounds, and a photo in rounded corners`:
    - a pale blue card with rounded corners in a dark blue border;
    - a pale blue card with a thick dark blue border on its left and a thin one on its top;
    - the image, with rounded corners;
  - under `Shadows`, five white cards in two rows:
    - the first with a hard grey shadow below and to its right;
    - the second and the fifth with soft grey shadows below them;
    - the third, without a border, with a soft blue glow on every side;
    - the fourth, with rounded corners, with a soft rounded shadow;
  - `Columns and wraps`, `Two columns, over a page break`, and paragraphs 1 to 3 in two columns.
- **Page 5:** paragraphs 4 to 20 in two columns. The first column holds `The heading in a column` on a pale pink band, and the paragraph `This paragraph is a section, …` on pale pink.
- **Page 6:**
  - paragraphs 21 to 24 in the first column;
  - `The section in the two columns is on page 5.`;
  - under `Three columns, over a page break`, items 1 to 21 in three columns.
- **Page 7:** items 22 to 37 in the first column and 38 to 40 in the second. The third is empty.
- **Page 8:** `Tags in a wrap`:
  - four wraps of the same 18 tags, small, on pale blue with rounded corners, in lines of 7, 7 and 4: `Aligned left`, `Centred`, `Aligned right` and `Justified`. The justified wrap's first two lines reach both edges, and its last starts at the left;
  - `Tags of three sizes, in the middle of their lines`, and that wrap's first three lines.
- **Page 9:** the sized wrap's last seven lines, its tags in three sizes, each centred in its line's height.
- **Pages 10 to 12, the receipts:**
  - `Receipt 1, shorter than its page's maximum`, with 6 lines and `Total 31.50`;
  - `Receipt 2, longer than its page's maximum`, with lines 1 to 19;
  - its lines 20 to 30 and `Total 697.50`.

  Each page ends just below its last line.
- **What to look out for:** no character shows as an empty box or a question mark, no text runs out of its box, and no shadow shows steps or bands at its edges.

## What the font sampler should look like

Two A5 pages in portrait, white, inside a margin of 36 pt, about 1.3 cm. The text is dark grey, in Noto Serif at 10 pt, a serif, and the headings are bold and dark blue. Each page has `Font sampler, page n` centred at its foot.
- **Page 1:**
  - `Font sampler`, large and bold, and a sentence under it;
  - under `Noto Serif, a name-keyed CFF font`:
    - a German paragraph about a shipping company's timetable, its lines reaching both edges but for its last, one of them ending in `ei-`;
    - a bold German paragraph, set the same way, its first line ending in `Fahrradstell-`;
    - four lines: `AVATAR Tafel Vorwort Wasser Yacht office affluent flach finden`, its first five words again, and then both lines in bold. Each second line is set without kerning, so its words are a little wider than the line above's, `AVATAR` the most;
  - under `Noto Sans CJK SC, a CID-keyed CFF font`, three lines of Chinese, with Chinese punctuation, the Latin words `Maviray.Pdf`, `Noto Sans CJK SC`, `Noto Serif` and `PDF` in Noto Serif, and the wide letters `ＰＤＦ` and digits `２０２６`.
- **Page 2:**
  - under `Faces from collections`, two bold texts, each ending in `Grüße aus Köln: office, affluent, AVATAR.`:
    - `DejaVu Sans Bold, face 1 of DejaVuSans.ttc.`, in DejaVu Sans Bold, a sans;
    - `Noto Serif Bold, face 1 of NotoSerif.otc.`, in Noto Serif Bold, its first line ending in `afflu-`;
  - under `The same text in CFF and TrueType`, two columns side by side, each under a small bold dark blue label, `Noto Serif, CFF outlines` and `Noto Sans, TrueType outlines`. Each holds the same justified German paragraph, the left in Noto Serif and the right in Noto Sans. The left one splits `Liefer-`, and the right one `An-` and `Ar-`.
- **The ligatures:** in Noto Serif, in both weights, each of `ff`, `ffi`, `ffl`, `fl` and `fi` is one joined shape: in `Schifffahrtsgesellschaft`, `office`, `affluent`, `flach` and `finden`.
- **What to look out for:** no character shows as an empty box or a question mark, no letter is clipped, and the regular and bold weights are distinct.

## What the colour sampler should look like

Two A5 pages in portrait, white, inside a margin of 36 pt, about 1.3 cm. The text is dark grey, in Noto Sans at 10 pt, and the headings are bold. Each page has `Colour sampler, page n` centred at its foot.
- **Page 1:**
  - `Colour sampler`, large and bold, and a sentence under it;
  - under `Process colours`, five swatches in a row, each a block with its label under it: cyan, `C 100`; magenta, `M 100`; yellow, `Y 100`; black, `K 100`; and a rich black, `Rich black`;
  - under `Text, lines and borders`:
    - one line: `Navy text, ` in navy, `a span on a tint` on a pale yellow-green tint, and `, and a magenta underline.` underlined in magenta;
    - `A navy border around a tint.`, on the pale tint inside a navy border;
    - a coral line across the page;
    - a short cyan line, upright, beside `A cyan line beside this text, and a coral one above.`;
  - under `Canvas and shadow`, side by side:
    - a cyan rectangle and a magenta ellipse that overlaps it, both see-through, so the overlap is darker, the ellipse with a navy outline;
    - a white card with a thin black border, `A blurred CMYK shadow.` in it, and a soft dark shadow below and to the right.
- **Page 2:** the seven images down the left, each 48 x 32 pt and made of four quadrants, with its label beside it:
  - `A JPEG in Display P3, its profile of version 2`: red, green, blue and yellow quadrants in mid tones;
  - `The same JPEG without a profile`: the same quadrants, a little less saturated than the first image's where a viewer applies profiles;
  - `A CMYK JPEG with a press profile in three parts`: cyan, magenta, yellow and black;
  - `A grey PNG with a linear profile, of version 4`: four greys, from a mid grey to a very light one;
  - `An RGB PNG in Display P3, of version 4` and `A palette PNG sharing the first JPEG's profile`: the first image's quadrants;
  - `An RGB PNG whose damaged profile is ignored`: the second image's quadrants.
- **What to look out for:** no colour is missing or shows in the wrong place, and no image is inverted.

## What the downsampling sampler should look like

Two A4 pages in portrait, white, inside a margin of 36 pt, about 1.3 cm. The text is dark grey, in Noto Sans at 10 pt, and the headings are bold. Each page has `Downsampling sampler, page n` centred at its foot. Every image but the last one on page 2 is the same drawn landscape: three balloons with coloured stripes and a pale sun in a blue sky, hills, a house with a red roof, and a white fence.
- **Page 1:** `Downsampling sampler`, large and bold, a sentence under it, and fourteen pictures of the same size, 120 pt wide, four to a row, each with its label in small type under it:
  - under `JPEGs`, nine: `RGB, with chroma at 4:2:0`, `RGB at 4:4:4`, `Progressive`, `Extended`, `4:2:2, with restart intervals`, `Grey`, `CMYK, with a press profile`, `In Display P3` and `Turned, by orientation 6`. They look alike, but that the grey one is grey, the CMYK one is duller, and the P3 one is a little more vivid where a viewer applies profiles. The last one is upright, as the others are;
  - under `PNGs`, five: `RGB`; `RGB with an alpha channel` and `A palette with tRNS`, each an ellipse on a pale yellow ground, with a ring at its edge that the ground shows through: the picture itself in the first, and white in the second; `Grey at 16 bits`; and `Grey at 1 bit`, a grey picture with some grain.
- **Page 2:** five bold headings, each with its images under it:
  - `One file at two sizes, written once at the larger`: the picture twice, side by side, 120 and 60 pt wide;
  - `One file at two sizes, kept as it is for the larger`: twice, 60 and 168 pt wide;
  - `Within 1.5 times the resolution, kept as it is`: once, 168 pt wide;
  - `Inside a scale of 0.5`: once, 120 pt wide;
  - `Two flat colours, smaller as they are`: diagonal stripes of dark teal and pale green, 72 pt wide.
- **What to look out for:** no picture is missing, turned, stretched or inverted, and none has a black corner.

## What the image formats sampler should look like

Two A4 pages in portrait, white, inside a margin of 36 pt, about 1.3 cm. The text is dark grey, in Noto Sans at 10 pt, and the headings are bold. Each page has `Image formats sampler, page n` centred at its foot.
- **Page 1:** `Image formats sampler`, large and bold, a sentence under it, and twenty small pictures of the same size, 96 pt wide, five to a row, each with its label in small type under it. Every one is the same drawn landscape: three balloons with coloured stripes and a pale sun in a blue sky, hills, a house with a red roof, and a white fence. Where a picture is transparent, a pale yellow ground shows:

  | Label | What differs from the plain picture | File to compare it with |
  | --- | --- | --- |
  | under `WebP`: `Lossy` | nothing | `Sampler.lossy.webp` |
  | `Lossy, with an alpha channel` | an ellipse on the yellow ground, with a ring at its edge that the ground shows through | `Sampler.lossy-alpha.webp` |
  | `In Display P3, turned by orientation 6` | a little more vivid where a viewer applies profiles; upright | `Sampler.lossy-turned.webp` |
  | `Lossless, with an alpha channel` | an ellipse with a ring | `Sampler.lossless-alpha.webp` |
  | `An animation, by its first frame` | the middle of the picture, in fewer colours, with the yellow ground around it | `Sampler.frames.webp` |
  | under `GIF`: `Transparent and interlaced` | an ellipse with a hard edge | `Sampler.interlaced.gif` |
  | `A first frame smaller than its canvas` | the middle of the picture, with some grain, and the yellow ground around it | `Sampler.frame.gif` |
  | under `BMP`: `24 bits` | nothing | `Sampler.24.bmp` |
  | `32 bits, with an alpha channel` | an ellipse with a ring | `Sampler.32.bmp` |
  | `16 bits, by masks of 5, 6 and 5` | nothing to see at 100% | `Sampler.16.bmp` |
  | `A palette of 8 bits` | some grain | `Sampler.palette.bmp` |
  | `Run lengths, RLE8` | flat bands of colour: the sky in blue, violet and pale green | `Sampler.rle8.bmp` |
  | under `TIFF`: `RGB in LZW, with the predictor` | nothing | `Sampler.lzw.tif` |
  | `Grey at 16 bits, in Deflate` | grey | `Sampler.grey16.tif` |
  | `A palette, in PackBits` | some grain | `Sampler.palette.tif` |
  | `RGB with an alpha channel, uncompressed` | an ellipse with a ring | `Sampler.alpha.tif` |
  | `JPEG in one strip`, `JPEG in several strips`, `JPEG in tiles` | nothing | `Sampler.jpeg.tif`, `Sampler.jpeg-strips.tif`, `Sampler.jpeg-tiles.tif` |
  | `CMYK, with a press profile` | paler and duller | `Sampler.cmyk.tif` |

- **Page 2:** `A scan of three pages`, bold, and under it three scanned pages side by side, each 165 pt wide in a thin dark border, black on white and very slightly tilted: `Scanned page 1` and `Scanned page 2`, each with a page of text and a ruled table under it, and `Scanned page 3`, with half a page of text, a signature and a line under that. Their labels are `Page 1, Group 4 in one strip`, `Page 2, Group 4 in several strips` and `Page 3, Group 3`. All three are pages of `Sampler.scan.tif`.
- **What to look out for:** no picture is missing, turned, stretched or inverted, and none has a black corner or a black ground.

## Viewers

| Viewer | Engine | Make sure that |
| --- | --- | --- |
| Adobe Acrobat Reader | Adobe's own | — |
| Google Chrome | PDFium | the file opens in Chrome's own viewer: drag it into a tab, or press Ctrl+O. Chrome mustn't download it or hand it to an Acrobat extension. |
| Mozilla Firefox | pdf.js | the file opens in Firefox's own viewer. Check that *Settings › Applications › Portable Document Format* is "Open in Firefox". |
| macOS Preview | Apple PDFKit | — |

## Checks, for each viewer and each file

1. **Opens cleanly.** The file opens with no error, warning or "repaired" message. Acrobat's PDF/A bar on the e-invoice file is neither.
2. **Looks right.**
   - The page matches its description above. For the hello-world file, that's the four elements, their sizes, positions and colours, and nothing else. For the fonts file, it's the 24 lines in their styles, with every character and accent drawn. For the text file, it's the six paragraphs, their alignment and their decorations. For the invoice, it's the ten pages, with the header, its logo and the footer on each and the totals on the last. For the e-invoice, it's the same ten pages. For the image sampler, it's the five pages: each image at its size and place, upright, in its colours, the CMYK ones not inverted, and white where a PNG is transparent. For the composition sampler, it's the four pages: the header's, the footer's and the content's lines on each as listed, the blue-grey area under the text, and `SAMPLE` over it at the same place on every page. For the typography sampler, it's the seven pages: page 1's lines flush at both edges but for those that end short, its spaces, page 2's symbols on their baselines, and each case's lines on the pages listed. For the canvas sampler, it's the two pages: each row's drawings as listed, the caps, joins and overlaps as described, and the framed drawing at the top of page 2. For the shaping sampler, it's the two pages: the unkerned lines a little wider than their kerned twins, the ligatures joined where listed and apart where not, and the justified paragraph flush at both edges. For the navigation sampler, it's the eleven pages as listed, the contents' entries with their dots and numbers, and no border round any link. For the paragraph sampler, it's the four pages: the specimens' lines flush at both edges but for each paragraph's last, the hyphens where listed, page 3's indents and address lines, the inline elements where described, and each line style in red. For the layout sampler, it's the twelve pages as listed: the block turned across its upright frame, its corners outside it, the mirrored texts reversed, the turned headings reading upward, the rounded corners and the shadows as described, `SAMPLE` over every A5 page, the columns side by side, and the tags in their lines. For the font sampler, it's the two pages as listed: the text in serifs, in two weights, the ligatures joined, the Chinese drawn with none of it as boxes, the collection lines bold, and the two columns, serif and sans, with the same words. For the colour sampler, it's the two pages as listed: every colour on page 1 in its place, and the seven images on page 2, each in its quadrants and none inverted. For the downsampling sampler, it's the two pages as listed: the fourteen pictures on page 1, all upright and of the same size, and page 2's images at their widths. For the image formats sampler, it's the two pages as listed: the twenty pictures on page 1, all upright and of the same size, and the three scanned pages on page 2.
   - Check the page size in the viewer's document properties:
     - Acrobat: *File › Properties › Page Size*;
     - Chrome: *⋮ › Document properties*;
     - Firefox: *» › Document Properties*.

     The size is A4, 210 × 297 mm (8.27 × 11.69 in), portrait. The image sampler's 595 × 842 pt may show as 209.9 × 297 mm. The composition sampler isn't A4: its 420 × 600 pt show as 148.2 × 211.7 mm (5.83 × 8.33 in), portrait. The typography, canvas, shaping, navigation, paragraph, font and colour samplers are A5: 148 × 210 mm (5.83 × 8.27 in), 419.5 × 595.3 pt, portrait. So are the layout sampler's first nine pages. Its last three, the receipts, are 80 mm wide and 57.2, 124.2 and 78.3 mm tall: 226.8 pt by 162, 352 and 222 pt.
3. **Text copies out exactly.** The image sampler has no text, the composition and canvas samplers are checked by their look, the navigation sampler by its look and check 6, the paragraph sampler by its look and check 7, the layout sampler by its look and check 8, the font sampler by its look and check 9, the colour sampler by its look and check 10, the downsampling sampler by its look and check 11, and the image formats sampler by its look and check 12, so this check applies to none of them. For the typography and shaping samplers, it applies to page 1 only.
   - Select all the text on the page, copy it, then run the file's snippet below in PowerShell. Both compare character by character (ordinal), so a lookalike or a decomposed accent, such as `o` followed by U+0308 instead of `ö`, counts as a difference. PowerShell's own `-ceq` and `Compare-Object` treat those as equal.
   - For the hello-world file, the snippet holds the two lines:

     ```powershell
     $expected = 'Hello, world', "Gr$([char]0xFC)$([char]0xDF)e aus K$([char]0xF6)ln $([char]0x2013) 25 $([char]0x20AC)"
     $actual = @(Get-Clipboard | ForEach-Object TrimEnd | Where-Object { $_ })
     if ([string]::Equals(($actual -join "`n"), ($expected -join "`n"), [StringComparison]::Ordinal)) { 'Exact' } else { $actual | ForEach-Object { ($_.ToCharArray() | ForEach-Object { 'U+{0:X4}' -f [int]$_ }) -join ' ' } }
     ```

     It prints `Exact` when the text matches. Otherwise it prints each copied line as character codes, so a hyphen (U+002D) instead of the en dash (U+2013), or a no-break space, shows up.
   - For the fonts file and the text file, the expected lines come from the file's `.txt`, so no character needs typing. Put the path of that `.txt` in the first line: `FontsGatePassesEveryValidator.txt` for the fonts file, and `TextGatePassesEveryCheck.txt` for the text file:

     ```powershell
     $expected = @(Get-Content -Encoding UTF8 -LiteralPath '<path>\<name>.txt')
     $actual = @(Get-Clipboard | ForEach-Object TrimEnd | Where-Object { $_ })
     if ($expected.Count -gt 0 -and [string]::Equals(($actual -join "`n"), ($expected -join "`n"), [StringComparison]::Ordinal)) { 'Exact' }
     else { 0..([Math]::Max($expected.Count, $actual.Count) - 1) | Where-Object { -not [string]::Equals($expected[$_], $actual[$_], [StringComparison]::Ordinal) } | ForEach-Object { "Line $($_ + 1): $($actual[$_])"; (([string]$actual[$_]).ToCharArray() | ForEach-Object { 'U+{0:X4}' -f [int]$_ }) -join ' ' } }
     ```

     It prints `Exact` when every line matches, in order: 24 for the fonts file, 60 for the text file. Otherwise, for each line that differs, it prints the line number, the copied line and its character codes. A missing line shows as an empty copied line.
   - The text file holds characters that viewers may paste differently: the no-break spaces U+00A0 and U+202F, and the U+00AD at the end of line 11. A viewer may paste such a space as a space (U+0020), or drop the U+00AD or paste it as a hyphen (U+002D). A viewer that drops it may also join line 11 to line 12, so every later line shows as different, one line on. It may also drop a real hyphen (U+002D) at the end of a line and join the two parts of the word, or the two lines, so that the three `E-` line ends paste as `EMail-Adresse`. Acrobat and Chrome do this to PDFs from other producers too, so it isn't a fault of the file. Such a difference is recorded in the notes, and it doesn't fail the file. Any other difference does.
   - For the invoice file, select the text of page 1, or all the text, and copy it. Viewers paste the cells of a row in different orders and with different separators, so this snippet doesn't compare lines. It checks that each line of `InvoiceGatePassesEveryCheck.txt` occurs somewhere in the copied text, exactly. Put that file's path in the first line:

     ```powershell
     $expected = @(Get-Content -Encoding UTF8 -LiteralPath '<path>\InvoiceGatePassesEveryCheck.txt')
     $actual = (Get-Clipboard) -join "`n"
     $missing = @($expected | Where-Object { $actual.IndexOf($_, [StringComparison]::Ordinal) -lt 0 })
     if ($expected.Count -gt 0 -and $missing.Count -eq 0) { 'Exact' } else { $missing | ForEach-Object { "Missing: $_"; ($_.ToCharArray() | ForEach-Object { 'U+{0:X4}' -f [int]$_ }) -join ' ' } }
     ```

     It prints `Exact` when all 18 strings occur. Otherwise it prints each missing string with its character codes.
   - For the e-invoice file, use the invoice file's snippet with the path of `EInvoiceGatePassesEveryCheck.txt`. It holds the same 18 strings.
   - For the typography sampler, select the text of page 1 and copy it. The snippet compares the copied words with the 204 words of `TheTypographySamplerPassesItsChecks.txt`, in order, so line breaks and the kind of space don't count: a viewer may paste U+00A0 and U+202F as plain spaces. It also lists every copied line that holds two spaces in a row, the sign of a viewer that copied a widened space twice. Put the `.txt`'s path in the first line:

     ```powershell
     $expected = @(Get-Content -Encoding UTF8 -LiteralPath '<path>\TheTypographySamplerPassesItsChecks.txt')
     $lines = @(Get-Clipboard)
     $actual = @(($lines -join "`n") -split '\s+' | Where-Object { $_ })
     $first = 0..([Math]::Max($expected.Count, $actual.Count) - 1) | Where-Object { -not [string]::Equals($expected[$_], $actual[$_], [StringComparison]::Ordinal) } | Select-Object -First 1
     $doubled = @($lines | Where-Object { $_.Trim() -match '\s\s' })
     if ($expected.Count -gt 0 -and $null -eq $first -and $doubled.Count -eq 0) { 'Exact' }
     else {
       if ($null -ne $first) { "Word $($first + 1): '$($actual[$first])', expected '$($expected[$first])'"; (([string]$actual[$first]).ToCharArray() | ForEach-Object { 'U+{0:X4}' -f [int]$_ }) -join ' ' }
       $doubled | ForEach-Object { "Two spaces: $_" }
     }
     ```

     It prints `Exact` when every word matches and no line holds two spaces in a row. Otherwise it prints the first word that differs, with its character codes, and each line with two spaces. Either fails the file.
   - For the shaping sampler, select the text of page 1 and copy it, and use the typography sampler's snippet with the path of `TheShapingSamplerPassesItsChecks.txt`. It holds the page's 66 words, so each ligature must copy out as its letters: `office`, not `oce` or `oﬃce`.
   - Line breaks, blank lines and spaces at the end of a line don't count, because viewers paste them differently. Every character within each line must match.
4. **Acrobat only: no repair.** Close the file. Acrobat must not ask whether to save changes, because asking means it repaired the file.
5. **Acrobat and the e-invoice file only: the PDF/A bar and the attachment.**
   - If Acrobat opened the file in Protected View, with a yellow bar, choose *Enable All Features* first.
   - The PDF/A bar is there, and the attachments panel lists `factur-x.xml` and nothing else.
   - Delete any `factur-x.xml` left from an earlier run. Then save the attachment from the panel (right-click, *Save Attachment*), and compare it with the XML beside the PDF. Put both paths in the first two lines:

     ```powershell
     $saved = '<path>\factur-x.xml'
     $expected = '<path>\EInvoiceGatePassesEveryCheck.xml'
     $hashes = @($saved, $expected | ForEach-Object { (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash } | Where-Object { $_ })
     if ($saved -ne $expected -and $hashes.Count -eq 2 -and $hashes[0] -eq $hashes[1]) { 'Exact' } else { 'Different' }
     ```

     It prints `Exact` when every byte is the same. `Different`, or an error, fails the file.
   - Open the attachment from the panel. Acrobat may ask a security question first, and hands the file to the program that opens `.xml` files. It shows an XML whose first element is `rsm:CrossIndustryInvoice`. If Acrobat's settings or the machine's don't allow opening it, record that in the notes. It doesn't fail the file, because the saved bytes were compared.
6. **The navigation sampler only: bookmarks, page labels, links, a named destination and overlapping links.**
   - **Bookmarks.** Open the bookmarks panel, unless it opened with the file: in Acrobat, *Bookmarks*; in Chrome, the sidebar's document outline; in Firefox, *Toggle Sidebar › Show Document Outline*.
     - Record whether it opened by itself, as the file asks.
     - It lists the 46 headings, nested as the contents indents them. `A note on level four` sits under `A level-three heading`, though the contents doesn't list it.
     - Click `Payment terms`: the viewer shows the page labelled 3, with the heading at the top of the window.
   - **Page labels.** The page box shows `i` on the first page, `1` on the fourth and `A` on the tenth. Type `iii` in it and press Enter: the viewer goes to the third page. A viewer that shows only positions, 1 to 11, is recorded, and doesn't fail the file.
   - **Links.** Click each of these, and go back after each:
     - on page ii, the entries `Introduction` and `Payment terms`, and on page iii, `Privacy, part 3, detail` and `Appendix: glossary`: each goes to its heading;
     - on page 1:
       - `payment terms`, `3` and the two-line link go to `Payment terms`;
       - `the glossary` goes to the glossary's first paragraph, just under `Appendix: glossary`, which may be out of view;
       - the link at the foot of the page, and its end on page 2, go there too;
     - on page 3, `the introduction` goes to the introduction's first paragraph, and the table's `the glossary` to the glossary's first paragraph;
     - on page B, `payment terms` goes to `Payment terms`;
     - the web links show or open their addresses: `https://example.com/`, `mailto:info@example.com`, `https://xn--bcher-kva.example/stra%C3%9Fe`, which a viewer may show as `https://bücher.example/straße`, and the logo's `https://example.com/logo`. What counts is the address the viewer shows or opens, so cancel if it asks first.
   - **A named destination.** Open the file at the destination `terms`:
     - **Chrome and Firefox:** open a new tab, and paste the file's `file:///` URL with `#nameddest=terms` after it. Changing only the part after `#` in the tab that has the file open may not move the viewer.
     - **Acrobat:** close it, then run this in PowerShell, with the PDF's path:

       ```powershell
       & 'C:\Program Files\Adobe\Acrobat DC\Acrobat\Acrobat.exe' /A 'nameddest=terms' '<path>\TheNavigationSamplerPassesItsChecks.pdf'
       ```

       That is the 64-bit Acrobat's path. The 32-bit Acrobat Reader's is `C:\Program Files (x86)\Adobe\Acrobat Reader DC\Reader\AcroRd32.exe`.

     The viewer should open at `Payment terms`. A viewer that opens the first page instead is recorded, and doesn't fail the file.
   - **Overlapping links.** On page 1, click `These words link to the web`, inside the pale blue box. Record which link the viewer follows: the web address `https://example.com/inner`, or the box's link to the introduction. Either passes.
   - **What passes:** the bookmarks, the links and, where the viewer shows them, the page labels go where they should. Four things are recorded only: whether the bookmarks panel opened by itself, whether the page box shows labels, whether the named destination works, and which of the overlapping links the viewer follows.
7. **The paragraph sampler only: hyphenated words, line styles and inline elements.**
   - **Hyphenated words.** Select the text of pages 1 and 2, copy it, then run this in PowerShell, with the path of `TheParagraphSamplerPassesItsChecks.txt` in its first line:

     ```powershell
     $pairs = @(Get-Content -Encoding UTF8 -LiteralPath '<path>\TheParagraphSamplerPassesItsChecks.txt')
     $copied = ((Get-Clipboard) -join "`n") -replace '\xAD\n?', '' -replace '\s+', ' '
     $missing = @($pairs | Where-Object { $copied.IndexOf($_.Replace('|', ''), [StringComparison]::Ordinal) -lt 0 })
     if ($missing.Count -eq 0) { 'Exact' }
     foreach ($pair in $missing) {
         $first = $pair.Split('|')[0]
         $at = $copied.IndexOf($first, [StringComparison]::Ordinal)
         if ($at -lt 0) { "${pair}: not found"; continue }
         $next = $copied.Substring($at + $first.Length, [Math]::Min(3, $copied.Length - $at - $first.Length))
         "${pair}: " + (($next.ToCharArray() | ForEach-Object { 'U+{0:X4}' -f [int]$_ }) -join ' ')
     }
     ```

     Each line of the `.txt` is a hyphenated word after the word before it on its line, split where the line ends, such as `alle Be|stellungen`, and each occurs once in the two pages. The snippet removes each U+00AD, the soft hyphen, with a line break straight after it, and makes each run of spaces and line breaks one space. It prints `Exact` when all 25 copied out whole, and otherwise each that didn't, with the codes of the three characters the copy has where its first half ends: `U+002D U+0020 U+0073` after `alle Be` is a hyphen and a line break before `st`, and `U+FFFE` is PDFium's mark for a soft hyphen. Viewers differ here: PDFium, Chrome's engine, joins a word's halves, and another viewer may copy them apart, with or without the hyphen. What the snippet prints is recorded only.
   - **Line styles.** On page 4, each of `solid`, `double`, `dotted`, `dashed` and `wavy` is underlined, and then struck through, in red, in the style it names: one line, two lines, dots, dashes and a wave. Zoom in to 200% or more: smaller, a viewer may draw the double line's two lines as one, and the dots and dashes faintly, as PDFium's renders at 144 dpi do. Above them, the pale yellow background runs from `A background` to the end of its line, and on from the start of the next line to `one.`.
   - **Inline elements.** On page 3, the coloured square stands on the baseline, the framed `sits` is centred on the line's lowercase letters, the logo's top is level with the top of its line and the next line starts below the logo, and the framed `1` starts its text's second line at the left edge.
   - **What passes:** the line styles and the inline elements look as described. What the snippet prints is recorded only.
8. **The layout sampler only: shadows and clips, the rotated link, and mirrored text.**
   - **Shadows and clips.** On page 4, zoom in to 200% or more:
     - the first shadow card's shadow is hard-edged, below and to the right of it;
     - the others are soft: the second's and the fifth's below them, the third's blue and spread on every side, and the rounded card's rounded;
     - the photo's corners are rounded, and the second pale blue card's inner corners follow its borders of 8 and 2 pt.
   - **The rotated link.** On page 1, point at `example.com/rotated`. Then point at each corner of the upright box that would just hold the tilted link, outside the link itself. Record where the pointer becomes a hand. A viewer that reads the link's `/QuadPoints` makes only the tilted link clickable. One that doesn't makes the whole upright box clickable (the spec's risks).
   - **Mirrored text.** On page 1, select `Mirrored left to right` and `Mirrored top to bottom`, copy them, and paste them into a plain-text editor such as Notepad. Record what each viewer copies: the words, their letters reversed, or nothing.
   - **What passes:** the shadows and clips look as described. Where the rotated link is clickable and what the mirrored text copies as are recorded only, and pass either way (spec TR-04, and the spec's risks).
9. **The font sampler only: CFF and CJK text.**
   - **The look.** Zoom in to 200% or more:
     - `ff`, `ffi`, `ffl`, `fl` and `fi` are joined in both weights;
     - the umlauts and the `ß` are drawn;
     - every Chinese character is drawn, none of them a box or a blank;
     - the wide letters `ＰＤＦ` and digits `２０２６` are wider than Noto Serif's `PDF`;
     - the two columns on page 2 hold the same words.
   - **What it copies.** Select the text of page 1, copy it, then run this in PowerShell, with the path of `TheFontSamplerPassesItsChecks.txt` in its second line. Then select and copy the text of page 2, and run it again with `$page = 2`:

     ```powershell
     $page = 1
     $blocks = ((Get-Content -Raw -Encoding UTF8 -LiteralPath '<path>\TheFontSamplerPassesItsChecks.txt') -replace "`r", '') -split "`n`n"
     function Get-Normal([string]$text) {
         $text = $text -replace "[\xAD\uFFFE-]\r?\n", '' -replace "[\xAD\uFFFE]", '' -replace '\s+', ' '
         $text.Trim() -replace ' (?=[\u3000-\u9FFF\uFF00-\uFFEF])', '' -replace '(?<=[\u3000-\u9FFF\uFF00-\uFFEF]) ', ''
     }
     $copied = Get-Normal ((Get-Clipboard) -join "`n")
     $at = 0
     $missing = 0
     foreach ($line in @($blocks[$page - 1] -split "`n" | Where-Object { $_ })) {
         $want = Get-Normal $line
         $start = $copied.IndexOf($want.Substring(0, [Math]::Min(8, $want.Length)), $at, [StringComparison]::Ordinal)
         if ($start -ge 0 -and [string]::CompareOrdinal($copied, $start, $want, 0, $want.Length) -eq 0) { $at = $start + $want.Length; continue }
         $missing++
         "Missing: $want"
         if ($start -lt 0) { '  Its first eight characters aren''t in the copy after the strings before it.'; continue }
         $i = 0
         while ($i -lt $want.Length -and $start + $i -lt $copied.Length -and [int]$want[$i] -eq [int]$copied[$start + $i]) { $i++ }
         "  The copy differs after '$($want.Substring(0, $i))': " + (($copied.Substring($start + $i, [Math]::Min(4, $copied.Length - $start - $i)).ToCharArray() | ForEach-Object { 'U+{0:X4}' -f [int]$_ }) -join ' ')
         $at = $start + $i
     }
     if ($missing -eq 0) { 'Exact' }
     ```

     The snippet joins a word split at a line's end: it removes a U+00AD, a U+FFFE (PDFium's mark for a soft hyphen) or a hyphen with the line break straight after it. No source string has a hyphen at a line's end, so such a hyphen is the line's. It removes any other U+00AD and U+FFFE, makes each run of spaces and line breaks one space, and removes a space next to a character from U+3000 to U+9FFF or from U+FF00 to U+FFEF, since a line break between two Chinese characters copies as white space that the source doesn't have. It does this to the source strings and to the copy alike. It looks for each of the page's source strings, in order, where the copy next has the string's first eight characters, and prints `Exact` when each is there whole. Otherwise it prints each that isn't, with the codes of the four characters the copy has where it differs: a ligature copied as one character, such as U+FB03 for `ffi`, shows up there.
   - **What passes:** the look in Acrobat, Chrome and Firefox, and what Acrobat copies: `Exact` for page 1, and for page 2 `Exact`, or `Missing` only for the two columns' strings, `Noto Serif, CFF outlines`, `Noto Sans, TrueType outlines` and the paragraph under each. A viewer may copy two columns side by side a line of each in turn, which says nothing of the file, so a miss in the columns is recorded, not failed. What the other viewers copy is recorded.
10. **The colour sampler only: CMYK colours and images with profiles.**
    - **The look.** Zoom in to 200% or more:
      - every CMYK colour of page 1 is drawn, none missing, as its description lists them;
      - each of the seven images on page 2 shows its four quadrants, none inverted;
      - the damaged PNG, the last image, looks like the plain JPEG, the second.
    - **What is recorded,** and passes either way (RG-02):
      - whether the rich black swatch shows darker than `K 100`;
      - whether the grey PNG, the fourth image, shows its greys from a mid grey to a very light one, as its profile makes them, or from a dark grey to a light one, as a viewer that ignores profiles shows them;
      - whether the P3 JPEG, the first image, shows otherwise than its twin without a profile, the second: a little more saturated, its green and yellow quadrants the most. A viewer that ignores profiles shows the two the same.
    - **What it copies.** Select the text of page 1, copy it, then run check 9's snippet with the path of `TheColourSamplerPassesItsChecks.txt` in its second line, in place of the font sampler's. Then select and copy the text of page 2, and run it again with `$page = 2`.
    - **What passes:** the look in Acrobat, Chrome and Firefox, and `Exact` from Acrobat for both pages. What the other viewers copy is recorded.
11. **The downsampling sampler only: images scaled down.**
    - **The look.** Open the sampler, and `TheDownsamplingSamplerPassesItsChecks-without.pdf` beside it, both at 100%. Each picture is the same in both, upright and in the same colours. In the sampler it doesn't gain:
      - blocks, a grid of small squares, which would show most in the sky;
      - coloured fringes at the balloons' stripes or along the fence;
      - a dark edge, round either of the two ellipses. The pixels outside them are black and transparent, and a viewer can blend a little of that black into a faint line, in both files. It must be no darker in the sampler than in the other file.
    - **What may differ at 100%,** and passes: a picture is a little softer in the sampler, most on a high-density screen; the fence's thin lines make another pattern; and `Grey at 1 bit` is smoother, without the original's speckles.
    - **What is recorded,** and passes either way: what shows at 400%. A scaled picture is softer there than its original, since it has fewer pixels: about half as many each way, and about a quarter for `A palette with tRNS` and `Grey at 1 bit`. The pictures that page 2 keeps as they are look the same in both files.
    - **What it copies.** Select the text of page 1, copy it, then run check 9's snippet with the path of `TheDownsamplingSamplerPassesItsChecks.txt` in its second line, in place of the font sampler's. Then select and copy the text of page 2, and run it again with `$page = 2`.
    - **What passes:** the look in Acrobat, Chrome and Firefox, and what Acrobat copies: `Exact` for page 2, and for page 1 `Exact`, or `Missing` only for headings and for labels under the pictures. A viewer may copy the rows of pictures in another order, which says nothing of the file, so search the copied text for each string the snippet names: every one must be there. What the other viewers copy is recorded.
12. **The image formats sampler only: images of other formats.**
    - **The look.** At 100%, and again at 400%, compare each picture with its own file, which the sampler's description names. Open a WebP or a GIF in a browser, and a BMP or a TIFF in an image viewer, such as Windows Photos. Each looks as its file does, but for what this list names:
      - the pictures with transparency stand on the yellow ground. A browser or an image viewer shows its own ground there;
      - an animation plays in a browser. The sampler shows its first frame.
    - **No dark line.** At 400%, none of the seven pictures with transparency has a dark line around it, between the picture and the yellow ground. The ring at the edge of an ellipse is the picture's own.
    - **What may differ,** and passes:
      - `CMYK, with a press profile`, since many image viewers show such a file without its profile, in stronger colours, or not at all;
      - `In Display P3, turned by orientation 6`, a little less vivid in a viewer that ignores profiles. Its file is on its side in Chrome and Firefox, which ignore a WebP's orientation, and in an image viewer that does. In the sampler it is upright.
    - **What it copies.** Select the text of page 1, copy it, then run check 9's snippet with the path of `TheImageFormatsSamplerPassesItsChecks.txt` in its second line, in place of the font sampler's. Then select and copy the text of page 2, and run it again with `$page = 2`. The scanned pages are pictures, so their words aren't copied.
    - **What passes:** the look and no dark line in Acrobat, Chrome and Firefox, and what Acrobat copies: `Exact`, or `Missing` only for headings and for labels under the pictures, by check 11's rule. What the other viewers copy is recorded.

A viewer passes when all its checks pass. A viewer that can't be checked, such as Preview without a Mac, is recorded as "not checked", with the reason.

## Report template

```markdown
# Viewer check run, YYYY-MM-DD

Checklist: [viewer-check.md](../checklists/viewer-check.md). Files from the `generated-pdfs` artifact of CI run
<run link>, commit <sha>. Checked by <name> on <OS and version>.

## Hello-world file

`HelloWorldTests/HelloWorldPassesEveryValidator.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | |
| Google Chrome | | | | | n/a | |
| Mozilla Firefox | | | | | n/a | |
| macOS Preview | | | | | n/a | |

## Fonts file

`FontsGateTests/FontsGatePassesEveryValidator.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | |
| Google Chrome | | | | | n/a | |
| Mozilla Firefox | | | | | n/a | |
| macOS Preview | | | | | n/a | |

## Text file

`TextGateTests/TextGatePassesEveryCheck.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | |
| Google Chrome | | | | | n/a | |
| Mozilla Firefox | | | | | n/a | |
| macOS Preview | | | | | n/a | |

## Invoice file

`InvoiceGateTests/InvoiceGatePassesEveryCheck.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | |
| Google Chrome | | | | | n/a | |
| Mozilla Firefox | | | | | n/a | |
| macOS Preview | | | | | n/a | |

## Invoice file with object streams

`InvoiceGateTests/InvoiceGateWithObjectStreamsPassesEveryCheck.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | |
| Google Chrome | | | | | n/a | |
| Mozilla Firefox | | | | | n/a | |
| macOS Preview | | | | | n/a | |

## E-invoice file

`EInvoiceGateTests/EInvoiceGatePassesEveryCheck.pdf`, SHA-256 `<hash>`. Its XML, `EInvoiceGatePassesEveryCheck.xml`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly | No repair (Acrobat) | PDF/A bar (Acrobat) | Attachment: listed, saved exactly, opened (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | | | |
| Google Chrome | | | | | n/a | n/a | n/a | |
| Mozilla Firefox | | | | | n/a | n/a | n/a | |
| macOS Preview | | | | | n/a | n/a | n/a | |

## Image sampler

`ImageSamplerTests/EachImageRendersAsPillowReadsIt.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | |
| Google Chrome | | | | n/a | |
| Mozilla Firefox | | | | n/a | |
| macOS Preview | | | | n/a | |

## Composition sampler

`CompositionSamplerTests/TheCompositionSamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | |
| Google Chrome | | | | n/a | |
| Mozilla Firefox | | | | n/a | |
| macOS Preview | | | | n/a | |

## Typography sampler

`TypographySamplerTests/TheTypographySamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly (page 1) | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | |
| Google Chrome | | | | | n/a | |
| Mozilla Firefox | | | | | n/a | |
| macOS Preview | | | | | n/a | |

## Canvas sampler

`CanvasSamplerTests/TheCanvasSamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | |
| Google Chrome | | | | n/a | |
| Mozilla Firefox | | | | n/a | |
| macOS Preview | | | | n/a | |

## Shaping sampler

`ShapingSamplerTests/TheShapingSamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Text copies exactly (page 1) | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | |
| Google Chrome | | | | | n/a | |
| Mozilla Firefox | | | | | n/a | |
| macOS Preview | | | | | n/a | |

## Navigation sampler

`NavigationSamplerTests/TheNavigationSamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Bookmarks (opened by itself?) | Page labels (shown?) | Links | Named destination | Overlap: link followed | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | | | | | |
| Google Chrome | | | | | | | | | n/a | |
| Mozilla Firefox | | | | | | | | | n/a | |
| macOS Preview | | | | | | | | | n/a | |

## Paragraph sampler

`ParagraphSamplerTests/TheParagraphSamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Hyphenated words: `Exact`, or what the snippet printed | Line styles | Inline elements | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | | | |
| Google Chrome | | | | | | | n/a | |
| Mozilla Firefox | | | | | | | n/a | |
| macOS Preview | | | | | | | n/a | |

## Layout sampler

`LayoutSamplerTests/TheLayoutSamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Shadows and clips | Rotated link: where it's clickable | Mirrored text: what it copies | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | | | |
| Google Chrome | | | | | | | n/a | |
| Mozilla Firefox | | | | | | | n/a | |
| macOS Preview | | | | | | | n/a | |

## Font sampler

`FontSamplerTests/TheFontSamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | CFF and CJK text | Page 1's copy: `Exact`, or what the snippet printed | Page 2's copy | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | | | |
| Google Chrome | | | | | | | n/a | |
| Mozilla Firefox | | | | | | | n/a | |
| macOS Preview | | | | | | | n/a | |

## Colour sampler

`ColourSamplerTests/TheColourSamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Rich black darker than `K 100` | Grey PNG's greys: mid to very light, or dark to light | P3 JPEG otherwise than its twin | Page 1's copy: `Exact`, or what the snippet printed | Page 2's copy | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | | | | | |
| Google Chrome | | | | | | | | | n/a | |
| Mozilla Firefox | | | | | | | | | n/a | |
| macOS Preview | | | | | | | | | n/a | |

## Downsampling sampler

`DownsamplingSamplerTests/TheDownsamplingSamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | No blocks, fringes or darker edges at 100% | What shows at 400% | Page 1's copy: `Exact`, or what the snippet printed | Page 2's copy | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | | | | |
| Google Chrome | | | | | | | | n/a | |
| Mozilla Firefox | | | | | | | | n/a | |
| macOS Preview | | | | | | | | n/a | |

## Image formats sampler

`ImageFormatsSamplerTests/TheImageFormatsSamplerPassesItsChecks.pdf`, SHA-256 `<hash>`.

| Viewer | Version | Opens cleanly | Looks right | Each picture as its file | No dark line at 400% | Page 1's copy: `Exact`, or what the snippet printed | Page 2's copy | No repair (Acrobat) | Verdict |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Adobe Acrobat Reader | | | | | | | | | |
| Google Chrome | | | | | | | | n/a | |
| Mozilla Firefox | | | | | | | | n/a | |
| macOS Preview | | | | | | | | n/a | |

**Gate:** pass or fail, for each file. A file passes when Acrobat Reader, Chrome and Firefox all pass it.

Notes: <anything a viewer did differently, with screenshots linked if useful>
```
