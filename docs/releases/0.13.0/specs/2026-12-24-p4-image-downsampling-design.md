# P4 image downsampling: design

**Status:** approved, 2026-12-24, in [#230](https://github.com/Maviray/pdf/pull/230); JD-02 amended 2026-12-25, and notes added to JE-01, DS-06 and DS-07 2026-12-26, and to DS-06 2026-12-28, 2026-12-30 and 2026-12-31. Release 0.13.0. The second spec for phase P4 of the [design document](../../../design/Maviray.Pdf-Design-Document.md), which this spec amends to draft v0.21. It builds on:
- the [P0 foundations spec](../../0.1.0/specs/2026-11-19-p0-foundations-design.md), for numbers, memory and streams (D-03, D-05, D-08);
- the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), for the settings, deterministic mode, diagnostics and the public API listing (L-11, L-13, L-14, L-16);
- the [P2 images spec](../../0.4.0/specs/2026-12-03-p2-images-design.md), for how images are read, sized, written and shared, PDF/A's rules for them, and the fuzzing of the parsers (IM-02, IM-03, IM-05 to IM-09, IM-11);
- the [P2 text, canvas and rendering spec](../../0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md), for the approved renders (VR-01 to VR-05);
- the [P3 transformations and layouts spec](../../0.10.0/specs/2026-12-14-p3-transformations-layouts-design.md), for transforms (TR-01 to TR-04);
- the [P4 object streams, colour profiles and CMYK spec](../../0.12.0/specs/2026-12-21-p4-object-streams-colour-design.md), for colour profiles, the gate files and their hashes (IC-01 to IC-05, RG-01, RG-02). This spec replaces one clause of its IC-02 (IC-06).

## Intent

A phone photo has 12 megapixels or more. Drawn 8 cm wide in a catalogue, at 150 pixels per inch, it needs about 470 by 350 of its 4,000 by 3,000 pixels, but the library writes all of them, because it embeds every image unchanged (IM-05, IM-06). This spec adds a setting that scales such images down to a target resolution as the document is written, so the file holds the pixels the page can show and no more:
- **a JPEG** drawn at more than 1.5 times the target is decoded, scaled down and encoded again as a JPEG;
- **a PNG** is decoded, scaled down and written lossless, as a decoded PNG is today, so logos and screenshots never gain JPEG artefacts.

It needs two new parts, written in C#: a decoder for every JPEG the library accepts, and a baseline JPEG encoder. It also settles a question that P4.2 left open: a colour profile is used only when it has the tags a colour engine needs to draw its colours (IC-06).

**Who it serves:**
- catalogues, product sheets, property listings and inspection reports, with photos straight from phones and cameras;
- documents sent by e-mail or uploaded to portals and archives with size limits.

The invoice, the library's driving document, draws a small logo, doesn't need the setting, and doesn't change.

**The maintainer's calls, 2026-12-24:**
- **When it applies:** a setting that is off unless set, under which JPEGs stay JPEGs and PNGs stay lossless. It was the author's recommendation, chosen over PNGs becoming JPEGs too and over downsampling by default, as another library does ("lets go with your pick").
- **The behaviour below** was played back to the maintainer and approved, with one setting for the whole document and no override for a single image ("agreed. lets go with your suggestion"): the 1.5 times threshold, a quality with the default 85, the original kept when it is smaller, the size on the page with `Scale` included, one image for each size it is scaled to (replaced, below), profiles, orientation and CMYK carried over, an average in integers, every kind of JPEG the library accepts decoded, and a memory limit past which an image is kept as it is, with a warning.
- **How it is built:** in the core package, one image at a time, decoded whole ("lets go with 1").
- **Profiles' tags:** a profile without the tags needed to draw its colours is ignored, with a diagnostic, and only those tags are checked ("lets go with B").
- **One copy of each image,** after the builder check found that one for each size could make a file larger with the setting than without it: each image is written once, at the largest size any of its draws needs, when the document closes. It was the author's recommendation, chosen over one copy for each size, and over that with a later draw reusing a copy already written with enough pixels ("lets go with A").

What was settled after that is marked as the author's call.

**The gate:** RG-02, a downsampling sampler with its renders approved, its images checked against an exact area average that the gate's script computes, and every gate file kept as it was.

## Goals, non-goals, anti-goals

**Goals**

1. With the setting on, an image drawn at more than 1.5 times the target resolution is written at the target resolution: a JPEG as a JPEG of the setting's quality, a PNG losslessly, and each looks as the original does at that size.
2. A downsampled image never has more pixels than its file, along either axis, nor more bytes than the image written as it is, so a document's images never take more bytes with the setting than without it.
3. Every JPEG that IM-02 accepts is decoded, or, if its data can't be decoded within the limits, written as it is, with a diagnostic. The setting never makes a document fail that writes without it.
4. One image is decoded at a time, and its buffers are freed once it is written, so memory doesn't grow with the number of images (D-05).
5. Every file is written with the same bytes on every platform.
6. A document without the setting is written as in 0.12.0, byte for byte, except an image whose profile IC-06 now ignores.
7. A colour profile is used only when it has the tags that draw its colours (IC-06).

**Non-goals for this spec**

- **Downsampling by default,** an override for a single image, and a setting for PNGs to become JPEGs.
- **Re-encoding without scaling:** a JPEG at or under the threshold keeps its own bytes, even if a lower quality would make it smaller.
- **Scaling up,** sharpening, and averaging in linear light.
- **Progressive or arithmetic-coded output,** 12-bit JPEGs, and lossless JPEG, which IM-02 refuses already.
- **Colour conversion:** an image keeps its colour space and its profile.
- **Speed work** such as SIMD or scaling in the DCT domain. The gate records the time; work on it waits for a need.
- **The other image formats,** which come in 0.14.0 (FR-35).

**Anti-goals.** This work fails, even if every test passes, if:

- a document without the setting differs from 0.12.0's by a byte, other than an image whose profile IC-06 ignores, or runs a pass it didn't run before;
- an image is scaled up, scaled when it is within 1.5 times the target, or written larger than it was;
- a downsampled image is shifted, cropped, mirrored, turned the wrong way, recoloured, darkened at its transparent edges, or shows blocks or colour fringes that its original at the same size doesn't;
- a JPEG that 0.12.0 embedded makes a document fail, hang or take unbounded memory with the setting on;
- a file's bytes differ between platforms;
- memory grows with the number of images;
- a public name copies one that is distinctive to another library.

## Constraints

- **Every earlier constraint holds:**
  - no runtime dependencies, no native code (NFR-01);
  - trimming- and AOT-safe (NFR-02);
  - `net10.0` only;
  - one type per file, and tests first;
  - only the fluent API and the registries public, with XML docs on every public member;
  - clean-room.
- **The codecs are written from specifications,** clean-room, as IM-02's: ITU-T T.81 (JPEG), its Annex K tables among them; JFIF 1.02, for the colour conversion and where chroma samples sit; Adobe Technical Note 5116 (the `APP14` marker); RFC 2435, Appendix A, for how a quality scales the quantization tables; and the published integer DCT of Loeffler, Ligtenberg and Moschytz (1989). No other library's code is a reference.
- **The parsers' contract** (IM-09): an image is accepted, or refused with `InvalidDataException` or `NotSupportedException`, when it is read. Decoding comes later, when it is drawn, and never refuses it: a JPEG that can't be decoded is written as it is, with a diagnostic (DS-07). The decoder is fuzzed through the `jpeg` target (NFR-10).
- **The same bytes on every platform:** the decoder, the scaling and the encoder use integers only. The one floating-point step, a size on the page in inches times the target, rounds by D-03's rule.
- **Memory:** one image's buffers at a time, freed when it is written (D-05, NFR-05). An image whose decoding and scaling would take more than 256 MiB is written as it is, with a diagnostic, the limit at which large PNGs are refused when read (IM-02).
- **The element protocol, the layout and the benchmarks don't change.** The benchmarks are written without the setting, so the allocation guard's ceilings and the file-size targets stay.

## Approaches considered

**When it applies.** The maintainer chose A, the author's recommendation.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. A setting, off unless set; JPEGs stay JPEGs, PNGs stay lossless** | Nothing changes unless set, and logos and screenshots never gain JPEG blur. A photo saved as a PNG shrinks less than it would as a JPEG | **Chosen** |
| B. A setting; PNGs without transparency become JPEGs too | Files shrink more, but sharp-edged PNGs blur | Rejected |
| C. On by default, as another library does at 288 DPI | Smaller files with no code change, but every document's bytes change, the gate files' among them, and images lose quality unasked | Rejected |

**Control.** Played back to the maintainer, and approved: one setting for the whole document. An override for a single image, such as a cover photo kept sharp among small product photos, can be added later without breaking anything.

**Sharing a file drawn at several sizes.** The maintainer chose A, the author's recommendation, after the builder check.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. One copy for each file, at the largest size its draws need, written when the document closes** | Never more bytes than without the setting, and fewer than a copy for each size. A small draw shows more pixels than it needs, which looks the same | **Chosen** |
| B. One copy for each size, written when first drawn | Each draw gets the pixels it needs, but a photo drawn full-page and as a thumbnail is written twice, so a file can grow with the setting | Rejected |
| C. As B, with a later draw reusing a copy already written that has enough pixels | Stops the growth only when the larger draw comes first | Rejected |

**How it is built.** The maintainer chose A, the author's recommendation.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. In the core, one image at a time, decoded whole** | Simple to build, test and fuzz. A large image briefly needs its decoded size, about 36 MB for 12 megapixels, freed before the next. PNGs are decoded so already | **Chosen** |
| B. In the core, streamed in strips from decoder to scaler to encoder | A baseline JPEG needs a few rows at a time, but three state machines interlock, and a progressive JPEG needs its whole coefficients anyway | Rejected |
| C. An add-on package that a document registers | A smaller core, but JPEG and PNG are core formats, the setting would need a package and a call, and 0.14.0's decoders would depend on it | Rejected |

**Profiles' tags.** The maintainer chose B, the author's recommendation.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. IC-02 as it is: tags aren't interpreted | No change, but a profile no colour engine can use is embedded unannounced, and viewers quietly draw the image in the alternate space | Rejected |
| **B. The tags that draw the profile's colours are required** | The caller hears why the profile is ignored. PDF/A refuses a CMYK JPEG whose profile lacks its table, which is stricter than veraPDF but follows PDF/A-2's rule that embedded profiles conform to the ICC specification | **Chosen** |

Within B, *the author's call:* only the tags that turn the image's colours into the profile connection space are checked, not every tag the ICC specification requires, such as the copyright, which real profiles often lack.

**How pixels are averaged.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. An area average: each new pixel averages the old pixels it covers, weighted by how much of each** | No aliasing when scaling down, and exact in integers. Pillow's `BOX` filter gives the same result only at whole ratios, since it gives each old pixel whole to the new pixel that holds its centre, so the gate's script computes the reference itself | **Chosen** |
| B. Bilinear | Fast, but it skips pixels when it scales by more than two, so fine detail shimmers | Rejected |
| C. Lanczos | Sharper, but it rings at edges, and needs floating point or wide fixed point | Rejected |

**The encoder's tables.** *The author's call:* Huffman tables made for each image from its own symbol counts, by T.81's Annex K.2, which makes files a few percent smaller than Annex K's example tables. The whole image is in memory, so the second pass costs little. Colour is written as YCbCr, with its chroma at the source's resolution relative to its brightness, along each axis, and at most half: a 4:2:0 photo, as cameras write it, stays 4:2:0, and a 4:4:4 one or one stored as RGB keeps full chroma, so sharp coloured edges gain no fringes.

**The threshold.** *The author's call:* 1.5 times the target. An image just over the target isn't decoded and encoded again, and blurred, for a few bytes. Acrobat Distiller's Standard settings use the same ratio: 150 pixels per inch for images above 225.

## Design

The decisions have ids, so plans and tests can refer to them. NA is the public names, DS downsampling, JD the JPEG decoder, JE the JPEG encoder, IC colour profiles, continuing the P4 object streams, colour profiles and CMYK spec's, and RG the release's gate.

### NA-01 Public names

| Concept | Name |
| --- | --- |
| Downsampling | `SettingsBuilder DownsampleImages(double resolution, int quality = 85)` |
| An image written as it is, where it should have been scaled | `DiagnosticKind.ImageNotDownsampled`, with the value 5 |

**Arguments** are checked at the call: `resolution`, in pixels per inch, must be a finite number above 0, and `quality` a whole number from 1 to 100, or it throws `ArgumentOutOfRangeException` naming the parameter. A second call replaces the first, as the other settings do. Without a call, nothing is downsampled.

**Its XML docs** say that it scales down each image drawn at more than 1.5 times `resolution`, writes a scaled JPEG as a JPEG of `quality`, where 100 quantizes least, and a scaled PNG losslessly, and keeps an image as it is when that is smaller.

### DS-01 When an image is downsampled

- **Its resolution on the page,** along each of its stored axes, is its pixels along that axis divided by the inches that axis covers on the page. The inches come from the matrix that draws it (IM-07): the box its fit gives it (IM-03), its orientation, which swaps the axes for 5 to 8 (IM-05), and the transforms around it. `Scale` changes the inches (TR-04); `Rotate`, quarter turns, flips and moves don't.
- **A draw needs downsampling** when the higher of its two resolutions is more than 1.5 times the setting's. Then each axis whose resolution is above the setting's needs the inches it covers times the setting's resolution, rounded up, as its pixels, and at least 1. An axis at or under the setting's needs its pixels. *The author's call: each axis on its own, so an image stretched by `Stretch` is scaled only where it has pixels to spare.*
- **Never up:** no axis gains pixels.
- **Otherwise** the draw needs the image's own pixels along both axes.

### DS-02 Writing and sharing

- **One image for each file,** as IM-07 has it: every draw of a file shares its one XObject, whose size along each axis is the largest that any of its draws needs (DS-01). So a file with a draw that needs its own pixels is written as in 0.12.0, byte for byte, and a draw that needs fewer pixels than the image has shows more than it needs, which looks the same.
- **When.** With the setting on, an image gets its `/Im` name and its object when first drawn, as IM-07 has it, and is written when the document closes, once every size it is drawn at is known, in the order the images were first drawn, as the fonts are written then. No memory is added: the document already holds every image it places until it is written, for PDF/A's check (IM-08). Without the setting, an image is written when first drawn, as in 0.12.0.
- **Its profile** is the file's, shared as IC-03 has it, and its orientation is applied by the matrix that draws it (IM-05).
- **Kept when smaller:** if the downsampled image's data, compressed, would be no smaller than the image written as it is, the image is written as it is, and no diagnostic is raised. *The author's call: the comparison uses the streams' bytes, which are the same on every platform.*

### DS-03 Scaling

- **An area average:** each new pixel is the average of the stored pixels its area covers, each weighted by the part of it covered, for each channel, in integers, rounded to the nearest, with a half rounded up. The two axes are scaled one after the other; the plan pins the intermediate precision and the rounding.
- **The values as stored:** samples are averaged as the file encodes them, not in linear light, and CMYK as the JPEG stores it.
- **Transparency:** a pixel's colour is weighted by its alpha, so transparent pixels don't darken the edges, and the alpha is averaged plainly. A new pixel whose alpha averages to 0 takes the plain average of the colours.
- **Bit depth:** 16-bit samples stay 16-bit, and every other depth becomes 8-bit (DS-05).

### DS-04 A downsampled JPEG

- **Decoded** by JD-01 to JD-03, scaled by DS-03, and encoded by JE-01 and JE-02 at the setting's quality, with the same number of components.
- **In the PDF** as IM-05 writes a JPEG: `/DCTDecode`, its new `/Width` and `/Height`, `/BitsPerComponent 8`, and its colour space, `/ICCBased` with the file's profile when it has a usable one (IC-03, IC-06). A CMYK JPEG keeps `/Decode [1 0 1 0 1 0 1 0]`. No `/ColorTransform` is written, since PDF's default for three components is YCbCr, which JE-02 writes.
- **PDF/A:** a downsampled CMYK JPEG is accepted or refused as its file is (IM-08, IC-04).

### DS-05 A downsampled PNG

- **Decoded** as IM-06 decodes a PNG, scaled by DS-03, and written as IM-06 writes a decoded PNG: a colour image, with an `/SMask` image of the same size when it has transparency, both Flate-compressed at the document's level (D-08).
- **Colour types:** grey and RGB keep theirs. A palette image becomes RGB, from its palette's colours, since an average of indices means nothing. Grey of 1, 2 or 4 bits becomes 8-bit grey. 16 bits stay 16 bits.
- **Transparency:** an alpha channel keeps its depth, and `tRNS` becomes an 8-bit soft mask, as IM-06 has it.
- **Its profile,** grey or RGB, is the file's (IC-03, IC-06). A palette's RGB profile goes with the RGB image it becomes.

### DS-06 Memory

- **One image at a time:** an image is decoded, scaled and encoded when it is written, and its buffers are dropped before the next is written.
- **A limit for every image:** before anything is allocated, the bytes that decoding and scaling would hold at once are worked out from the header: a JPEG's samples, and for a progressive one its coefficients; a PNG's samples once expanded to 8 or 16 bits and to RGB from a palette (DS-05), which can be many times its packed size; and the scaler's rows and the new image. Over 256 MiB, the image is written as it is, with the diagnostic. *The author's call: no buffer then nears .NET's 2 GiB limit on an array, and a PNG that IM-02 accepts can't make the document fail.*

*Noted 2026-12-26, during [P4.8](../execution-logs/2026-12-26-issue-234-downsampling.md):* what is counted is added up as if it were all held at once. For a JPEG that is also the encoder's coefficients and the new file, and for a PNG the compressed copy of the new image. A palette, or a grey PNG under 8 bits, is held packed and expanded a row at a time, so it takes less memory than is counted; the limit then bounds the time that a small file can take. A PNG that PDF can't read as it is is decoded again to compare the two (DS-02), after the scaler's buffers are dropped, and its compressed copy is held only while it is no longer than the scaled image's. So comparing takes no more than what is counted.

*Noted 2026-12-28, during [P4.12](../../0.14.0/execution-logs/2026-12-28-issue-252-webp-lossy.md):* a lossy WebP is the exception to that last sentence. PDF can't hold one, so as it is it becomes a JPEG of all its pixels (WP-03 of the [P4 image formats spec](../../0.14.0/specs/2026-12-27-p4-image-formats-design.md)), which is made whole before the two are compared. At 89 megapixels, the most that is read, that takes some 400 MiB beside the file: 3 bytes a pixel for the encoder's coefficients, and the JPEG twice. A document that doesn't downsample takes nearly as much, since it writes that JPEG. The limit still holds for the scaling itself.

*Noted 2026-12-30, during [P4.15](../../0.14.0/execution-logs/2026-12-30-issue-255-gate.md):* an image of the package `Maviray.Pdf.Images` with transparency holds another byte a pixel while its hidden colours are filled in (IF-03 of the [P4 image formats spec](../../0.14.0/specs/2026-12-27-p4-image-formats-design.md)). The limit doesn't count it, since large images that are read today would then be refused. So the largest RGBA image, of 67 megapixels, takes 320 MiB to decode, and the GIF with the largest canvas, of 134 megapixels, 384 MiB. A lossy WebP with a hidden pixel takes up to 3 bytes a pixel more than the note above has it, as its luma and chroma are held whole too.

*Noted 2026-12-31, during [P5.1](../../0.15.0/execution-logs/2026-12-31-issue-264-png-hidden-colours.md):* a PNG with a hidden pixel holds another byte a pixel too now, while its hidden colours are filled in (IM-13 of the [P5 accessible PDF spec](../../0.15.0/specs/2026-12-30-p5-accessible-pdf-design.md)). The limit doesn't count it, for the same reason. The largest RGBA PNG, of 67 megapixels, takes 320 MiB to decode, and the transparent PNG with the most pixels, 238 million of 1-bit grey with `tRNS`, 483 MiB.

### DS-07 The diagnostic

`ImageNotDownsampled` is raised once for each image file whose draws all need downsampling and that is written as it is instead, when the document closes, with the page and element path of its first draw (L-14). Its message gives the format and the size in pixels, and why: the image would take more than 256 MiB to decode and scale, or its data can't be decoded, with what was wrong and where. An image kept because it is smaller as it is (DS-02), or under the threshold (DS-01), raises none.

*Noted 2026-12-26, during [P4.8](../execution-logs/2026-12-26-issue-234-downsampling.md):* two draws that each need fewer pixels than the image has, along different axes, can together need all of them (DS-02). The image is then written as it is, and raises none either.

### JD-01 What the decoder reads

- **Every JPEG IM-02 accepts:** baseline, extended and progressive (`SOF0`, `SOF1`, `SOF2`), Huffman-coded, 8 bits a sample, with 1, 3 or 4 components, each with sampling factors from 1 to 4 (T.81, Annexes A to G). This includes restart intervals, progressive scans by spectral selection and successive approximation, and the `DHT`, `DQT` and `DRI` segments between scans.
- **Damage:** a wrong Huffman code, a coefficient out of range, a scan whose data ends before its last block, a restart marker out of sequence, or a progressive JPEG whose scans leave a coefficient never sent, is an error, and DS-07 writes the image as it is. *The author's call: a decoder that fills in what is missing would show a picture that its own file doesn't, and the file as it is still draws in viewers as they choose.*
- **Sampling factors** that don't divide the largest of each axis, such as 3 and 2, can't be decoded, and DS-07 writes the image as it is. *The author's call: the libjpeg in Pillow refuses them too, so the gate's reference has nothing to compare with.*
- **A progressive JPEG's scans** must follow T.81's rules (G.1.1.1): a DC scan before any AC scan of its component, an AC scan of one component, and each refinement one bit after the scan before it, or it is damage, as above. *The author's call: each bit of each coefficient is then sent once at most, which bounds the number of scans, where libjpeg only warns.*
- **Bounds:** the work is linear in the file's size and its pixels, and memory is bounded by DS-06, so a hostile file can't hang the decoder or exhaust memory (IM-09).

### JD-02 Colours

- **Three components** are YCbCr, converted to RGB by JFIF 1.02's equations in integers, unless IM-05 says the file holds RGB: ids `R`, `G` and `B` without a JFIF or Adobe marker, or an Adobe marker whose transform is 0. The decoder reads this from the rule `JpegImage` applies today, so the colours decoded are the colours a viewer draws from the file as it is.
- **Four components** are CMYK as stored, inverted as Adobe's are. An Adobe marker whose transform is 2 means YCCK: Y, Cb and Cr are converted as three components are, and 255 minus each result is the stored C, M or Y; K is as stored.
- **One component** is grey.

*Amended 2026-12-25, during [P4.6](../execution-logs/2026-12-25-issue-232-jpeg-decoder.md):* four components are YCCK when an Adobe marker's transform is anything but 0, not only 2. Adobe's note gives a transform of 1 no meaning there, but libjpeg, which poppler and Chrome use, reads any transform but 0 as YCCK, so a file read as stored would change colour when it is scaled down.

### JD-03 Upsampling and the inverse DCT

- **Chroma at half the width or height** is upsampled by linear interpolation between its samples, sited as JFIF 1.02 sites them. Other factors repeat each sample. *The author's call: the result is scaled down next, so a finer filter wouldn't show.*
- **The inverse DCT** is the Loeffler, Ligtenberg and Moschytz algorithm in integers.
- **Against a reference:** each test JPEG's decoded samples are compared with Pillow's (libjpeg-turbo, slow integer DCT, fancy upsampling), within a tolerance the plan pins, and the log records the largest difference.

### JE-01 What the encoder writes

- **Baseline sequential,** Huffman-coded, 8 bits a sample (T.81, Annex F), with the markers `SOI`, `DQT`, `SOF0`, `DHT`, `SOS` and `EOI`, and an `APP14` marker for CMYK, with transform 0. No other markers, and no restart intervals.
- **Components:** grey has one, at 1 by 1. RGB is converted to YCbCr by JFIF 1.02's equations in integers, with Cb and Cr at 1 by 1, and Y, along each axis, at the source's largest factor divided by its smallest chroma factor, and at most 2: 2 by 2 for a 4:2:0 source, 2 by 1 for 4:2:2, and 1 by 1 for 4:4:4 or a file that holds RGB. Subsampled chroma is the average of each block of samples it covers. *The author's call: keeping the source's chroma never makes colour edges coarser than the source chose to be.* CMYK has four, at 1 by 1, stored inverted, as they were read.
- **Edges:** an image whose size isn't a whole number of blocks is padded by repeating its last row and column.

*Added 2026-12-26, from [P4.7](../execution-logs/2026-12-25-issue-233-jpeg-encoder.md)'s review:* where Cb and Cr have factors of their own, as `21` and `12` with Y at `22`, the rule gives both the coarser of the two along each axis, so an edge can become coarser than its source there. Hardly any file has them, and the rule stays.

### JE-02 Quantization and Huffman tables

- **Quantization:** T.81 Annex K's luminance and chrominance tables, scaled by the quality as RFC 2435's Appendix A has it, each entry from 1 to 255, except that the quality isn't capped at 99: 100 gives the scale 0, so every entry is 1. *The author's call: 100 then differs from 99, as it does in libjpeg and in Pillow, which the gate uses, and the XML docs say so.* Grey uses the luminance table, and CMYK the luminance table for all four components.
- **Huffman tables** are made for each image from its symbol counts, by Annex K.2, with no code longer than 16 bits and no code of all ones.
- **The forward DCT** is the same algorithm as JD-03's, in integers.

### IC-06 A profile's tags

This replaces the sentence "Its tags aren't interpreted" of the P4 object streams, colour profiles and CMYK spec's IC-02. Every other check of IC-02 holds. A profile is used only when its tag table has the tags that draw its colours, each with a type the ICC specification allows for it, read from the 4 bytes at the tag's offset:

| Colour space | Tags |
| --- | --- |
| `GRAY` | `kTRC`, of type `curv` or `para`; or `A2B0` |
| `RGB ` | `rXYZ`, `gXYZ` and `bXYZ`, of type `XYZ `, and `rTRC`, `gTRC` and `bTRC`, of type `curv` or `para`; or `A2B0` |
| `CMYK` | `A2B0` |

`A2B0` is of type `mft1`, `mft2` or `mAB `. Nothing past a tag's type is read. A profile without them is ignored, with `ColorProfileIgnored` (IC-05), whose message names the first tag missing or of the wrong type, and its image is written in its device space, as in 0.11.0. So in PDF/A a CMYK JPEG whose profile lacks `A2B0` is refused, as one without a profile is (IC-04). This holds with the setting or without it.

### RG-01 What doesn't change

- **A document without the setting** is written as in 0.12.0, byte for byte, and runs the passes it runs in 0.12.0, except an image whose profile IC-06 now ignores.
- **The gate files:** the sixteen of 0.12.0, and the eighteen written with object streams, keep their hashes and their approved renders. Their profiles have the tags IC-06 asks for. Each work item's log records the comparison.
- **The benchmarks:** the scenarios don't change, and the allocation guard keeps its ceilings.
- **What changes for a caller:** a profile without the tags that draw its colours is ignored, with a diagnostic, where 0.12.0 embedded it, and in PDF/A a CMYK JPEG with such a profile is refused.

### RG-02 The 0.13.0 gate

**A downsampling sampler,** on A4 pages, written with `DownsampleImages(150)`, without a conformance, covers:
- **JPEGs:** an RGB photo at 4:2:0, the same at 4:4:4, a progressive one, an extended one, one with restart intervals, a grey one, a CMYK one with a press profile, an RGB one with a Display P3 profile, and one with orientation 6;
- **PNGs:** an RGB photo, one with an alpha channel, a grey one at 16 bits, a palette with `tRNS`, and grey at 1 bit;
- **the rules:** one image drawn at two sizes that need downsampling, written once at the larger; one drawn at such a size and at one within 1.5 times the target, kept as it is; one within 1.5 times the target, kept as it is; one inside `Scale(0.5)`; and a small, flat one whose scaled data wouldn't be smaller, kept as it is.

**Its PDF/A-2b version** holds the same images.

They pass when:
- qpdf passes both, and veraPDF the PDF/A-2b version;
- `pdfimages -list` gives each image the size in pixels, the encoding and the colour space that DS-01 to DS-05 give it;
- each downsampled image's data, decoded by Pillow, matches its file decoded by Pillow and scaled to the same size by an exact area average, which the gate's script computes in rational numbers, within a tolerance the plan pins: per sample for a PNG, at most 1, and by the mean and largest difference for a JPEG;
- at whole ratios, the script's average also matches Pillow's `reduce`, so the reference is checked against a second one;
- the images kept as they are hold their files' data, as 0.12.0 writes it;
- their renders by poppler and PDFium are approved (VR-03);
- their text copies out as the source strings;
- each file's SHA-256 is the same on Windows and Linux;
- the sampler is smaller than the same document without the setting, and both sizes are recorded;
- they raise no diagnostic;
- the log records how long the sampler takes to write, with the setting and without.

**With object streams on,** the sampler and its PDF/A-2b version pass the checks the P4 object streams, colour profiles and CMYK spec's RG-02 sets for every gate file.

**Also:**
- every other gate document keeps its hash and renders (RG-01);
- every test JPEG in the repository is decoded and compared with Pillow (JD-03);
- the error cases of NA-01, DS-06, DS-07, JD-01 and IC-06 have tests;
- the damage tests (IM-09) also write each damaged JPEG with the setting on, at a size that decodes it, and each is downsampled or written as it is, with the diagnostic;
- the `jpeg` fuzz target also writes each input with the setting on, at a size that decodes it, and its fuzz runs pass (IM-09);
- the viewer check gains the sampler: whether each image looks as its original does at its size, with no blocks, fringes or dark edges, in Acrobat, Chrome and Firefox.

### RG-03 Documentation and delivery

This spec, the release index and the design document's amendments ship in one docs pull request. The amendments (draft v0.21):
- **Public API design:** the settings gain `DownsampleImages`, and the diagnostics `ImageNotDownsampled`, with NA-01's names.
- **Images and vector graphics:** the image table and the image options say what DS-01 to DS-05 do, and a profile needs its tags (IC-06).
- **Testing and validation:** the JPEG decoder is fuzzed and compared with Pillow, and the gate's sampler is checked against an exact area average.

The P4 object streams, colour profiles and CMYK spec's IC-02 gains a dated line that points to IC-06. When 0.13.0 is released, the README's status names downsampling.

## Work items

They run in order. P4.6 and P4.7 don't depend on each other, but P4.8 needs both. The renders are approved once, in the gate.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P4.5** Profiles' tags | IC-06 | Each colour space's tags, present, missing and of the wrong type; `A2B0`'s types; tags that share an offset; the diagnostic's message; PDF/A's refusal | The suite passes, and every gate file keeps its hash |
| **P4.6** The JPEG decoder | JD-01 to JD-03; DS-06's limit for a JPEG | Each kind of JPEG the repository's test images hold, against Pillow; sampling factors, restart intervals, progressive scans; each damage of JD-01; the limit; the fuzz seeds | The suite passes, and the fuzz runs pass |
| **P4.7** The JPEG encoder | JE-01, JE-02 | Grey, RGB at 4:2:0, 4:2:2 and 4:4:4, and CMYK; sizes that aren't whole blocks, down to 1 by 1; qualities 1, 85, 99 and 100; the tables; Pillow's and qpdf's reading of the output; the same bytes on both platforms | The suite passes |
| **P4.8** Downsampling | NA-01; DS-01 to DS-07 | Arguments; the threshold, each axis, `Scale` and orientation; one image for each file, at the largest size its draws need, written when the document closes; kept when smaller; each JPEG and PNG kind; transparency; profiles; PDF/A; DS-06's limit for a PNG, a 1-bit palette among them; the diagnostic; the damage tests with the setting on | The suite passes, the fuzz runs pass, and every gate file keeps its hash |
| **P4.9** The 0.13.0 gate | RG-01, RG-02 | The downsampling sampler and its PDF/A-2b version, and their renders | All of RG-02 passes in CI |

**Test images,** chosen by the author within the constraints: made by a script beside them from generated pixels, with Pillow, as the repository's JPEGs are, and at most a few photos under a licence that allows them in the repository, such as CC0, with the licence beside them. The plans give each one's source and SHA-256.

## Risks

- **The variety of real JPEGs.** Cameras, phones and editors write odd sampling factors, restart intervals and progressive scripts. The decoder is compared with Pillow on every test image, the damage tests and the fuzzer cover what goes wrong, and a JPEG it can't decode is written as it is, so a decoder bug costs bytes, not a document.
- **Speed.** A 12-megapixel photo decoded, scaled and encoded in managed integer code may take around a second. The gate records the time; work on speed waits for a need.
- **Quality.** At 85, with the source's chroma, a photo at its new size looks as it did, but a sharp diagram saved as a JPEG may blur a little more. A caller can raise the quality, and the viewer check records how the sampler looks.
- **Profiles that IC-06 now ignores.** An image whose profile 0.12.0 embedded may be drawn in its device space instead, and in PDF/A a CMYK JPEG with such a profile is refused. The diagnostic names the missing tag, and the release notes say so.
- **Memory.** A single image may take up to 256 MiB while it is written, whether a JPEG or a PNG. A caller with less to spare leaves the setting off, or scales the photo first.

## Left to the builder

- Internal type and member names, and how the decoder, the scaler and the encoder hand samples to each other.
- How the canvas hands the drawing matrix and the element path to the images' writer, which are internal, so L-03's element protocol doesn't change.
- The intermediate precision and the rounding of DS-03, and the integer constants of the DCTs, within their decisions.
- The diagnostic's exact wording, which plans pin in tests.
- The sampler's content, its images and the tolerances, within RG-02.
- Which test images, within the constraints.
