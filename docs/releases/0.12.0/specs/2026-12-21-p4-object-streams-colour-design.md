# P4 object streams, colour profiles and CMYK: design

**Status:** approved, 2026-12-21, in [#214](https://github.com/Maviray/pdf/pull/214); IC-02 amended 2026-12-24, in [#230](https://github.com/Maviray/pdf/pull/230), by IC-06 of the [P4 image downsampling spec](../../0.13.0/specs/2026-12-24-p4-image-downsampling-design.md). Release 0.12.0. The first spec for phase P4 of the [design document](../../../design/Maviray.Pdf-Design-Document.md), which this spec amends to draft v0.20. It builds on:
- the [P0 foundations spec](../../0.1.0/specs/2026-11-19-p0-foundations-design.md), for the file's structure, its numbers, its ID and its streams (D-03, D-05, D-07, D-08);
- the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), for the settings, deterministic mode, diagnostics and the public API listing (L-11, L-13, L-14, L-16);
- the [P2 e-invoices spec](../../0.2.0/specs/2026-11-30-p2-e-invoices-design.md), for the output intent and what PDF/A refuses (E-03, E-04, E-07);
- the [P2 images spec](../../0.4.0/specs/2026-12-03-p2-images-design.md), for how images are read, written and shared, PDF/A's refusal of CMYK JPEGs, and the fuzzing of the parsers (IM-02, IM-05 to IM-09, IM-11);
- the [P2 text, canvas and rendering spec](../../0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md), for painting with opacity and the approved renders (VG-03, VR-01 to VR-05);
- the [P3 transformations and layouts spec](../../0.10.0/specs/2026-12-14-p3-transformations-layouts-design.md), for shadows (DC-02);
- the [P3 CFF fonts, collections and system fonts spec](../../0.11.0/specs/2026-12-17-p3-cff-collections-system-fonts-design.md), for the gate files and their hashes (RG-01, RG-02).

## Intent

This spec starts P4, output and colour, with its structure and its colours:
- **object streams:** a setting packs a file's small objects into compressed object streams, indexed by a cross-reference stream, which P4's gate checks on every sample;
- **colour profiles from images:** the ICC profile a JPEG or PNG carries reaches the PDF, so the image is drawn in its own colours, and PDF/A accepts a CMYK JPEG that has one;
- **CMYK colours:** `Color.FromCmyk` gives text, fills, strokes, borders, backgrounds and shadows a CMYK colour, written as the values given.

**Who it serves:**
- documents headed for print, whose brand colours are given in CMYK, and whose logos and photos come from designers as CMYK JPEGs with their press profile;
- photos from phones and cameras with a wide-gamut profile, such as Display P3, whose colours are read today as sRGB and look duller than they are;
- long documents with many small objects, such as reports and tables, whose files object streams make smaller.

The invoice, the library's driving document, uses none of it, and doesn't change.

**The maintainer's calls, 2026-12-21:**
- **P4's order:** structure and colour first, in 0.12.0; images downsampled to a target resolution, with a managed JPEG decoder and encoder, in 0.13.0 (FR-34); the decoder packages for WebP, GIF, BMP and TIFF, with P4's gate, in 0.14.0 (FR-35). It was the author's recommendation ("Structure and colour first (Recommended)").
- **The design below** was played back to the maintainer before it was written, and approved ("approved. proceed"): object streams as a setting, off by default; profiles read from JPEG and PNG files, embedded once each, and a damaged one, or one whose colour space doesn't match its image, ignored with a diagnostic; a CMYK JPEG with a profile accepted in PDF/A; `Color.FromCmyk` in percent, wherever a colour goes; CMYK colours refused in PDF/A; and the gate. What was settled after that is marked as the author's call.

**The gate:** RG-02, a colour sampler with its renders approved, and every gate file written with object streams on too.

## Goals, non-goals, anti-goals

**Goals**

1. With object streams on, every object that isn't a stream is in an object stream, a cross-reference stream indexes the file, and the file reads, draws and copies out as it does with them off.
2. With object streams on, the writer holds at most one object stream's objects, so memory still doesn't grow with the file (D-05).
3. A JPEG's or PNG's ICC profile reaches the PDF, once for each distinct profile, and viewers that manage colour draw the image in the colours it gives.
4. A CMYK JPEG with a usable profile is accepted in PDF/A-2b and PDF/A-3b, and passes veraPDF.
5. A CMYK colour paints text, fills, strokes, lines, borders, backgrounds, shadows and the canvas with the values given.
6. A document that uses none of it is written as in 0.11.0, byte for byte, with the same passes.
7. Every file, with object streams on or off, is written with the same bytes on every platform.

**Non-goals for this spec**

- **Object streams on by default.** The default is revisited at P4's gate, in 0.14.0.
- **Linearization** ("fast web view"), incremental updates, and hybrid files that have both a table and a cross-reference stream.
- **Colour management in the library:** converting colours between profiles, choosing a rendering intent, Lab colours, spot colours (`Separation` and `DeviceN`), overprint, and a CMYK colour space for blending.
- **A CMYK output intent,** and so PDF/A files with CMYK colours, and PDF/X.
- **Colour from PNG's `gAMA`, `cHRM` and `sRGB` chunks,** which stay ignored (IM-06), and a profile for the document's own colours (`/DefaultRGB`, `/DefaultCMYK`).
- **Grey colours** (`Color.FromGray`), and an option that leaves an image's profile out.
- **Downsampling and the other image formats,** which come in 0.13.0 and 0.14.0.

**Anti-goals.** This work fails, even if every test passes, if:

- a document without object streams, CMYK colours or images with profiles differs from 0.11.0's by a byte, or runs a pass it didn't run before;
- a file with object streams on reads, draws or copies out differently from the same document with them off, or fails qpdf or veraPDF;
- the writer holds more than one object stream's objects, so memory grows with the file;
- an image with a usable profile is drawn in other colours than its profile gives, or an image whose profile was ignored is drawn differently from 0.11.0;
- a damaged or hostile profile crashes, hangs or takes unbounded memory, or gets its image refused, where it should be ignored with a diagnostic;
- a CMYK colour is written as anything but the values given, or turned into RGB anywhere in the file;
- a PDF/A file holds a device CMYK colour, which veraPDF would fail;
- a public name copies one that is distinctive to another library.

## Constraints

- **Every earlier constraint holds:**
  - no runtime dependencies, no native code (NFR-01);
  - trimming- and AOT-safe (NFR-02);
  - `net10.0` only;
  - one type per file, and tests first;
  - only the fluent API and the registries public, with XML docs on every public member;
  - clean-room.
- **The parsers' contract** (IM-09): an image is accepted, or refused with `InvalidDataException` or `NotSupportedException`. A profile is never the reason an image is refused: one that can't be used is ignored, with a diagnostic (IC-05). Reading a profile is bounded (IC-01), and fuzzed through the `jpeg` and `png` targets.
- **PDF/A** (ISO 19005-2, which PDF/A-3 shares here):
  - object streams and cross-reference streams are allowed;
  - an `ICCBased` colour space is allowed next to the sRGB output intent, and veraPDF checks its profile's header: its version, its colour space and its number of components;
  - a device CMYK colour isn't allowed, because the output intent is RGB.
- **The same bytes on every platform:** an object stream's offsets and a cross-reference stream's fields are integers, and a CMYK value is written by D-03's rule.
- **Test profiles** are kept in the repository under their licences, with the licence files beside them, as test fonts are (F-12).
- **The element protocol, the layout and the benchmarks don't change.** The benchmarks are written without object streams and with RGB colours, so the allocation guard's ceilings and the file-size targets stay.

## Approaches considered

**P4's order.** The maintainer chose A, the author's recommendation.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Structure and colour first, then downsampling, then the decoder packages with the gate** | The gate's subject ships first, so every sample after it is checked with object streams on. The two requirements marked "Could", FR-34 and FR-35, come last, and TIFF's JPEG compression can use 0.13.0's decoder | **Chosen** |
| B. The decoder packages first | A GIF or WebP logo works soonest, but the writer change comes last, and TIFF's JPEG compression waits or ships without it | Rejected |
| C. One theme for each release, in four | Each release is smaller and sooner, at the cost of a fourth release cycle: viewer check, publish and back-merge | Rejected |

**When object streams are written.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. In batches of up to 100 objects, each written when it is full, and the last when the file closes** | Keeps D-05's promise that memory doesn't grow with the file, and the objects stay in the order they are written | **Chosen** |
| B. Every small object held until the file closes | A little smaller, but memory grows with the document | Rejected |
| C. Object streams grouped by kind, such as pages, fonts or annotations | What some writers do, so a reader can load a page's objects alone, but objects wait until their group is known | Rejected |

**The default.** Played back to the maintainer, and approved: off. On by default, every gate file's bytes would change, the fourteen would need the viewer check again, and a reader older than PDF 1.5, which doesn't know cross-reference streams, couldn't open any file.

**Where a CMYK colour goes.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. In `Color`, made by a new factory** | Every method that takes a colour takes a CMYK one, with no new overloads | **Chosen** |
| B. A type of its own, `CmykColor` | Clearer at the type level, but each of the 25 methods that take a colour would need a second overload | Rejected |

**The CMYK scale.** Played back to the maintainer, and approved: percent, from 0 to 100, as print shops give values ("C 100 M 50 Y 0 K 10"). Fractions from 0 to 1, as PDF writes them, and bytes from 0 to 255, as `FromRgb` takes, are rejected: no one gives CMYK so.

## Design

The decisions have ids, so plans and tests can refer to them. NA is the public names, OS object streams, IC colour profiles, CM CMYK colours, and RG the release's gate.

### NA-01 Public names

| Concept | Name |
| --- | --- |
| Object streams | `SettingsBuilder ObjectStreams(bool value = true)` |
| A CMYK colour | `static Color Color.FromCmyk(double c, double m, double y, double k)` |
| Whether a colour is CMYK | `bool Color.IsCmyk { get; }` |
| Its components, in percent | `double Color.C { get; }`, and `M`, `Y` and `K` |
| A profile left out | `DiagnosticKind.ColorProfileIgnored`, with the value 4 |

**Arguments** are checked at the call: each of `FromCmyk`'s values must be a finite number from 0 to 100, or it throws `ArgumentOutOfRangeException` naming the parameter.

**The other kind's components.** On a CMYK colour, `R`, `G` and `B` throw `InvalidOperationException`, saying it is a CMYK colour and to read `C`, `M`, `Y` and `K`; on an RGB colour, those four throw the same way. *The author's call: a value made up for the other kind would be wrong, because turning CMYK into RGB needs a profile, and `IsCmyk` says which to read.*

### OS-01 Object streams

With `ObjectStreams()` on, the file is written as D-05 has it, except:
- **every object that isn't a stream** goes into an object stream, not to the top level. They are all of generation 0;
- **an object stream** is a stream `<</Type /ObjStm /N n /First f>>`, whose data holds n pairs of an object number and its offset from `f`, then the n objects, each serialised as D-02 has it and followed by LF;
- **it holds up to 100 objects,** in the order they are written. It is written when it holds 100, and the last one, if it holds any, when the file closes, before the cross-reference stream. Its own number is reserved when it is written;
- **streams** (content streams, fonts, images, profiles, the XMP metadata, embedded files, and object streams themselves) are written at the top level, as now;
- **the order of everything else** is D-05's: pages as they finish, shared resources at the end, then the page tree and the catalog.

Every object is still written once, and a reserved object left unwritten still throws when the file closes (D-05). PDF/A's limit of 8,388,607 objects (E-04) counts every object, object streams and the cross-reference stream among them.

### OS-02 The cross-reference stream

It takes the place of D-05's table and trailer:
- **a stream** `<</Type /XRef /Size n /W [1 a 2] /Root r /ID [<...> <...>]>>`, with `/Info` when the file has an info dictionary, as the trailer has now. It is the file's last object, and has the number n - 1;
- **one entry for each object** from 0 to n - 1, so it needs no `/Index`:
  - object 0: type 0, then 0, then 65535;
  - an object at the top level, the cross-reference stream among them: type 1, its offset, then 0;
  - an object in an object stream: type 2, the object stream's number, then the object's index in it, from 0;
- **a** is the fewest bytes that hold the largest offset or object stream number. Every field is big-endian;
- **then** `startxref`, LF, the stream's offset, LF, `%%EOF`, LF. There is no `trailer` keyword.

Object streams and the cross-reference stream are compressed at the document's level (D-08), and written unfiltered with `CompressionLevel.NoCompression`. *The author's call: no PNG predictor on the cross-reference stream. It would make the stream smaller, which the file hardly notices.*

**The file's ID** is random, given or hashed, as now (D-07, L-13). Deterministic mode hashes every byte before the cross-reference stream, and the entries it holds, as it now hashes the bytes before the trailer, the table included.

### IC-01 What is read of a profile

**JPEG.** Among the segments IM-02 walks, each `APP2` segment whose data starts with `ICC_PROFILE` and a zero byte holds a chunk: a sequence number and a count, one byte each, then the chunk's bytes. The profile is the chunks' bytes in sequence order. It is used only when every such segment has the same count, at least 1, and each sequence number from 1 to the count is there once. The segments still don't go into the image's data (IM-05).

**PNG.** An `iCCP` chunk before `PLTE` and the first `IDAT`, and only one: a name of 1 to 79 bytes, a zero byte, the compression method 0, then zlib data, inflated up to the limit below. An `iCCP` chunk whose CRC is wrong, that comes after `PLTE` or `IDAT`, or that isn't the first, is ignored, with a diagnostic. *The author's call: IM-02 refuses a PNG whose chunks that it reads have a wrong CRC, but a profile is never the reason an image is refused.*

**A limit:** a profile of more than 16 MiB is ignored, with a diagnostic, and inflating stops one byte past it. *The author's call: 16 MiB is about what a JPEG's 255 chunks can hold, and above the largest press profiles.*

### IC-02 What a profile must be

A profile is used when its header and tag table say that it is one the PDF can use. Its tags aren't interpreted:
- it is at least 132 bytes long, and the size in its first four bytes is its length;
- its signature, at byte 36, is `acsp`;
- its major version, at byte 8, is 2 or 4;
- its class, at byte 12, is `scnr`, `mntr`, `prtr` or `spac`;
- its connection space, at byte 20, is `XYZ ` or `Lab `;
- its colour space, at byte 16, is the image's: `GRAY` for a grey JPEG or PNG, with or without alpha; `RGB ` for an RGB JPEG, and an RGB or palette PNG, with or without alpha; `CMYK` for a CMYK JPEG;
- its tag table, at byte 128, has a count and that many entries of 12 bytes within the profile, and each tag's offset and size fall within the profile.

A profile that fails any of them is ignored, with a diagnostic, and its image is written as in 0.11.0.

*Amended 2026-12-24, by [P4 image downsampling, IC-06](../../0.13.0/specs/2026-12-24-p4-image-downsampling-design.md):* a profile is used only when its tag table has the tags that draw its colours, which replaces "Its tags aren't interpreted".

### IC-03 Profiles in the PDF

- **A profile** is a stream `<</N n /Alternate /DeviceGray>>`, or `/DeviceRGB` or `/DeviceCMYK`, where n is 1, 3 or 4. Its data is the profile's bytes, compressed at the document's level (D-08).
- **Once for each file:** profiles are told apart by the SHA-256 of their bytes. However many images carry one profile, the document holds one stream for it, written with the first image that uses it, when that image is first drawn (IM-07).
- **A JPEG** gets `/ColorSpace [/ICCBased r]` in place of its device space. A CMYK JPEG keeps its `/Decode` array, and an RGB JPEG its `/ColorTransform` (IM-05).
- **A PNG** gets `[/ICCBased r]` for grey and RGB, and `[/Indexed [/ICCBased r] n <...>]` for a palette, decoded or not as IM-06 has it. Its soft mask stays `/DeviceGray`.
- **No `/Intent`** is written, so a reader applies a profile at relative colorimetric, the intent PDF uses when a file names none.
- **What doesn't change:** a page's transparency group stays in `/DeviceRGB` (IM-07, VG-03), and images are still told apart by their files' bytes (IM-07).

### IC-04 PDF/A

- **A CMYK JPEG with a usable profile** is accepted in PDF/A-2b and PDF/A-3b. Without one, it is refused as IM-08 has it, and the message says it has no usable colour profile, and to convert the image to RGB, give it a profile, or leave the conformance unset.
- **A grey or RGB image with a profile** is written with it, which PDF/A allows next to the sRGB output intent.
- veraPDF checks both, in the colour sampler's PDF/A-2b version (RG-02).

### IC-05 The diagnostic

A profile that IC-01 or IC-02 ignores raises `ColorProfileIgnored` once for each image file, the first time the image is drawn, with that page and element path (L-14). Its message gives the image's format and size in pixels, and why: the chunks are incomplete, the profile is damaged, too large, of another version or class, or of a colour space that isn't the image's. A CMYK JPEG refused in PDF/A (IC-04) raises none, because it is refused before anything is drawn.

### CM-01 The colour

- **Its values** are the ones given, in percent: `FromCmyk(0, 0, 0, 100)` is solid black ink.
- **Equality:** two colours are equal when both are RGB with the same bytes, or both CMYK with the same four values. A CMYK colour never equals an RGB one. `default(Color)` is still RGB black.
- **`ToString`** gives a CMYK colour as `cmyk(100, 50, 0, 10)`, each value as `double` gives it in the invariant culture. RGB colours give what they give now.

### CM-02 CMYK in the PDF

- **Painting:** a CMYK colour sets the fill with `k` and the stroke with `K`, with four numbers, each its value divided by 100, written by D-03's rule. RGB colours keep `rg` and `RG`. The content-stream builder skips a colour that is already set, as it does now, and an RGB colour and a CMYK one are never the same.
- **Everywhere a colour goes:** text, span backgrounds, underlines and strikethroughs, backgrounds, borders, lines, the canvas's fills and strokes, and shadows. Opacity works as now (VG-03).
- **A shadow** (DC-02) in a CMYK colour is a one-colour image whose indexed space has the base `/DeviceCMYK` and four bytes, each its value times 255 divided by 100, rounded to the nearest, a half away from zero. Shadows of one mask and one colour still share an image.
- **What doesn't change:** a page that blends, with a soft mask or opacity, blends in `/DeviceRGB` (IM-07). *The author's call: a CMYK blending space is a non-goal, and viewers blend CMYK colours in RGB, as they do now.*

### CM-03 PDF/A

A CMYK colour drawn in PDF/A-2b or PDF/A-3b throws `LayoutException` from the render pass, naming the page, the element path and the colour, and saying PDF/A needs the document's colours in RGB. So `Save(Stream)` may have written part of the file by then (L-11), as with a missing character (E-04). *The author's call: a colour is known only when it is drawn, as a character is.*

### RG-01 What doesn't change

- **A document without object streams, CMYK colours or images with profiles** is written as in 0.11.0, byte for byte, and runs the passes it runs in 0.11.0. The repository's images, the tests' and the benchmarks', carry no profile.
- **The gate files:** the fourteen earlier gate files use none of it, so they keep the hashes 0.11.0's release recorded, and their approved renders. Each work item's log records the comparison.
- **The benchmarks:** the scenarios don't change, and the allocation guard keeps its ceilings.
- **What changes for a caller:** a JPEG's or PNG's profile reaches the PDF, where IM-05 and IM-06 dropped it, and a CMYK JPEG with one is no longer refused in PDF/A. Every other refusal keeps its message.

### RG-02 The 0.12.0 gate

**A colour sampler,** on A5 pages, without a conformance, covers:
- **CMYK colours:** text, a span background and an underline, a background, borders, lines, a canvas drawing filled and stroked with opacity, and a shadow; the four process colours at 100%, and a rich black beside `K` 100;
- **images with profiles:** an RGB JPEG with a wide-gamut profile, beside the same pixels with none; a CMYK JPEG with a press profile; PNGs in grey, RGB and palette with profiles, one of version 2 and one of version 4; two images that share one profile; and an image whose profile is damaged.

**Its PDF/A-2b version** holds the same images, and none of the CMYK colours.

They pass when:
- qpdf passes both, and veraPDF the PDF/A-2b version;
- `pdfimages -list` shows each image with a profile in `icc`, and the image whose profile is damaged in its device space;
- read back from the file:
  - each profile's stream holds its file's profile, byte for byte, and each distinct profile is in it once;
  - the content paints each CMYK colour with `k` or `K` and the values given;
- each image's render by poppler matches the image as Pillow converts it to sRGB with LittleCMS, at relative colorimetric, within a tolerance the plan pins, and the image whose profile is damaged matches its pixels read as 0.11.0 reads them. PDFium's renders are approved too (VR-03), and where they differ from Pillow's, the log records by how much. *The author's call, after the builder check: poppler applies a profile with LittleCMS at the intent the file implies, as Pillow can be told to. PDFium may use another intent, or the alternate space, which the gate records but doesn't fail on, as the viewer check records the viewers. A press profile's perceptual table may differ from its colorimetric one, so the reference is the one the file implies;*
- their text copies out as the source strings, from pdftotext and PDFium;
- the sampler's SHA-256 is the same on Windows and Linux;
- the only diagnostic is the damaged profile's `ColorProfileIgnored`;
- its renders match the approved ones.

**Every gate file with object streams on.** The fourteen gate files, the sampler and its PDF/A-2b version are each also written with `ObjectStreams()`, and each such file passes when:
- `qpdf --check` passes it, every object that isn't a stream is in an object stream, and no object stream holds more than 100;
- veraPDF passes it, if it is PDF/A, and Mustang the e-invoice;
- its renders, from poppler and PDFium, are the same, pixel for pixel, as those of the file without object streams, and its text copies out the same;
- its SHA-256 is the same on Windows and Linux;
- its size, and the size without object streams, are recorded in the log.

**Also:**
- every other gate document keeps its hash and renders (RG-01);
- the error cases of NA-01, IC-01, IC-02, IC-04 and CM-03 have tests;
- the damage tests (IM-09) gain a small JPEG and a small PNG with a profile, whose damage inside the profile changes nothing but the diagnostic;
- the fuzz targets `jpeg` and `png` gain seeds with profiles, and the fuzz runs of P4.2 pass (IM-09);
- the viewer check gains the colour sampler: how Acrobat, Chrome and Firefox show the CMYK colours and the images with profiles, and whether each shows the wide-gamut JPEG otherwise than its twin with no profile, which is recorded. It also opens the invoice written with object streams on, which must look as the invoice does.

### RG-03 Documentation and delivery

This spec, the release index and the design document's amendments ship in one docs pull request. The amendments (draft v0.20):
- **Public API design:** colours have CMYK, and the settings object streams, with NA-01's names.
- **PDF writer:** object streams and the cross-reference stream as a setting, off by default (OS-01, OS-02).
- **Images and vector graphics:** profiles from JPEG and PNG files become IC-01 to IC-04.
- **Document features and conformance:** PDF/A accepts a CMYK JPEG with a profile, and refuses CMYK colours.
- **Testing and validation:** every gate file is also checked with object streams on.
- **Roadmap:** P4 ships in three releases, in the order the maintainer chose.

When 0.12.0 is released, the README's status names object streams, colour profiles and CMYK colours.

## Work items

They run in order. P4.2 and P4.3 don't depend on P4.1, but P4.1 first means their tests can write files with object streams on from the start. The renders are approved once, in the gate.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P4.1** Object streams | NA-01's setting; OS-01, OS-02 | Object streams' dictionaries and data; the limit of 100, and the last stream at close; streams at the top level; the cross-reference stream's entries of each type, its field widths, its keys and `startxref`; the ID, given, random and hashed; no compression; the object limit; qpdf on files with object streams; the same bytes on both platforms; memory held to one object stream | The suite passes, every gate file keeps its hash, and every gate file with object streams on passes RG-02's checks |
| **P4.2** Colour profiles from images | NA-01's diagnostic; IC-01 to IC-05 | Chunks in and out of order, missing and repeated; `iCCP` placement, CRCs and inflation; each header and tag-table check; the limit; profiles shared; each colour space in the PDF; PDF/A's acceptance and refusal; the diagnostic; the damage tests and the fuzz seeds | The suite passes, the fuzz runs pass, and every gate file keeps its hash |
| **P4.3** CMYK colours | NA-01's colour; CM-01 to CM-03 | Arguments; equality, the components and `ToString`; `k` and `K` everywhere a colour goes, and colours skipped when set; shadows in CMYK; PDF/A's refusal | The suite passes, and every gate file keeps its hash |
| **P4.4** The 0.12.0 gate | RG-01, RG-02 | The colour sampler and its PDF/A-2b version, and their renders | All of RG-02 passes in CI |

**Test profiles,** chosen by the author within the constraints, with their versions, licences and SHA-256 values in the plans:
- **wide-gamut RGB:** a Display P3 profile, of version 2 and of version 4, under a licence that allows it in the repository, such as the CC0 profiles of the Compact ICC Profiles project;
- **grey:** a grey profile from the same source;
- **CMYK:** a press profile whose licence allows it in the repository; if none is found, a small output profile that the tests make, whose renders Pillow and LittleCMS judge as they judge any other.

The test images are made for the tests, from the repository's images, with the profiles put in by a script beside them.

## Risks

- **A CMYK profile the repository may hold.** Press profiles come under licences that may not allow it. P4.2 looks first; a profile the tests make is valid, and judged by the same tools, but is no real press.
- **Large profiles.** A press profile of a megabyte or two goes into every document that draws a JPEG carrying it. The gate records the sampler's size. An option to leave profiles out is a non-goal for now; a caller can strip the profile from the file.
- **Viewers and profiles.** Acrobat and poppler apply profiles. PDFium and pdf.js may apply them at another intent, or fall back to `/Alternate`. The approved renders pin poppler's and PDFium's, poppler's colours are judged against Pillow's, PDFium's difference is recorded, and the viewer check records the viewers.
- **Readers older than PDF 1.5** can't read cross-reference streams. The setting is off by default, and its XML docs say so.
- **Renders with and without object streams** should be the same, pixel for pixel, because the drawing is. If a renderer differs, P4.1 finds out why before anything is decided.

## Left to the builder

- Internal type and member names: how the writer holds an object stream, and how `Color` holds its kind and values.
- How the tests write each gate file with object streams on.
- The diagnostics' and exceptions' exact wording, which plans pin in tests.
- The colour sampler's content, and the tolerances, within RG-02.
- Which test profiles, within the constraints.
