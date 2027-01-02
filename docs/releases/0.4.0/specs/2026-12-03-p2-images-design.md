# P2 Images: design

**Status:** approved, 2026-12-03; IM-02 amended 2026-12-27, by IF-01 of the [P4 image formats spec](../../0.14.0/specs/2026-12-27-p4-image-formats-design.md); IM-06 amended 2026-12-30, by IM-13 of the [P5 accessible PDF spec](../../0.15.0/specs/2026-12-30-p5-accessible-pdf-design.md). Release 0.4.0. The third spec for phase P2 of the [design document](../../../design/Maviray.Pdf-Design-Document.md) (draft v0.9). It builds on the [P0 foundations spec](../../0.1.0/specs/2026-11-19-p0-foundations-design.md), the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), the [P2 e-invoices spec](../../0.2.0/specs/2026-11-30-p2-e-invoices-design.md) and the [P2 tables spec](../../0.3.0/specs/2026-12-02-p2-tables-design.md).

## Intent

This spec adds raster images (FR-12), and the fuzzing that the library's parsers of untrusted input need (NFR-10):
- an Image element that draws a JPEG or PNG file in one of three fit modes;
- JPEG data passed through as the file's own, and PNG data passed through where PDF can read it, and decoded where it can't: transparency and interlacing;
- each distinct image embedded once per document;
- the JPEG, PNG and TrueType parsers fuzzed in CI, with every finding replayed in each test run.

The driving invoice gets its logo, the last part of the design document's invoice still missing ("logo in P2").

Fuzzing comes with images because images add more untrusted parsing than any release before, and the fonts spec left its fuzzing to "the fuzzing work in P2". The maintainer chose to fuzz all three parsers now.

**Gate** (IM-11):
- the driving invoice, with a logo that has transparency in its header on every page, passes every check of the invoice gate (L-17), the e-invoice gate (E-10) and the tables gate (TB-10), and holds the logo once;
- the image sampler draws every kind of JPEG and PNG that IM-02 accepts as an independent decoder reads it;
- each of the three parsers has been fuzzed in CI for an hour with no finding left open, and every finding replays in the suite;
- the hello-world, fonts and text gate files are byte for byte those of 0.3.0.

## Goals, non-goals, anti-goals

**Goals**

1. An image is one call: its file, and how it fits its space if not by its width.
2. A phone's photo comes out upright and without its metadata. Its colours are right when it is sRGB or has no colour profile (see the non-goals).
3. A PNG with transparency shows what is behind it, in every viewer of NFR-06.
4. An image drawn on every page, or in every row of a table, is embedded once.
5. A damaged or hostile file is refused at the call, with `InvalidDataException` or `NotSupportedException`. It never crashes the process, hangs, or takes memory out of proportion to the image.

**Non-goals for this spec**

- **Other formats:** GIF, BMP, WebP, TIFF and JPEG 2000 belong to optional packages, later. SVG is P5.
- **Colour profiles.** ICC profiles in JPEG and PNG files, and PNG's gamma and chromaticity chunks, aren't applied. The samples are read as device grey, RGB or CMYK, which viewers take as sRGB. So a photo in a wider colour space, such as the Display P3 of many phones, comes out duller than on the phone. Logos, screenshots and most other images are sRGB, and come out right. Embedded profiles, and CMYK in PDF/A, are P4.
- **Resampling.** Downsampling, recompressing and a target resolution need a JPEG encoder, so they wait, as the design document says.
- **Cropping,** such as a fit that fills its space and cuts off the rest (CSS's `cover`). It needs clipping, which comes with the vector canvas (FR-16).
- **Transforms by the caller:** rotating, flipping, opacity.
- **An image shared between documents,** loaded once as a font is registered once. Each call reads its file, and a document keeps one copy of each distinct file.
- **PNG's `eXIf` orientation, and animation.** A PNG is drawn as stored, and an animated PNG shows its default image.
- **The rest of P2:** Layers (watermarks), components, font fallback, justified text, the vector canvas and the visual regression suite.

**Anti-goals.** This work fails, even if every test passes, if:

- an image is drawn turned, mirrored or distorted other than by `Stretch`, or, when it is sRGB or has no colour profile, in wrong colours, in a viewer of NFR-06;
- a file makes the library crash, hang, use memory out of proportion to its image, or throw anything but `InvalidDataException` or `NotSupportedException` for its content;
- a photo's location, camera details or thumbnails reach the PDF;
- one document holds the same file twice;
- a document without an image comes out different from 0.3.0 by a byte;
- a public name copies one that is distinctive to another library, such as `FitWidth`, `FitHeight` or `FitArea` (L-02);
- the same document and settings give different bytes in deterministic mode, on any platform;
- a fuzzing tool reaches a package.

## Constraints

- Every earlier constraint holds: no runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member, clean-room.
- **From the base class library only:** inflating and deflating through `System.IO.Compression`, the content hash through `System.Security.Cryptography`. PNG's CRC-32 is the library's own, because `System.IO.Hashing` is a package.
- **The codecs are written from the formats' specifications,** clean-room: ITU-T T.81 (JPEG), JFIF 1.02, Adobe Technical Note 5116 (the `APP14` marker), Exif (CIPA DC-008) and TIFF 6.0 for orientation and resolution, the PNG specification (W3C, third edition), and RFC 1950 and 1951.
- **The element protocol is L-03's, and the paging loop L-04's, unchanged.** The Image is a leaf element.
- **Memory** stays the tree, the fonts and the current page (NFR-05). An image's file is part of the tree. Decoded samples live only while their image is written.
- **Fuzzing tools are test-time only,** like qpdf and veraPDF. SharpFuzz and libFuzzer never reach a package.

## Approaches considered

**How far fuzzing goes** (NFR-10).

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. Damage tests in the suite, as the fonts have: every truncation and every changed byte of small files | Cheap, deterministic, and in every build. But not coverage-guided, so it finds only what one change can reach | Kept as the first layer, not alone |
| **B. A, and coverage-guided fuzzing with SharpFuzz and libFuzzer of the JPEG, PNG and TrueType parsers** | Meets NFR-10 as the design document describes it, for every parser. One more work item, and a CI job that runs on Linux only | **Chosen,** by the maintainer (IM-09) |
| C. A now, and B in a later release | A smaller release. But the release that adds the most untrusted parsing would ship without it | Rejected |

**How a JPEG goes into the PDF.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. The file unchanged, as the design document says | The simplest. But a phone's photo carries its location, camera and time, a thumbnail or two, and sometimes a video after the image, into every PDF | Rejected |
| **B. The compressed image unchanged, without its metadata** | The image and its quality are the file's own. Only segments that carry metadata are dropped, from the walk of the markers that the call makes anyway | **Chosen** (IM-05) |
| C. Decode and encode again | Could resample too. But it needs a JPEG encoder, and loses quality | Rejected |

**The fit modes.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. The design document's four: FitWidth, FitHeight, FitArea and Stretch | The names are another library's (L-02). And fitting the height gives what fitting the area gives wherever the image fits, and an error elsewhere | Rejected |
| **B. Three of our own: `Width`, `Contain` and `Stretch`** | Each behaves differently. `Contain` is CSS's name for the same fit | **Chosen** (IM-03) |
| C. CSS's five, with `cover`, `none` and `scale-down` | `cover` needs clipping. `none` and `scale-down` size an image by its pixels, which a print layout seldom wants | Rejected |

**How the call takes the fit.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. A descriptor that the call returns, `Image(data).FitWidth()`, another library's shape | Room for more settings later. But a public type for one setting today | Rejected |
| **B. A parameter, `Image(data, ImageFit.Contain)`** | One method per source, as `Cell(columnSpan: 2)` is (TB-01) | **Chosen** (IM-01) |

**Where a damaged PNG is found.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. Where it is decoded, when it is written | Only PNGs with transparency or interlacing are inflated. But a damaged PNG that passes through reaches the viewer, and one that is decoded fails in the middle of `Save` | Rejected |
| **B. At the call: every PNG is inflated once and checked** | The call refuses what can't be drawn, on the caller's stack. Each PNG costs one inflate more | **Chosen** (IM-02) |

**PNG transparency.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. A colour key (`/Mask`) for grey and RGB with `tRNS`, and a soft mask for the rest | Grey and RGB with a key pass through undecoded. But there are two ways to draw transparency, and a palette with `tRNS` needs the soft mask anyway | Rejected |
| **B. A soft mask (`/SMask`) for every PNG with transparency** | One way, which the design document already gives | **Chosen** (IM-06) |

**Colour profiles.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. In P4, as the design document plans** | Nothing new to build. But a photo in a wider colour space than sRGB, as many phones take them, comes out duller until P4 | **Chosen,** by the maintainer: this release's images are mainly logos and documents' pictures, which are sRGB |
| B. RGB and grey profiles now, embedded once as an `ICCBased` colour space, which PDF/A-2 allows | Phones' photos come out right in colour-managed viewers. But it needs a reader for profiles, one more untrusted parser, and tests that convert colours, since Pillow ignores profiles too: about half a work item | Rejected for 0.4.0 |

## Design

Decisions carry ids IM-01 to IM-12. Others are cited as "TB-nn" (tables), "E-nn" (e-invoices), "L-nn" (layout), "T-nn" (text), "F-nn" (fonts) and "D-nn" (P0 foundations). Internal type names are working names; each plan fixes them. Public names are fixed by IM-01.

### IM-01 Public names

| Concept | Name | |
| --- | --- | --- |
| An image | `.Image(byte[] data, ImageFit fit = ImageFit.Width)` and `.Image(string path, ImageFit fit = ImageFit.Width)`, extension methods of `IContainer` that return nothing, as `HorizontalLine` does | |
| How it fits its space | `enum ImageFit { Width, Contain, Stretch }` | *own*, for `FitWidth`, `FitHeight` and `FitArea` |

```csharp
page.Header().Row(row =>
{
    row.Flex().Text("Rechnung").FontSize(20).Bold();
    row.Fixed(120).Height(40).AlignRight().Image(logo, ImageFit.Contain);
});
page.Content().Column(column =>
{
    column.Item().Image("photo.jpg");                           // as wide as the column
    column.Item().Height(200).Image(chart, ImageFit.Stretch);   // fills 200 pt, whatever its shape
});
```

There is no overload for a stream. Each save runs the compose callback again, possibly on several threads at once (L-11), and a stream can be read only once. A caller with a stream reads it into an array first, outside the callback.

**Checks at the call,** as L-02:
- A null `data` or `path` throws `ArgumentNullException`, and a `fit` that isn't one of the three throws `ArgumentOutOfRangeException`.
- A path's file is read at the call, with `File.ReadAllBytes`'s exceptions.
- The image is read at the call (IM-02). A file that is neither a JPEG nor a PNG, or a kind that IM-02 doesn't accept, throws `NotSupportedException`. A damaged one throws `InvalidDataException`. The message names the file's format and what is wrong, for example `The PNG is damaged: its image data ends before its last row.` or `The JPEG is lossless (SOF3), which PDF can't hold.` Plans pin the wording.
- A save writes the image as its call read it. Changing the array or the file afterwards changes only later saves, whose callbacks read it again.

### IM-02 What the call reads

The format is known by its signature: `FF D8 FF` for JPEG, and PNG's eight bytes. Anything else throws `NotSupportedException`.

*Amended 2026-12-27, by [P4 image formats, IF-01](../../0.14.0/specs/2026-12-27-p4-image-formats-design.md):* once `ImageFormats.Register()` has been called, the call also reads WebP, GIF, BMP and TIFF files, and without it the message for such a file names the package that reads it.

**JPEG.** The call walks the file's markers from `SOI` to `EOI`, without decoding the compressed data.

| Accepted | Refused with `NotSupportedException` |
| --- | --- |
| Baseline (`SOF0`), extended (`SOF1`) and progressive (`SOF2`) frames, Huffman-coded, at 8 bits | 12-bit, lossless (`SOF3`), hierarchical (`SOF5` to `SOF7`) and arithmetic-coded (`SOF9` to `SOF11`, `SOF13` to `SOF15`) frames |
| 1, 3 or 4 components | 2 components, or more than 4 |
| A frame whose height is in its header | A height of 0, which a `DNL` marker gives later |

- **Damaged,** with `InvalidDataException`: a segment whose length runs past the end of the file, a frame header that its length doesn't match, no frame header before the first scan or a second one, no scan, or a file that ends before `EOI`.
- The compressed data isn't decoded, so damage inside it reaches the PDF. A viewer draws what it can of it, as it would draw the file.
- **It also reads** the JFIF density (`APP0`), the Adobe marker's transform (`APP14`), and the Exif orientation and resolution (`APP1`). A damaged Exif block is ignored, not refused: the image itself is whole, so it is drawn with orientation 1 and no resolution from Exif.

**PNG.**
- **Every colour type and bit depth of the specification:** grey at 1, 2, 4, 8 or 16 bits, RGB at 8 or 16, palette at 1, 2, 4 or 8, grey with alpha and RGB with alpha at 8 or 16. Interlaced (Adam7) or not.
- **Chunks:** `IHDR` first; `PLTE` before the image data, which a palette image must have and an RGB image may have and is ignored; `IDAT` chunks one after another; `IEND`. `tRNS` and `pHYs` are read. Every other ancillary chunk is skipped, so an animated PNG shows its default image. An unknown critical chunk throws `NotSupportedException`.
- **CRCs:** each chunk the call reads must have its CRC-32 right. The chunks it skips aren't checked.
- **The image data** is inflated at the call. It must hold every row of every pass, each with a filter type from 0 to 4, and end there. A palette index past the palette's end is damaged.
- **A limit:** a PNG whose decoded samples and soft mask together take more than 256 MiB throws `NotSupportedException`. The samples take width × height × channels × bit depth ÷ 8 bytes, and a `tRNS` mask width × height more (IM-06). `IHDR` and `tRNS` give both before anything is inflated. That allows 8,192 × 8,192 pixels of RGB with alpha at 8 bits. Inflating stops one byte past the last row, so no file inflates past the limit.

### IM-03 Size and fit

An image's **aspect ratio** is that of its pixels as drawn: after its Exif orientation, which swaps width and height for orientations 5 to 8, and with each axis at its own resolution.

Its **own size** is its pixels at its resolution, 72 points to the inch. The resolution is:
- for a PNG, its `pHYs`, when its unit is the metre;
- for a JPEG, its JFIF density when its unit is dots per inch or per centimetre, otherwise Exif's `XResolution` and `YResolution` in their `ResolutionUnit`;
- otherwise, or where it is zero, 96 pixels to the inch, as browsers draw images.

| Fit | Size in a space of w × h |
| --- | --- |
| `Width`, the default | w wide, and as tall as its aspect ratio makes it |
| `Contain` | the largest size of its aspect ratio within w × h |
| `Stretch` | w × h, whatever its aspect ratio |

- Where the space is infinitely wide, as in a Row's `Auto` item or a table's flexible column at an infinite width (TB-02), w is the image's own width.
- Its size is its measurement. It draws at the top left of its space, and an `Align` places it, as any element.
- `Contain` and `Stretch` take the height they are given. In a Column, or a table's row, that is what is left of the page: with little left, they come out that small. So they belong in a `Height`, or in an item whose height is set, and their XML docs say so. In a space with no height, within L-03's tolerance, they are `None`, so at the foot of a page they move to the next one rather than vanish.
- An image whose size is zero on either axis, as the writer rounds it (D-03: four decimals), is `Full` and draws nothing, so no degenerate matrix reaches the PDF.

### IM-04 The Image element

| Element | Measure | Draw |
| --- | --- | --- |
| `Image` | `Width`: `Full` when its height fits the space within L-03's tolerance, otherwise `None` with its size. `Contain` and `Stretch`: `Full`, but `None` in a space with no height (IM-03) | The image, at its measured size |

- It never splits. A `None` moves it to the next page. On a page where the content has drawn nothing, L-04's error names it: its path ends in `Image`, and the message gives its size and the space.
- It has no state, so `Reset` does nothing.
- The layout pass reads and writes nothing (L-04). An image's size comes from what the call read.

### IM-05 JPEG in the PDF

A JPEG is an image XObject:
- `/Filter /DCTDecode`, `/Width` and `/Height` from the frame header, `/BitsPerComponent 8`, and `/ColorSpace` `/DeviceGray`, `/DeviceRGB` or `/DeviceCMYK` for 1, 3 or 4 components;
- with 4 components, `/Decode [1 0 1 0 1 0 1 0]`, because CMYK JPEGs store their values inverted, as Adobe's do. Browsers and image libraries such as Pillow read every CMYK JPEG that way, with an Adobe marker or without, so the PDF does too;
- with 3 components whose ids are `R`, `G` and `B`, and neither a JFIF nor an Adobe marker, `/DecodeParms << /ColorTransform 0 >>`, because such a file holds RGB, not YCbCr.

Its data is the file's, without its metadata:
- From `SOI` to `EOI`, the tables, the frame and scan headers and the compressed data are kept, in order and unchanged.
- `APP14` (Adobe) is kept. `APP0` is kept only when it is JFIF's, and then without its thumbnail: its thumbnail size becomes 0 × 0, and the thumbnail's bytes go.
- Every other `APPn` segment, JFXX's thumbnails among them, and every `COM` segment is dropped, before the first scan and between scans.
- Anything after `EOI` is dropped.

So the compressed image is the file's own, and a photo's Exif data (location, camera, time), its thumbnails, its colour profile and a video appended after the image don't reach the PDF.

**Orientation.** An Exif orientation from 2 to 8 is applied when the image is drawn, by the matrix that places it (IM-07). The image appears as the camera was held, and its data stays as stored. An orientation outside 1 to 8, or none, is 1.

### IM-06 PNG in the PDF

| PNG | In the PDF |
| --- | --- |
| Grey, RGB or palette, not interlaced, without `tRNS` | Its `IDAT` data unchanged, joined, with `/Filter /FlateDecode` and `/DecodeParms << /Predictor 15 /Colors c /BitsPerComponent b /Columns w >>`. A palette becomes `[/Indexed /DeviceRGB n <…>]`, where n is the palette's last index and the string holds `PLTE`'s bytes |
| With an alpha channel or `tRNS`, or interlaced | Decoded, then written as a colour image, with an `/SMask` image of the same size if it has transparency. Both are Flate-compressed at the document's level (D-08) |

- A decoded colour image keeps its colour type and bit depth: grey at 1, 2, 4, 8 or 16 bits, RGB at 8 or 16, and palette as `/Indexed` at 1, 2, 4 or 8.
- The soft mask is `/DeviceGray`. An alpha channel keeps its bit depth. `tRNS` gives 8 bits: a pixel is transparent where it matches the key colour (grey and RGB), or as transparent as its palette entry says.
- 16 bits stay 16 bits, which PDF 1.5 allows.
- PNG's alpha isn't premultiplied, which is what a soft mask expects, so there is no `/Matte`.
- *Amended 2026-12-30, by [P5 accessible PDF, IM-13](../../0.15.0/specs/2026-12-30-p5-accessible-pdf-design.md):* a pixel that is fully transparent takes the colour of the visible pixel nearest to it.
- The chunks that describe colour, `gAMA`, `cHRM`, `sRGB` and `iCCP`, are ignored. The samples are read as sRGB, which PDF/A's OutputIntent declares.

### IM-07 Writing and sharing

- **When.** An image is written when it is first drawn, in the render pass. Its XObject and soft mask go to the output then, between pages, and the writer keeps only their references. A PNG that needs decoding is decoded then, and its samples are dropped once written (NFR-05).
- **Once per file.** Images are told apart by the SHA-256 of their files' bytes. However many calls, pages and fit modes draw one file, the document holds one XObject for it. Two files with the same pixels are two images.
- **Pages.** A page's `/Resources` (D-06) gains `/XObject`, with the images that page draws, named `/Im1`, `/Im2` and so on, in the order the document first draws them. An image is drawn as `q`, a `cm` matrix that places and sizes it and applies its orientation, its `Do`, and `Q`.
- **Transparency.** A page that draws an image with a soft mask gets `/Group << /Type /Group /S /Transparency /CS /DeviceRGB >>`, so viewers blend it in one colour space.
- **Streams.** D-08's writer owns `/Length` and `/Filter`, and still does. Image data that is already compressed, a JPEG's or a PNG's `IDAT`, is written as it is, with its own filter, at every compression level.
- Nothing new depends on time, platform or order, so deterministic mode (L-13) holds.

### IM-08 PDF/A

- A CMYK JPEG in PDF/A-2b or PDF/A-3b is refused before anything is written, with `InvalidOperationException`, as E-04's other refusals. PDF/A's device colours must match its sRGB OutputIntent, and colour profiles come in P4. The message gives the image's size in pixels, and says to convert it to RGB or to leave the conformance unset.
- Everything else of IM-05 and IM-06 is PDF/A-2 and PDF/A-3: grey and RGB under the sRGB OutputIntent, palettes on RGB, soft masks (PDF/A-2 allows transparency) and 16 bits. No image has `/Interpolate true`, `/Alternates` or `/OPI`.
- veraPDF checks both the sampler's PDF/A-2b version (IM-11) and the e-invoice with its logo.

### IM-09 Fuzzing

Two layers (NFR-10) hold the parsers to one contract: **a file is accepted, or refused with `InvalidDataException` or `NotSupportedException`.** Anything else is a finding: another exception, a stack overflow, more than 10 seconds or 2 GB on one file.
- For an image, accepted means that the call reads it and a one-page document that draws it is written.
- For a font, it means that `TrueTypeFont.Load`, every lookup and a subset of the glyphs it maps work, as `DamagedFontTests` has it (F-02).

**Damage tests in the suite,** as `DamagedFontTests`: deterministic, and in every build. For one small file of each kind IM-02 accepts, every truncation and every single changed byte, with the values the plans set. A PNG's CRCs are put right after the change, so the change reaches the data. A sample of the accepted files is written into documents that `qpdf --check` accepts.

**Coverage-guided fuzzing** with SharpFuzz and libFuzzer:
- A project `tests/Maviray.Pdf.Fuzz`, outside `dotnet test` and never packed, has three targets: `font`, `jpeg` and `png`. Each applies the contract to the bytes libFuzzer gives it. The `png` target puts every chunk's CRC right before it reads, so the fuzzer gets past them.
- A workflow `.github/workflows/fuzz.yml` runs on Linux. It instruments `Maviray.Pdf.dll` with SharpFuzz, runs the three targets side by side, and fails with each finding's input as an artifact. It runs:
  - on each pull request that changes a parser, the fuzz project or the workflow, for an hour per target;
  - weekly, and by hand with a duration, 30 minutes per target by default. GitHub runs these only from the default branch, `main`, so they start once 0.4.0 is released. Until then, the pull requests' runs are the ones that count.
- The fuzz job isn't a required check, so it doesn't hold a pull request back. A finding it reports is fixed before the pull request merges.
- **The corpus** lives in the test project, one folder per target: the seeds, which are the damage tests' files and the test fonts, and every finding, minimised. A test replays every file against the contract in every build, so a fixed finding stays fixed.
- A finding is fixed test first: its file joins the corpus and fails, then passes with the fix.

### IM-10 What doesn't change

- A document without an image is written as in 0.3.0, byte for byte. The hello-world, fonts and text gate files keep the SHA-256 values that the [0.3.0 index](../../0.3.0/README.md) lists, and so do the invoice and e-invoice files until P2.14 gives them their logo. Each work item's log records the comparison.
- A fix for a font finding changes no font that loads today, so the fonts and text gate files keep their hashes through P2.13 too.

### IM-11 Image gate

**The driving invoice** (L-17) gets a logo: a PNG with an alpha channel, made for the tests and no one's real mark, at the right of its page header, in a `Contain` fit. The rest of the invoice doesn't change. Its layout is adjusted, if need be, so that it still runs to 10 pages with every item on its page, as TB-10 required.

It passes when:
- every check of L-17, E-10 and TB-10 holds, with the e-invoice still PDF/A-3b and passing veraPDF and Mustang;
- `pdfimages -list` shows the logo with its soft mask on each of the 10 pages, as the same two objects on every page;
- page 1's render shows the logo where its layout puts it, each pixel within a tolerance of the logo composited on white as Pillow reads it;
- no diagnostic is raised.

**The image sampler,** a second test document, covers what the invoice doesn't:
- JPEG in grey, RGB, CMYK with and without an Adobe marker, and progressive, and each Exif orientation;
- PNG of each colour type at each bit depth, interlaced and not, and palette, grey and RGB with `tRNS`;
- each fit mode, an image in a Row's `Auto` item, and one file drawn twice.

Its images are made for the tests. It passes when:
- `qpdf --check` reports no errors, and a version without the CMYK JPEGs passes veraPDF as PDF/A-2b;
- `pdfimages -list` shows each image with the filter, colour space, bit depth and soft mask that IM-05 and IM-06 give it, and the file drawn twice once;
- each JPEG's stream is its file without the segments IM-05 drops: the compressed data unchanged, and no Exif, thumbnail or comment;
- each image's render matches the image as Pillow reads it, turned by its orientation and composited on white:
  - a PNG within one level per channel;
  - a JPEG within a tolerance the plan pins, because JPEG decoders may round differently;
  - a CMYK JPEG within a tolerance that tells an inverted image from a right one, because viewers convert CMYK to RGB in different ways. Pillow reads every CMYK JPEG as inverted, as IM-05 does, so it is a fair judge of both kinds.

The viewer checklist describes the invoice's logo, and the sampler joins the viewer check. Viewers differ most in images: CMYK, 16 bits and soft masks.

### IM-12 Documentation and delivery

As TB-11. When 0.4.0 is released, the README's planned API shows its logo again, as the design document's example does, and its note no longer says that images come later. Its code compiles against 0.4.0.

This spec, the release index and the design document's amendments (draft v0.9) ship in one docs pull request. The amendments:
- the image options: the fit modes are `Width`, `Contain` and `Stretch`, and an image without a resolution is drawn at 96 pixels to the inch (IM-03);
- the JPEG row: the compressed data passes through without its metadata, and every CMYK JPEG gets the inverting `/Decode` array (IM-05);
- the image options: a PNG of more than 256 MiB decoded, its soft mask included, is refused (IM-02);
- the testing table: damage tests run in every build, fuzzing runs on every change to a parser and weekly, and its findings replay in every build (IM-09);
- the roadmap: 0.4.0 carries images and parser fuzzing.

## Work items

They run in order, because each builds on the one before.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P2.11** Image and JPEG | IM-01, IM-03, IM-04 and IM-07; IM-02 and IM-05 for JPEG; IM-08; IM-09's damage tests for JPEG | Each fit mode in a fixed space and at an infinite width; the own size from each resolution; `None`, and the empty-page error with its path; each orientation's matrix; the segments kept and dropped; the CMYK `/Decode`; one XObject per file; the PDF/A refusal; the checks at the call; the API listing | The image sampler's JPEG pages pass IM-11's checks, and every gate file keeps its 0.3.0 hash |
| **P2.12** PNG | IM-02 and IM-06 for PNG; IM-07's soft masks and page groups; IM-09's damage tests for PNG | Each colour type and bit depth, passed through or decoded; Adam7; `tRNS` of each kind; the limit; CRCs; damaged data refused at the call | The image sampler passes IM-11's checks, its PDF/A-2b version included |
| **P2.13** Parser fuzzing | IM-09's fuzzing and corpus, for fonts, JPEG and PNG | The corpus replay; the `png` target's CRC repair | Its pull request's fuzz run, an hour per target, leaves no finding open |
| **P2.14** Invoice gate with a logo | IM-11's invoice | The gate tests with every check | Both invoice gates pass in CI, and the viewer checklist describes the logo and the sampler |

## Risks

- **SharpFuzz on .NET 10.** P2.13 starts by instrumenting the library and running one target. If SharpFuzz can't, the plan stops there, and the maintainer chooses between another engine and the damage tests alone.
- **Viewers differ in images.** CMYK inversion, 16 bits and soft masks are where they disagree. CI renders with poppler only, so the viewer check covers Acrobat, Chrome, Firefox and Preview.

## Left to the builder

- Internal type and member names, in the namespace `Maviray.Pdf.Imaging` that the design document gives the codecs.
- How the PNG decoder streams, and how often a PNG is inflated.
- How the test images are made: by a test-side encoder, by Pillow, or as committed files, as long as Pillow reads each one.
- The logo's design within IM-11, and the sampler's content.
- The exact wording of messages, and the tolerances, which plans pin in tests.
- The fuzz targets' internals, and which fonts seed the corpus.
