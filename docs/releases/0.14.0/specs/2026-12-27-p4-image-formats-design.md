# P4 image formats: design

**Status:** approved, 2026-12-27, in [#249](https://github.com/Maviray/pdf/pull/249); a note added to IF-02 the same day, one each to WP-02 and WP-03 on 2026-12-28, and to IF-02, IF-03 and TF-01 to TF-05 on 2026-12-29. Release 0.14.0. The third and last spec for phase P4 of the [design document](../../../design/Maviray.Pdf-Design-Document.md), which this spec amends to draft v0.22. It builds on:
- the [P0 foundations spec](../../0.1.0/specs/2026-11-19-p0-foundations-design.md), for numbers, memory and streams (D-03, D-05, D-08);
- the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), for the settings, deterministic mode, diagnostics, the packages and the public API listing (L-11, L-13 to L-16);
- the [P2 images spec](../../0.4.0/specs/2026-12-03-p2-images-design.md), for how images are read, sized, written and shared, PDF/A's rules for them, and the fuzzing of the parsers (IM-01 to IM-09). This spec adds to its IM-02 (IF-01);
- the [P2 text, canvas and rendering spec](../../0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md), for the approved renders (VR-01 to VR-05);
- the [P4 object streams, colour profiles and CMYK spec](../../0.12.0/specs/2026-12-21-p4-object-streams-colour-design.md), for object streams, colour profiles and the gate files (OS-01, OS-02, IC-01 to IC-05, RG-02);
- the [P4 image downsampling spec](../../0.13.0/specs/2026-12-24-p4-image-downsampling-design.md), for the JPEG decoder and encoder, the scaling and the profiles' tags (DS-01 to DS-07, JD-01 to JD-03, JE-01, JE-02, IC-06).

## Intent

The library draws JPEG and PNG files and refuses every other image. But pictures from the web are often WebP, old logos are GIF or BMP, and scanned documents and print artwork are TIFF. This spec adds an optional package, `Maviray.Pdf.Images`, which reads these four formats with decoders written in C#. One line at startup switches it on, and the usual `Image` call then takes every format.

It also ends phase P4: every sample passes the checks with object streams on, and object streams stay a setting that is off unless set (OS-03).

**Who it serves:**
- applications whose users upload pictures, where the code can't know the format of the next file;
- shops and catalogues, whose photos are WebP;
- offices that put scanned contracts, letters and receipts into a document, page by page;
- print and design work, whose artwork is a CMYK TIFF.

The invoice, the library's driving document, draws a PNG logo and doesn't change.

**The maintainer's calls, 2026-12-27:**
- **Lossy WebP** is stored as a JPEG of quality 90, with an option to keep the exact pixels. It was the author's recommendation ("lets go with A").
- **How much of TIFF:** what scanners and design programs write, with a choice of page ("go with A").
- **How it plugs in:** one package and one line at startup, after which `Image` takes every format. The decoder interface stays internal ("A").
- **Object streams** stay off unless set ("A").
- **The behaviour below** was played back to the maintainer and approved ("approved. write the specs"): the first page of a TIFF drawn when none is chosen, with a diagnostic that counts the others; the first frame of an animation, with none; exact pixels as a setting for each document; size, rotation, transparency and colour profile read from the file; downsampling; PDF/A's rule for CMYK; damaged files refused, and images that take more than 256 MiB decoded; the comparison with an independent library; and the sampler.

What was settled after that is marked as the author's call.

**The gate:** RG-02, an image formats sampler with its renders approved, its pixels checked against Pillow's, every gate file kept as it was, and P4's own gate: every sample passes qpdf and veraPDF with object streams on.

## Goals, non-goals, anti-goals

**Goals**

1. After one call at startup, `Image` draws a WebP, GIF, BMP or TIFF file as it draws a JPEG or a PNG: at its size, turned as it says, with its transparency and its colour profile.
2. Every page of a multi-page TIFF can be drawn, and no page is left out silently.
3. An image that its file stores without loss is written without loss. A lossy WebP is written as a JPEG of about twice its size, or without loss when the document asks for it.
4. A fax-compressed or JPEG-compressed TIFF page stays about as small as it is in its file.
5. A file is accepted or refused when it is read, never while the document is written (IM-09).
6. Every file is written with the same bytes on every platform.
7. A document that draws only JPEG and PNG files is written as in 0.13.0, byte for byte, with the package or without it.
8. Without the package, the error for one of the four formats says which package and which call read it.

**Non-goals for this spec**

- **A public decoder interface.** It can be made public later without breaking anything.
- **Other formats,** such as HEIC, AVIF, JPEG 2000 and SVG, which is P5.
- **Animation,** and a choice of its frame. The first frame is drawn.
- **Rare TIFFs:** BigTIFF, Lab and other colour spaces, floating-point and 32-bit samples, the old JPEG compression (6), and pages in more than four inks.
- **Writing** any of these formats.
- **A choice of the quality** of a lossy WebP's JPEG.
- **Object streams on by default** (OS-03).
- **Speed work** such as SIMD. The gate records the time.

**Anti-goals.** This work fails, even if every test passes, if:

- a document that draws only JPEG and PNG files differs from 0.13.0's by a byte, or the core package gains a dependency;
- an image is shifted, cropped, mirrored, turned the wrong way, recoloured, inverted, or drawn at another size than its file says;
- a page of a scan goes missing without the caller hearing of it;
- a file fails while the document is written, after the call accepted it;
- a small, hostile file hangs the library or takes unbounded memory;
- a file's bytes differ between platforms;
- memory grows with the decoded size of the document's images;
- a public name copies one that is distinctive to another library.

## Constraints

- **Every earlier constraint holds:**
  - no runtime dependencies, no native code (NFR-01);
  - trimming- and AOT-safe (NFR-02), so no assembly scanning finds the package: the caller calls it;
  - `net10.0` only;
  - one type per file, and tests first;
  - only the fluent API and the registries public, with XML docs on every public member;
  - clean-room.
- **The decoders are written from specifications,** clean-room, as IM-02's:
  - WebP: RFC 9649, for the container and the lossless format, and RFC 6386's text, for the lossy one. The reference source attached to RFC 6386, its section 20, isn't read;
  - GIF: CompuServe's GIF89a specification;
  - BMP: Microsoft's documentation of the bitmap headers and compressions;
  - TIFF: TIFF 6.0, Adobe's TIFF Technical Notes for JPEG and Deflate, and ITU-T T.4 and T.6 for fax;
  - no other library's code is a reference. *The author's call: where a table is copied from an RFC's text, `THIRD-PARTY-NOTICES.md` names the RFC and carries the BSD licence that its code components come under.*
- **The parsers' contract** (IM-09): an image is accepted, or refused with `InvalidDataException` or `NotSupportedException`, when it is read. Every decoder is fuzzed (NFR-10).
- **The same bytes on every platform:** the decoders and every conversion use integers only.
- **Memory:** a document holds each image's compressed data until it is written, as it does now, and the decoded pixels of one image at a time (D-05, NFR-05).
- **The element protocol, the layout and the benchmarks don't change,** so the allocation guard's ceilings and the file-size targets stay.

## Approaches considered

**How a lossy WebP is stored.** PDF has no filter for WebP. Measured on three photos of the Kodak set at WebP quality 80. The maintainer chose A, the author's recommendation.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. As a JPEG of quality 90, with an option for exact pixels** | About 1.8 times the WebP's size. The photo is compressed a second time, which is hard to see at this quality | **Chosen** |
| B. Exact pixels, always | Nothing more is lost, but it takes about 9 times the WebP's size with PNG's predictors, and 13 times as the library writes decoded images today | Rejected |
| C. Exact pixels, unless `DownsampleImages` is on | No image loses quality unasked, but files are large by default | Rejected |

**How much of TIFF.** The maintainer chose A, the author's recommendation.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Scans and design exports:** every common compression, fax and JPEG among them; black and white, grey, palette, RGB and CMYK; every page | Covers what offices and designers have. Fax and JPEG are about half the work on TIFF | **Chosen** |
| B. Simple images only, without fax or JPEG, first page only | About half the work, but refuses most scanned documents | Rejected |
| C. A, and the rare variants: Lab, floating point, the old JPEG compression | Much more to write and test, for files few people have | Rejected |

**How the package plugs in.** `Image` reads its file at the call (IM-01), before the document's settings are known, so a format can't be a setting. The maintainer chose A, the author's recommendation.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. One package and one line at startup; `Image` then takes every format; the interface stays internal** | The caller needn't know a file's format. The line can be forgotten, so the error names it. What is internal can be opened later, and what is public can't be taken back | **Chosen** |
| B. A call for each format | Nothing at startup, but the caller must find out each file's format | Rejected |
| C. A, with a public decoder interface | Anyone can add a format, but the interface must stay stable, and it would be designed before anyone asked for it | Rejected |

**Object streams by default.** On the gate files, they save 4 to 10%, 37% on the navigation sampler with its many links, and next to nothing where images fill the file. The maintainer chose A, the author's recommendation.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Off unless set** | Files stay readable by older and simpler tools, and a caller with large or link-heavy files adds one line | **Chosen** |
| B. On, with a setting to turn them off | Every file is a little smaller, but every document's bytes change, every gate file needs the viewer check again, and readers older than PDF 1.5 can't open any file | Rejected |

**When an image is decoded.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Decoded once at the call, without keeping the pixels, and again when it is written** | Damage is found at the call, and memory stays bounded, as for a PNG (IM-02). It costs a second decoding | **Chosen** |
| B. Decoded once at the call, and the pixels kept | Faster, but memory grows with every image in the document | Rejected |
| C. Its header read at the call, and decoded when it is written | Fast, but a damaged file fails halfway through a save | Rejected |

**A page of several strips.** TIFF writers often split a page into strips that are each compressed on their own: the scan of a page that Pillow writes has 17. *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Joined into one image:** fax strips decoded and coded again as one Group 4 image, and JPEG strips joined with restart markers | Nothing is lost, and the page stays small: 51 KB for a scanned invoice page at 300 pixels per inch, where Flate takes 82 KB. It needs a small Group 4 encoder | **Chosen** |
| B. One PDF image for each strip | No encoder, but viewers show fine lines between the strips | Rejected |
| C. Decoded and Flate-compressed | The least code, but scans grow by more than half, and photos by several times | Rejected |

## Design

The decisions have ids, so plans and tests can refer to them. NA is the public names, IF the package and what holds for every format, WP WebP, GF GIF, BP BMP, TF TIFF, OS object streams, continuing the P4 object streams, colour profiles and CMYK spec's, and RG the release's gate.

### NA-01 Public names

| Concept | Name | Package |
| --- | --- | --- |
| Switching the formats on | `static void ImageFormats.Register()` | `Maviray.Pdf.Images` |
| How many pages a TIFF has | `static int TiffFile.PageCount(byte[] data)` and `(string path)` | `Maviray.Pdf.Images` |
| One page of a TIFF | `.Tiff(byte[] data, int page, ImageFit fit = ImageFit.Width)` and `(string path, int page, ImageFit fit = ImageFit.Width)`, extension methods of `IContainer`, in `TiffFile` | `Maviray.Pdf.Images` |
| Exact pixels | `SettingsBuilder ExactPixels(bool value = true)`, an extension method of `SettingsBuilder`, in `ImageFormats` | `Maviray.Pdf.Images` |
| Pages of a TIFF left out | `DiagnosticKind.ImagePagesLeftOut`, with the value 6 | `Maviray.Pdf` |

All are in the namespace `Maviray.Pdf`, as the other packages' are.

```csharp
ImageFormats.Register();                          // once, when the application starts

column.Item().Image("photo.webp");                // the same call as for a JPEG
column.Item().Height(40).Image(logo, ImageFit.Contain);

var scan = File.ReadAllBytes("contract.tif");
for (var page = 1; page <= TiffFile.PageCount(scan); page++)
{
    column.Item().Tiff(scan, page);
}
```

**Checks at the call,** as IM-01 has them:
- `Tiff` and `PageCount` throw `ArgumentNullException` for null, and `File.ReadAllBytes`'s exceptions for a path.
- Pages count from 1. A `page` below 1 or past the last throws `ArgumentOutOfRangeException`, which gives the number of pages.
- A file that isn't a TIFF throws `NotSupportedException`, and a damaged one `InvalidDataException`.
- `Tiff`, `PageCount` and `ExactPixels` work without `Register`. *The author's call: they name the package already.*

### IF-01 The package and its registration

- **`Maviray.Pdf.Images`** holds the four decoders. It depends on `Maviray.Pdf` of exactly its own version (L-15) and on nothing else, and ships with the other packages from the same commit.
- **`Register`** makes `Image` recognise the four formats, for the whole process, from then on. It can be called again, and from several threads, without harm.
- **How it reaches the core.** The core keeps an internal list of formats, each a signature and a reader, and lets the package see its internals, as the tests do. *The author's call: the packages' versions are pinned to each other, so an internal interface between them can't break a caller.*
- **Signatures:** `RIFF`, four bytes, then `WEBP`; `GIF87a` or `GIF89a`; `BM`; and `II` or `MM`, then 42, for TIFF, or 43, for a BigTIFF, which is recognised so that it is refused by name. JPEG and PNG are tried first, and are read as before.
- **Without `Register`,** a file with one of the four signatures throws `NotSupportedException`, whose message names the format, the package and the call. A file of no known format keeps today's message without the package, and with it the message names all six formats.

This adds to IM-02, whose "Anything else throws `NotSupportedException`" then holds for files that no registered format recognises.

### IF-02 What the call reads

- **The whole image, at the call.** The file is walked and its image data decoded to its last pixel, without keeping the pixels, so damage is found there (IM-09). What the PDF needs later is copied: the compressed data of the image drawn, its palette and its profile. Changing the array afterwards changes nothing, as IM-01 has it.
- **Damage is refused** with `InvalidDataException`: a structure that runs past the end of the file, a value the format doesn't allow, compressed data that is wrong or ends early, and an index past the end of its palette. *The author's call: some viewers fill in what is missing. This library refuses it, as it does for a PNG, so a caller never sends out half a picture unknowingly.*

  *Noted 2026-12-27, from [P4.10](../execution-logs/2026-12-27-issue-250-images-package.md)'s review:* that is about the picture. A GIF that ends inside its image data, after its last pixel, is read: it lacks only the end code, padding, the empty block or the trailer, and nothing of the picture. A colour profile that runs past the end of the file is ignored with a diagnostic, as every profile that can't be used (IC-05).
- **A kind that this spec doesn't accept** is refused with `NotSupportedException`, whose message names the kind.
- **A limit:** an image whose decoded samples and soft mask take more than 256 MiB is refused with `NotSupportedException`, from its header, before anything is allocated, as a PNG is (IM-02). The samples are counted as IF-03 writes them, and a lossy WebP's as RGB. JPEG data that goes into the PDF unchanged (TF-05) isn't decoded, so it isn't counted, as a JPEG file's isn't.

  *Noted 2026-12-29, from [P4.13](../execution-logs/2026-12-29-issue-253-tiff.md):* for a TIFF, what the file stores counts too: the tiles' padding to the right, and the channels that are dropped. Both are decoded, and the larger of the two sums is held to the limit. A page of more than 11,184,810 strips or tiles is refused too: the tables of so many take as much as the limit.

  *Noted 2026-12-29, from [P4.14](../execution-logs/2026-12-29-issue-254-tiff-fax-jpeg.md):* a fax page counts at 1 bit a pixel. A JPEG page is held to the limit from its fields only where they say that it has to be decoded: in planes, with a channel that is dropped, in several tiles, or with a side of more than 65,535 pixels. Any other is held to it when it turns out that its data can't go in unchanged.
- **What follows the image drawn** is read for its structure only. A WebP's chunks and a TIFF's chain of pages are walked to their end, for the Exif data and the number of pages, and a broken one is damage. The other frames and pages aren't read. A GIF is read to the end of its first frame. *The author's call: a TIFF whose chain breaks has lost pages, which mustn't go unnoticed.*
- **What isn't read:** metadata beside the size, orientation, resolution and profile.
- **An animation** draws its first frame, on a canvas of the file's size. The canvas is transparent where the frame doesn't cover it. *The author's call: that is what browsers show first, and both formats' background colours are only hints.*

### IF-03 How an image is written

| What the file holds | In the PDF |
| --- | --- |
| Samples stored without loss | The decoded samples, Flate-compressed at the document's level (D-08), as IM-06 writes a decoded PNG: grey, RGB, CMYK or a palette (`/Indexed`), at the file's bit depth |
| A lossy WebP | A JPEG of quality 90 (WP-03), or its RGB samples without loss with `ExactPixels` |
| A fax-compressed TIFF page | `/CCITTFaxDecode` (TF-04) |
| A JPEG-compressed TIFF page | `/DCTDecode` (TF-05) |

- **Transparency** becomes a soft mask, an `/SMask` image of the same size, Flate-compressed, when any pixel isn't fully opaque. *The author's call: many files have an alpha channel that is opaque throughout, and a soft mask gives the page a transparency group for nothing.*

  *Noted 2026-12-30, from [P4.15](../execution-logs/2026-12-30-issue-255-gate.md):* a fully transparent pixel takes the colour of the visible one nearest to it. Nobody sees what a file has there, but viewers scale the colours apart from the mask, and the black that most files have there drew a faint dark line around a light picture. A lossy WebP that is written as a JPEG takes them before it is compressed, in its luma and in its chroma. Where `ExactPixels` writes it, a visible pixel at the edge keeps the colour that its file gives, though the file's own chroma may have mixed the hidden one into it.
- **Orientation, size and resolution:** Exif's orientation and resolution for a WebP, and the tags of their own for a TIFF; a resolution for a BMP; and 96 pixels to the inch where the file gives none, as IM-03 and IM-05 have it. GIF's pixel aspect ratio is ignored, as browsers ignore it.
- **Colour profiles** are read from WebP, BMP and TIFF files, and used, shared or ignored with a diagnostic, by IC-02, IC-03, IC-05 and IC-06. A palette's profile is RGB.
- **Sharing:** images are told apart by the SHA-256 of their files' bytes (IM-07), and pages of one TIFF by the file and the page.

  *Noted 2026-12-29, from [P4.13](../execution-logs/2026-12-29-issue-253-tiff.md):* a TIFF's page is told apart by the SHA-256 of what its picture is made of: its fields as read, its palette, its profile and its strips. So a long scan is hashed once in all, and not once for each page, and equal pages of different files share an image.
- **When:** as IM-07 has it: when first drawn, or with `DownsampleImages` when the document closes. One image is decoded at a time.

### IF-04 Exact pixels

- **`ExactPixels()`** is a setting for the document. It covers the images that this package would otherwise decode and compress again as a JPEG: every lossy WebP (WP-03), and the JPEG-compressed TIFF pages that can't go into the PDF unchanged (TF-05). With it, they are written without loss, from their decoded samples, and so they are when `DownsampleImages` scales them. Off unless set, and the last call counts, as for the other settings.
- **What it doesn't change:** JPEG and PNG files, images stored without loss, and a TIFF page whose JPEG data goes into the PDF unchanged. *The author's call: such a page is a JPEG in all but its wrapping, so `DownsampleImages` scales it as it scales a JPEG file, to a JPEG, with `ExactPixels` or without.*

### IF-05 Downsampling, PDF/A and diagnostics

- **`DownsampleImages`** scales these images by DS-01 to DS-03. A lossy WebP and a JPEG-compressed TIFF page are encoded as a JPEG at the setting's quality, unless `ExactPixels` covers them (IF-04). Every other is written as DS-05 writes a PNG: a palette becomes RGB, grey under 8 bits becomes 8-bit grey, and 16 bits stay 16. "As it is" in DS-02 and DS-07 means as IF-03 writes it without the setting, so a scan whose Group 4 data is smaller than its scaled grey pixels stays as it is.
- **PDF/A** refuses a CMYK TIFF without a usable profile, as it refuses a CMYK JPEG (IM-08, IC-04). Everything else of IF-03 is allowed in PDF/A-2b and PDF/A-3b.
- **`ImagePagesLeftOut`** is raised once for each file that `Image` draws and that has more than one page, the first time it is drawn, with that page and element path (L-14). Its message gives the number of pages left out, and says that `Tiff` draws them. A page that `Tiff` draws raises none, page 1 included.
- **`ColorProfileIgnored`** and **`ImageNotDownsampled`** are raised for these images as for the others.

### WP-01 The WebP container

- **The simple files,** with one `VP8 ` or `VP8L` chunk, and **the extended ones,** with `VP8X` (RFC 9649, section 2).
- **Read:** `ICCP`, `ALPH`, `EXIF`, and for an animation the first `ANMF` with its offset and size. The `VP8X` canvas gives the image's size. `XMP ` and unknown chunks are skipped.
- **Exif** is read as IM-02 reads a JPEG's, with or without the `Exif` prefix that some writers put before it. A damaged block is ignored.
- **Damaged:** a chunk past the end of the file, no image data, an image whose size isn't its canvas's when it isn't animated, or a frame outside its canvas.

### WP-02 Lossless WebP

- **All of RFC 9649's lossless format:** the four transforms, in any order the format allows, meta prefix codes, the colour cache and backward references.
- **Written** as RGB at 8 bits, with its alpha as a soft mask. *The author's call: a file that holds a palette is written as RGB too, since Flate makes up for most of it.*

  *Noted 2026-12-28, from [P4.11](../execution-logs/2026-12-28-issue-251-webp-lossless.md):* an index past the end of a WebP's colour table is transparent black, as RFC 9649 says. IF-02's damage is for the formats that don't say what such an index means.

### WP-03 Lossy WebP

- **Key frames of VP8** (RFC 6386), which is all that WebP holds: every prediction mode, segments, one to eight partitions, both loop filters, and any size up to 16,383 pixels a side. The scaling bits in the header are ignored: RFC 6386 leaves them to the player.
- **Decoded** to the exact luma and chroma samples that every VP8 decoder must give. Where RFC 6386's text contradicts itself, as it does on the segments' mode, the reading that gives libwebp's samples holds. *The author's call: the RFC says that its attached source settles such doubts, but that source isn't read. The tests compare the samples with those that libwebp's `dwebp` tool gives, made once, whose hashes are kept beside the test images.*
- **As a JPEG of quality 90,** by JE-01 and JE-02, at 4:2:0, as the WebP stores it. The luma and chroma samples go to the encoder as they are, each widened from video range to JPEG's full range in integers, without going through RGB. *The author's call: the chroma isn't interpolated and averaged again, and less is held in memory.*
- **As RGB,** for `ExactPixels` and for scaling: converted by Rec. 601, as RFC 9649 asks, with the chroma interpolated linearly between its samples, in integers.
- **Alpha,** from an `ALPH` chunk, stored raw or as a lossless WebP, with each of its filters, is written as a soft mask, without loss, beside the JPEG or the RGB samples.

  *Noted 2026-12-28, from [P4.12](../execution-logs/2026-12-28-issue-252-webp-lossy.md):*
  - Around an animation's first frame that is smaller than its canvas, the frame's edge pixels are repeated, under an alpha of 0, so that the JPEG doesn't blur black into its edge.
  - An animation's canvas can have a side of more than 65,535 pixels, which a JPEG can't. It is written without loss, as TF-05 has it for a TIFF.
  - Scaled down, a fully transparent pixel takes the colour of the nearest visible one before the picture becomes a JPEG, which would mix the hidden colours into the visible edge.
  - Data with a partition that starts with 0xFF is damaged. No encoder writes that, and decoders don't agree on what it says.

### GF-01 GIF

- **Both versions,** `GIF87a` and `GIF89a`; global and local colour tables; interlaced or not; LZW codes of up to 12 bits.
- **Written** as a palette image at 8 bits an index, with a soft mask for the transparent index and for what the first frame doesn't cover.
- **The canvas** is the file's screen size, grown to hold the first frame where that reaches outside it. *The author's call: old files have a screen size of 0 or one too small, and browsers and Pillow draw them so.*
- **Damaged:** no image, no colour table for the first one, or image data that ends before the last pixel.

### BP-01 BMP

- **Headers** of 12, 40, 52, 56, 108 and 124 bytes; rows stored from the bottom or the top.
- **Pixels:** 1, 4 and 8 bits with a palette; 16, 24 and 32 bits, with masks or without; and the run-length compressions `RLE4` and `RLE8`, in which skipped pixels take the palette's first colour. JPEG or PNG data inside a BMP is refused.
- **Written** as a palette image at its own bit depth, or as RGB at 8 bits. A channel of another depth is scaled to 8 bits, rounded to the nearest.
- **Alpha** counts only when the header has an alpha mask, and not all of the alphas are 0. *The author's call: many programs write a mask and leave the alphas at 0, and browsers draw those files opaque.*
- **The profile** embedded in a 124-byte header is used (IF-03). A linked profile and calibrated colours are ignored.
- **The last row** may lack its padding bytes, which many files do.

### TF-01 TIFF pages

- **Both byte orders,** and the chain of image directories from the header. BigTIFF is refused.
- **A page** is a directory of that chain, unless its `NewSubfileType` says it is a smaller copy of another image or a transparency mask. *The author's call: such a directory is a preview, and nobody would look for it as a page.*

  *Noted 2026-12-29, from [P4.13](../execution-logs/2026-12-29-issue-253-tiff.md):* where every directory of a file is marked so, the mark says nothing, and all are pages.
- **`PageCount`** walks the chain, and reads no image. A chain that breaks or comes back on itself is damaged, for every call.
- **Only the page drawn is read,** so a page of a kind this spec refuses doesn't keep the others from being drawn.

### TF-02 How a page's pixels are stored

- **Compressions:** none (1), CCITT modified Huffman (2), Group 3 (3), Group 4 (4), LZW (5), JPEG (7), Deflate (8 and 32946) and PackBits (32773). Any other is refused by its number, the old JPEG (6) with a message of its own.
- **Strips and tiles,** and the channels of a pixel together or in planes. Strips whose lengths add up to more than the file are damaged, so a small file can't ask for much memory by naming the same bytes many times.

  *Noted 2026-12-29, from [P4.13](../execution-logs/2026-12-29-issue-253-tiff.md):* an uncompressed strip whose length is missing or 0 is as long as its rows need, and of a longer one only that counts. Pillow and tifffile read such files too.

  *Noted 2026-12-29, from [P4.14](../execution-logs/2026-12-29-issue-254-tiff-fax-jpeg.md):* a fax page in one strip whose length is missing or 0 has its data up to the end of the file. One real file is so.
- **The horizontal predictor** (2), for LZW and Deflate, at 8 and 16 bits.
- **Both bit orders** (`FillOrder`) for fax, and 1 for the others.

### TF-03 Colours

| `PhotometricInterpretation` | Bits a sample | In the PDF |
| --- | --- | --- |
| 0 and 1, black and white or grey, with white or black as 0 | 1, 2, 4, 8, 16 | `/DeviceGray`, with 0 as black |
| 2, RGB | 8, 16 | `/DeviceRGB` |
| 3, palette | 1, 2, 4, 8 | `/Indexed` on RGB |
| 5, CMYK | 8, 16 | `/DeviceCMYK`, with 0 as no ink, as TIFF has it |
| 6, YCbCr | 8, with JPEG only | As the JPEG (TF-05) |

- **Every channel** has the same number of bits, in unsigned integers. Other photometrics, bit depths and sample formats, and inks other than CMYK, are refused.

  *Noted 2026-12-29, from [P4.13](../execution-logs/2026-12-29-issue-253-tiff.md):* samples whose format is 4, "undefined", are read as unsigned integers, as section 19 of TIFF 6.0 suggests.
- **A palette's** 16-bit colours become 8-bit ones by their high bytes. Where no value is above 255, the values are 8-bit already, as some writers leave them. *The author's call: image programs read such files so.*
- **Extra channels:** the first that is an alpha becomes the soft mask. An alpha that is multiplied into the colours (`ExtraSamples` 1) is divided out of them, rounded to the nearest. Any other extra channel is dropped.

  *Noted 2026-12-29, from [P4.13](../execution-logs/2026-12-29-issue-253-tiff.md):* a colour that is multiplied by an alpha of 0 is lost. Such a pixel takes the colour of the nearest visible one, so that no viewer mixes black into the edge of what is visible.

### TF-04 Fax pages

- **Modified Huffman, Group 3 in one and two dimensions, and Group 4,** by T.4 and T.6, with `T4Options` and `T6Options`. Their uncompressed modes are refused.
- **A page in one strip** keeps its data, with `/CCITTFaxDecode` and the parameters it needs. Where its `FillOrder` is 2, each byte's bits are turned round first.
- **A page in several strips or tiles** is decoded, and coded again as one Group 4 image, which loses nothing.
- **White and black** follow the photometric tag, by `/BlackIs1`.

  *Noted 2026-12-29, from [P4.14](../execution-logs/2026-12-29-issue-254-tiff-fax-jpeg.md):*
  - A page in one strip keeps its data where every viewer reads it as T.4 and T.6 have it, and is coded again otherwise: when its data states an end before the last row, lacks a row's last code, or has a run of 0 pixels inside a row, or when its one tile is wider than the page. PDFium and pdf.js show some of these wrong.
  - Data that states its end before the last row leaves the rest white, as TIFF 6.0 has it. In Group 3 that is six line ends in a row, or fewer that nothing follows. Data that only stops is damage, and so is a row that isn't as long as the page is wide.
  - A page with a side of more than 65,535 pixels, or with a palette, is written as its pixels, without fax compression.

### TF-05 JPEG pages

- **Each strip or tile** is a JPEG that may leave its tables to the page's `JPEGTables` tag. Kinds that IM-02 refuses are refused here.
- **A page in one strip** becomes one JPEG with its tables, written as IM-05 writes a JPEG file: its compressed data unchanged, and its metadata dropped, an Adobe marker included.
- **A page in several strips** becomes one JPEG when their data can follow one another in one scan: every strip is baseline, all use the same tables and sampling, none has a restart interval of its own, each but the last is a whole number of its JPEG's MCU rows high (16 pixels at 4:2:0), none holds more than 65,535 MCUs, and the page is at most 65,535 pixels a side. The strips are then divided by restart markers (T.81, Annex E), and their compressed data isn't changed.
- **Any other page,** in tiles for example, is decoded strip by strip (JD-01 to JD-03) and written as a JPEG of quality 90, as a lossy WebP is. It is written without loss with `ExactPixels`, or where a side is longer than the 65,535 pixels that a JPEG can hold.
- **Colours** come from the photometric tag, which `/ColorTransform` passes on: YCbCr, RGB, grey or CMYK. CMYK isn't inverted, unlike in a JPEG file (IM-05).
- **Damage inside JPEG data that is written unchanged** isn't found, as for a JPEG file (IM-02).

  *Noted 2026-12-29, from [P4.14](../execution-logs/2026-12-29-issue-254-tiff-fax-jpeg.md):*
  - Strips have "the same tables and sampling" when all that comes before their data is the same, byte for byte, but for the height. Their data then has one scan and no restart marker.
  - YCbCr is read with its three channels together. In planes, or with other channels, it is refused. So is a JPEG of two channels or of more than four, such as grey or CMYK with an alpha beside it, unless each channel is stored by itself. YCbCr whose components have the ids `R`, `G` and `B` is decoded, as MuPDF takes such data for RGB whatever the PDF says.
  - An RGB page that is decoded keeps the chroma as fine as its luma, and a YCbCr page as fine as its first strip has it.
  - Of tables with the same number in `JPEGTables`, the last counts, as T.81 has it, and only that one is kept where there are several.

### OS-03 The default of object streams

`ObjectStreams()` stays off unless set. This settles what the P4 object streams, colour profiles and CMYK spec left to P4's gate, and changes nothing in the library.

### RG-01 What doesn't change

- **A document that draws only JPEG and PNG files** is written as in 0.13.0, byte for byte, and runs the passes it ran, whether the package is registered or not.
- **The gate files:** the eighteen of 0.13.0, and the twenty written with object streams, keep their hashes and their approved renders. Each work item's log records the comparison.
- **The benchmarks:** the scenarios don't change, and the allocation guard keeps its ceilings.
- **What changes for a caller without the package:** the message for a WebP, GIF, BMP or TIFF file names the package. The exception's type stays.

### RG-02 The 0.14.0 gate

**An image formats sampler,** on A4 pages, without a conformance, covers:
- **WebP:** a lossy photo; one with alpha; one with an orientation and a Display P3 profile; a lossless one with alpha; and an animation;
- **GIF:** one with transparency, interlaced, and one whose first frame is smaller than its canvas;
- **BMP:** 24 bits, 32 bits with alpha, 16 bits with masks, a palette, and `RLE8`;
- **TIFF:** a scan of three pages in Group 4, in one strip on its first page and in several on its second, and in Group 3 on its third, drawn by `Tiff`; RGB in LZW with the predictor; grey at 16 bits in Deflate; a palette in PackBits; RGB with alpha, uncompressed; JPEG in one strip, in several strips and in tiles; and a CMYK one with a press profile.

**Its PDF/A-2b version** holds the same images. A third document holds the sampler's lossy images with `ExactPixels`, and a fourth the sampler's images with `DownsampleImages(150)`; these two are checked by their pixels only.

They pass when:
- qpdf passes all four, and veraPDF the PDF/A-2b version;
- `pdfimages -list` gives each image the size, the encoding and the colour space that this spec gives it;
- **each image stored without loss,** read back from the PDF, equals its file as Pillow decodes it, sample for sample. Where Pillow gives fewer bits than the file has, or follows another rule than this spec, the samples equal the ones that the test script works out by this spec's rules. *Found by the builder check:* Pillow cuts off where BP-01 and TF-03 round, fills the canvas around a GIF's first frame, keeps a BMP's alphas that are all 0, and reads a palette's 8-bit values as 16-bit ones;

  *Noted 2026-12-30, from [P4.15](../execution-logs/2026-12-30-issue-255-gate.md):* that is said of the pixels that can be seen. Under an alpha of 0 the PDF holds a visible neighbour's colour (IF-03).
- **each lossy WebP's JPEG** matches the WebP, both decoded by Pillow, within a mean and a largest difference that the plan pins, and with `ExactPixels` within a smaller one;
- **each fax page's** pixels equal its file's. A JPEG page's compressed data is its file's where TF-05 leaves it unchanged, and any other JPEG page matches its file as a lossy WebP does;
- their renders by poppler and PDFium are approved (VR-03);
- their text copies out as the source strings;
- each file's SHA-256 is the same on Windows and Linux;
- they raise no diagnostic;
- the log records each file's size, and how long the sampler takes to write.

**P4's gate:** every gate file, the sampler and its PDF/A-2b version among them, is also written with `ObjectStreams()` and passes the checks that the P4 object streams, colour profiles and CMYK spec's RG-02 sets: qpdf, veraPDF where it is PDF/A, and the same renders and text as without. The log lists them all.

**Also:**
- every other gate document keeps its hash and renders (RG-01);
- each kind of file that WP-01 to TF-05 accept has a test file, compared with Pillow as above, and each kind they refuse has a test for its message;
- the error cases of NA-01, IF-01 and IF-02 have tests, and so has each diagnostic;
- the damage tests (IM-09) take one small file of each kind, with every truncation and every single changed byte, and write each accepted one with `ExactPixels` and `DownsampleImages` too;
- the fuzzing gains the targets `webp`, `gif`, `bmp` and `tiff`, with the package's assembly instrumented too, and their runs pass. *The author's call: a WebP of a few hundred bytes can hold 89 megapixels of one colour, which take seconds to write. So the harness reads every file, and writes those up to a size that the plan sets, at least 16 megapixels. One test writes the largest lossy WebP that IF-02 accepts, and the log records its time;*
- the package's public API listing, its XML docs and its pinned dependency are checked as the other packages' are;
- the viewer check gains the sampler: whether each image looks as its file does in a browser or an image viewer, in Acrobat, Chrome and Firefox.

### RG-03 Documentation and delivery

This spec, the release index and the design document's amendments ship in one docs pull request. The amendments (draft v0.22):
- **Requirements:** FR-35 names one package.
- **Public API design:** `Maviray.Pdf.Images` with NA-01's names, and the diagnostic `ImagePagesLeftOut`.
- **PDF writer:** object streams are off unless set, by the maintainer's call at P4's gate (OS-03).
- **Images and vector graphics:** the image table says what IF-03 does.
- **Testing and validation:** the four decoders are fuzzed, and compared with Pillow, and a lossy WebP's samples with `dwebp`'s.
- **Packaging:** the new package.

The P2 images spec's IM-02 gains a dated line that points to IF-01. The package joins the lists of packages in the workflows and in [versions and packages](../../../versions-and-packages.md) with the work item that adds it. When 0.14.0 is released, the README's status names the formats and the end of P4.

## Work items

They run in order. WebP and TIFF don't depend on each other. The renders are approved once, in the gate.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P4.10** The package, GIF and BMP | `ImageFormats.Register`; IF-01 to IF-03; IF-05's downsampling; GF-01, BP-01; the fuzz targets `gif` and `bmp` | Registering, twice and from several threads; the messages without the package and for an unknown file; the limit; each kind of GIF and BMP against Pillow; transparency; scaling; the package's contents and dependency | The suite passes, the fuzz runs pass, and every gate file keeps its hash |
| **P4.11** WebP, lossless | WP-01, WP-02; the fuzz target `webp` | Each transform, the colour cache, meta prefix codes and backward references; the container's chunks, Exif, the profile and the first frame; damage | As above |
| **P4.12** WebP, lossy | WP-03; `ExactPixels` (IF-04); IF-05 for a lossy image | The luma and chroma samples, against `dwebp`'s: each prediction mode, both filters, segments and partitions; sizes that aren't whole blocks, down to 1 by 1; alpha, raw and compressed, with each filter; the JPEG written, and the exact samples; scaling | As above |
| **P4.13** TIFF | `TiffFile`; `ImagePagesLeftOut`; TF-01 to TF-03, without fax and JPEG; PDF/A's refusal; the fuzz target `tiff` | Both byte orders; pages, previews and loops; strips, tiles and planes; each compression and colour; the predictor; alpha of both kinds; the orientation, the resolution and the profile; damage | As above |
| **P4.14** TIFF, fax and JPEG | TF-04, TF-05 | Each fax kind, in one strip and in several; both bit orders; both photometrics; the Group 4 encoder; JPEG in one strip, joined, and decoded; tables of their own and shared; each colour; `ExactPixels` | As above |
| **P4.15** The 0.14.0 gate, and P4's | RG-01, RG-02 | The sampler, its three other versions, and their renders | All of RG-02 passes in CI |

**Test images,** chosen by the author within the constraints: made by a script beside them from generated pixels and the repository's images, with Pillow and, where Pillow can't write a kind, libtiff's tools or the script itself. The plans give each one's source and SHA-256.

## Risks

- **The size of the work.** WebP's two formats and TIFF are each about as large as 0.13.0's JPEG decoder. Each is a work item of its own, so a release without TIFF's fax and JPEG, or without lossy WebP, remains possible if one turns out much larger. That would be the maintainer's call.
- **The variety of real TIFFs.** Scanners and design programs write odd files. What isn't supported is refused by name, so a caller knows what to convert, and later releases can add it.
- **Strictness.** A damaged fax that other viewers draw with a few wrong lines is refused. If that turns out to refuse real scans, being more lenient for fax is a later change.
- **Speed.** An image is decoded at each call and again when it is written, and a lossy WebP is encoded as well, which may take around a second for 12 megapixels. The gate records the time. A page component is composed again for every page, so an image in one is decoded for every page, as a PNG's data is now. A large picture on every page belongs in `Background()`, which is composed once.
- **Memory.** Writing a lossy WebP holds its samples and the encoder's coefficients, about 5 bytes a pixel: around 60 MB for 12 megapixels, and around 450 MB for the largest that IF-02 accepts.
- **Patents.** Google grants a royalty-free patent licence for its own VP8 implementation (RFC 6386, section 20.27), and VP8 has been in free use since 2010. The patents on LZW and on fax compression have run out. This is the author's understanding, not legal advice.

## Left to the builder

- Internal type and member names, and how the core's list of formats and the package's readers fit together.
- How the tests check the core's messages without the package in a process where it is registered.
- How a decoder checks a file at the call without building its pixels, where that is faster.
- How the encoder takes samples a row at a time, and the integer constants of the colour conversions, within their decisions.
- The messages' exact wording, which plans pin in tests.
- The sampler's content, its images and the tolerances, within RG-02.
- Which test images, within the constraints.
