# P4.12 WebP, lossy: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Image` takes lossy WebP files, with their transparency, and writes them as JPEGs of quality 90, or without loss with `ExactPixels()` (WP-03, IF-04, IF-05).

**Architecture:**
- **`Vp8Decoder` gives rows of luma and chroma,** from the top, and holds three rows of macroblocks at a time. The JPEG encoder, the conversion to RGB and the scaler all read from it, so none of them needs the whole picture decoded first.
- **The JPEG encoder gains a second entry,** which takes luma and chroma rows as they are. The first one, for RGB, doesn't change.
- **`LossyWebPImage` derives from `DecodedImage`,** whose own ways of writing and scaling are what `ExactPixels` asks for. It replaces them with a JPEG unless the document wants exact pixels.
- **The setting** reaches the image through one member of the core, `RasterImage.WithExactPixels`, which P4.14's TIFF pages can use too.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; libwebp 1.6.0's `dwebp` for the samples' hashes, once; Pillow 13.0.0 on Windows and 12.1.1 in CI; qpdf and poppler's `pdfimages`; SharpFuzz and libFuzzer in CI.

**Spec:** [P4 image formats](../specs/2026-12-27-p4-image-formats-design.md): WP-03, IF-02 to IF-05, NA-01's `ExactPixels`, RG-01, and P4.12's row under Work items.

## Global Constraints

- **A document that draws only JPEG and PNG files doesn't change by a byte** (RG-01). The eighteen gate files and the twenty with object streams keep their hashes, and the allocation guard its ceilings.
- **One line of public API is new:** `static SettingsBuilder ExactPixels(this SettingsBuilder settings, bool value = true)`, in `Maviray.Pdf.Images`' `PublicApi.txt`. Every new type is internal, in the namespace `Maviray.Pdf.Imaging`.
- **No package gains a dependency.**
- **Integers only,** so the samples and the JPEG are the same on every platform.
- **Clean-room:** the text of RFC 6386 and RFC 9649 only. RFC 6386's section 20, the reference source, was cut out of the copy that is read. `dwebp` and Pillow are run only as outside checks, and no decoder's code is read.
- **The process rules hold:** one type per file, no partial types; tests first; `TreatWarningsAsErrors`; XML docs as the surrounding code has them; a test's added lines stay ASCII.
- **Tests run** through `scratchpad/p252`'s scripts, which are #251's pointed at `scratchpad/w252`. The classes that use Pillow also run with 12.1.1 before a push.
- **The baseline** on `c442856`, in Release, was run while planning: 5,805 tests, 5,802 passed, 2 skipped and 1 failed on Windows; every gate file matches. The one that failed is `RoundTripTests.FillingAtTheMeasuredWidthGivesTheSameLines`, whose random seed, 1804234159, found an old defect in the text layout. It has nothing to do with this work, and is fixed apart from it, in #258.
- **Each task ends with one commit,** `#252 <summary>`. The records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## What was measured while planning

A throwaway decoder and a throwaway writer of VP8 streams (`scratchpad/p252/proto`) were compared with `dwebp -yuv`, sample for sample.

- **10,000 streams** of random contents, with every mode, segment setting, filter setting, quantizer and partition count, and sizes from 1 to 199 pixels a side: every sample is the same. 3,000 of them have the extreme coefficients that the note below the table is about.
- **162 files** that libwebp wrote in 18 settings and 9 sizes, down to 1 by 1: the same.
- **All 485 different lossy files found on this machine:** the same, and the alpha of the 349 that have one equals Pillow's.

**What RFC 6386's text leaves open, or gets wrong,** settled by those comparisons:

| Question | Answer |
| --- | --- |
| The order of the coefficients, "zig-zag", isn't printed | 0, 1, 4, 8, 5, 2, 3, 6, 9, 12, 13, 10, 7, 11, 14, 15 |
| How the quantizers of the second-order and chroma coefficients are scaled | Second-order DC times 2; its AC times 155 / 100, at least 8; chroma DC at most 132. The index, with its segment's value and its delta added, is held to 0 to 127 once, at the end |
| The segments' mode: 9.3 says 0 is absolute, 19.2 says 1 is | 1 is absolute |
| Segments without values of their own | Absolute zeros, not the frame's values |
| How the filter's adjustments apply | The level, plus its segment's value, plus the first reference delta, plus the first mode delta for a macroblock predicted by subblocks, held to 0 to 63 once, at the end |
| The pixel above and left of a macroblock in the first column | 127 in the top row, 129 below it |
| A block of sixteen coded zeros | Counts as having coefficients for its neighbours, though the text asks for a non-zero one. For the filter, a second-order block counts only by what it gives the luma blocks |
| A macroblock marked as without coefficients | Clears its neighbours' contexts, but not the second-order one where it is predicted by subblocks |
| When data has ended | When a bit is read and the eight that decide it aren't all there |

- **Extreme coefficients,** which no encoder writes, overflow 16 bits in the transforms. There `dwebp` differs from itself: its SSE code gives other samples than its plain code, `dwebp -noasm`. Calculated in 32 bits, all 3,000 such streams equal the plain code's.
- **RGB,** by Rec. 601 with the chroma interpolated, differs from Pillow's by 2 at most, and by 0.41 on average at worst, since libwebp rounds in between.
- **The JPEG,** against the WebP, both as Pillow decodes them, over 165 files:

  | | From the luma and chroma | By way of RGB |
  | --- | --- | --- |
  | Mean difference | 2.5 | 3.5 |
  | Largest difference | 35 | 78 |
  | Size | 3 to 5% more | |

- **A frame smaller than its canvas,** as a JPEG: with black around it, the frame's outermost pixels are up to 27 off. With its edge pixels repeated around it, 9.
- **Time,** before any tuning: a 12-megapixel photo takes 0.2 to 0.45 s to check, and 1.0 to 1.3 s to write as a JPEG. The largest that IF-02 accepts, 16,383 by 5,461, takes 1.9 s to write in one colour and 5.5 s when busy.
- **Memory:** the decoder holds under 1 MiB at the largest width. Writing the largest as a JPEG allocates 258 to 293 MiB, less than the spec's 450 MB.

## Rulings made while planning

Where a ruling could reasonably have gone the other way, it says what it costs if it is wrong.

1. **The samples are `dwebp`'s** wherever RFC 6386's text is silent, wrong or contradicts itself, as WP-03 has it. The table above lists the cases. Extreme coefficients are calculated in 32 bits, as its plain code does.

   *If wrong:* only streams that no encoder writes look different.
2. **At the call, a file is read but not built:** the modes and coefficients of every macroblock are decoded, and the prediction, the transforms and the filter are left out. Nothing in those can fail, so what passes can be written. The alpha is decoded whole.
3. **A frame's edge pixels are repeated over the canvas around it,** at alpha 0, in the JPEG, in the RGB and when it is scaled. A lossless frame keeps black there, as in P4.11.

   *If wrong:* a program that ignores soft masks shows streaks instead of black.
4. **Range and colour, in integers, a half rounded up:**
   - for the JPEG, luma `(Y - 16) * 255 / 219` and chroma `128 + (C - 128) * 255 / 224`, held to 0 to 255;
   - for RGB, chroma interpolated by 9, 3, 3 and 1 sixteenths, with the edge repeated, then, with `u` and `v` its sixteenths less 2,048 and `y` luma less 16, over 2^20 and held to 0 to 255: red `1,220,945 y + 104,597 v`, green `1,220,945 y - 25,675 u - 53,279 v`, blue `1,220,945 y + 132,201 u`.
5. **A side over 65,535 pixels,** which only an animation's canvas can have, doesn't fit a JPEG, so the picture is written without loss, as TF-05 has it for a TIFF.
6. **Scaled:** the rows go through RGB and the scaler, then to a JPEG at 4:2:0 and the setting's quality. DS-06's limit counts the scaler's rows and, for each new pixel, 9 bytes for the RGB and the encoder's file, 6 for its coefficients by whole blocks of 16, and 2 more with a mask. With `ExactPixels` it is scaled as a PNG is.

   *If wrong:* with `ExactPixels`, a picture of over about 80 megapixels isn't scaled, and the diagnostic says so.

   *Amended after the final review:* before the JPEG, each pixel whose new alpha is 0 takes the colour of the nearest one that isn't. The scaler leaves it the plain average of the hidden colours, which the JPEG mixed into the visible edge.
7. **The alpha** is the first `ALPH` chunk before the image, in the file or in the frame, whether `VP8X`'s flag is set or not, as P4.11's ruling 4 has it. One after the image is skipped. Its preprocessing and reserved bits are ignored, as RFC 9649 says. A mask is written only when a pixel isn't opaque or the frame doesn't cover its canvas.

   *If wrong:* a file with two `ALPH` chunks looks different from `dwebp`'s picture, which takes the last. Pillow refuses it.
8. **The limit** is worked out from the headers as in P4.11: 3 bytes for each pixel of the canvas, and 1 more with an `ALPH` chunk or where the image doesn't cover its canvas.
9. **What counts as damage,** beside P4.11's ruling 7, after `The WebP is damaged: ` and before a full stop:

   | What is wrong | Problem |
   | --- | --- |
   | Data that ends early: the header, the first partition, any partition that is needed, the alpha | `its image data ends before its last pixel` |
   | Not a key frame | `its image isn't a key frame` |
   | The bit that says it is shown isn't set | `its image is marked as not shown` |
   | The start code | `its image data has the start code {xx xx xx}, not 9D 01 2A` |
   | A side of 0 | `its image is {w} by {h} pixels` |
   | A partition that is read and starts with FF, which section 7.3 rules out (found in Task 6) | `one of its image's partitions starts with 0xFF` |
   | An `ALPH` without a byte | `its ALPH chunk is empty` |
   | An alpha's compression of 2 or 3 | `its alpha has compression {n}, not 0 or 1` |

   And refused with `NotSupportedException`: `The WebP has version {n} of the lossy format, which the library doesn't read.`, for 4 to 7. `dwebp` refuses all of these too.
10. **What isn't damage:** the scaling bits, the reserved colour space and the clamping bit, which are ignored; a partition whose stated size runs past the data, as long as nothing in it is missed; an empty partition that no row uses, which `dwebp` refuses; and data left over, in a partition or after the alpha. The padding byte after a chunk of odd length isn't data, though `dwebp` reads it as such.

    *If wrong:* a file that lost exactly its last byte, and has a padding byte in its place, is refused where `dwebp` reads it. None of the 647 files compared is one.
11. **`ExactPixels` before `Register`** has no effect and throws nothing, since NA-01 lets it work without.
12. **The tables** are copied from RFC 6386's sections 11, 13 and 14, so `THIRD-PARTY-NOTICES.md` names it.

## Review Focus

1. **A logo with transparent surroundings,** as it is and scaled down: no dark or coloured fringe where it meets the page (Task 4: `TransparentEdgesStayClean`).
2. **An animated sticker whose first frame is smaller than its canvas:** in its place, transparent around it, its edge undisturbed (Task 4: `TheFirstFrameIsPlacedOnItsCanvas`).
3. **A picture of odd size, or thinner than 16 pixels,** down to 1 by 1: no missing or repeated row or column (Task 2: `EachSizeIsRight`; Task 3: `EverySizeReadsBack`; Task 4: `EachFileMatchesPillow`).
4. **A photo whose download stopped,** the most common damage: refused at the call, never half a picture (Task 2: `DataThatEndsEarlyIsDamage`; Task 6).
5. **One picture drawn in two documents, one with `ExactPixels` and one without:** each as its own document asks (Task 5: `TheSettingIsTheDocuments`).

---

### Task 1: The container gives a lossy image and its alpha

**Files:**
- Create: `src/Maviray.Pdf.Images/WebPFrame.cs`, `Vp8Header.cs`.
- Modify: `src/Maviray.Pdf.Images/WebPFile.cs`, `WebPImage.cs`; `tests/Maviray.Pdf.Tests/Imaging/WebPFileTests.cs`, `TestWebP.cs`.

**Interfaces:**
- Produces:
  - `internal readonly record struct Vp8Header(int Width, int Height, int FirstPartition)`, with `const int Length = 10` and `static Vp8Header Read(ReadOnlySpan<byte> data)`.
  - `internal sealed record WebPFrame(int Width, int Height, bool HasAlpha, bool IsLossy, ReadOnlyMemory<byte> Data, ReadOnlyMemory<byte> Alpha)`: `Data` is the lossless stream after its header, or the whole of `VP8 `; `Alpha` is the whole of `ALPH`, or empty.
  - `WebPFile.Image` becomes a `WebPFrame`, and `WebPFile.Data` goes.
  - `TestWebP.LossyHeader(int width, int height, int version = 0, int firstPartition = 0, bool shown = true)`.

- [ ] **Step 1: the failing tests,** in `WebPFileTests`.

  | Test | It checks |
  | --- | --- |
  | `ALossyFileIsRead` | Simple, extended, and in a frame at (4, 6): its size, `IsLossy`, its data whole; the scaling bits set and not |
  | `TheAlphaIsTheFirstBeforeTheImage` | Ruling 7: with the flag and without; two of them; one after the image; an unknown chunk between; in a frame; beside a `VP8L`, where it is skipped |
  | `EachDamageHasItsMessage` | Ruling 9's rows on the header and the empty `ALPH`; 0 and 9 bytes of data; a first partition a byte longer than the data |
  | `EachRefusalNamesItsKind` | Versions 4 and 7. Versions 1 to 3 are read |

- [ ] **Step 2: run.** Expected: every new row fails, and the others pass.
- [ ] **Step 3: build** rulings 7, 9 and 10. `WebPImage.Read` keeps refusing a lossy image with today's message, until Task 4.
- [ ] **Step 4: run** `WebPFileTests`, `WebPImageTests`, `DamagedWebPTests` and `ImageFormatsTests`. Expected: all pass. **Mutants:** the scaling bits left in the width, `ALossyFileIsRead` fails; the last `ALPH` taken, or one after the image, `TheAlphaIsTheFirstBeforeTheImage` fails.
- [ ] **Step 5: commit** `#252 read a lossy WebP's chunks`.

### Task 2: The lossy decoder

**Files:**
- Create in `src/Maviray.Pdf.Images/`: `Vp8Decoder.cs`, `Vp8BoolReader.cs`, `Vp8FrameHeader.cs`, `Vp8Modes.cs`, `Vp8Coefficients.cs`, `Vp8Prediction.cs`, `Vp8Transforms.cs`, `Vp8LoopFilter.cs`, `Vp8Tables.cs`.
- Create in `tests/Maviray.Pdf.Tests/Imaging/`: `TestVp8BoolWriter.cs`, `TestVp8Writer.cs`, `Vp8Kinds.cs`, `Vp8DecoderTests.cs`, `Images/vp8-samples.txt`, `Images/make_vp8_samples.py`.
- Modify: `THIRD-PARTY-NOTICES.md`.

**Interfaces:**
- Consumes: `Vp8Header`, `WebPFile.Damaged`, `WebPFile.EndsEarly`, `TestWebP`.
- Produces:
  - `internal sealed class Vp8Decoder(ReadOnlyMemory<byte> data)`, for the whole of a `VP8 ` chunk: `int Width`, `int Height`, `ReadOnlySpan<byte> Luma(int row)` and `ReadOnlySpan<byte> Chroma(int plane, int row)`, plane 0 for blue (U) and 1 for red (V). The rows are cut to the picture's size, luma's to its width and chroma's to half of it, rounded up. They are asked for from the top, and the 16 luma and 8 chroma rows before the last one asked for can be asked for again.
  - `static void Vp8Decoder.Check(ReadOnlyMemory<byte> data)`: ruling 2's reading, which throws what decoding would.
  - `internal sealed record TestVp8Writer`, with an `init` property for each field of the header, functions of the macroblock for its segment, its skipping and its modes, and one of the block and position for the coefficients; and `byte[] Build()`. It is `scratchpad/p252/proto/Writer.cs`, made readable. Its random numbers are its own, not `System.Random`'s.
  - `Vp8Kinds`: the streams by name, for this task and Task 6.

- [ ] **Step 1: the hashes.** With `MAVIRAY_PDF_WRITE_VP8_KINDS` naming a folder, a test writes each kind there as a WebP. `make_vp8_samples.py <dwebp> <folder>` runs `dwebp -noasm -nodither -yuv` on each and writes `vp8-samples.txt`: a comment with the version and SHA-256 of libwebp's archive, then each kind's name and its samples' SHA-256. Expected: for all kinds but `extreme coefficients`, `dwebp` with its SSE code gives the same hash.
- [ ] **Step 2: the failing tests,** in `Vp8DecoderTests`.

  | Test | It checks |
  | --- | --- |
  | `EachKindMatchesDwebp` | The hash of each kind's samples: each of the 4 luma, 4 chroma and 10 subblock modes alone, and all mixed; both filters at levels 1, 15, 40 and 63 with sharpness 0, 3 and 7; filter adjustments, with negative ones; segments, absolute and added, without a map, and without values; 1, 2, 4 and 8 partitions; the quantizers 0, 40 and 127, and each of the five deltas at -15 and 15; changed probabilities; skipped macroblocks, with and without the flag; blocks of sixteen zeros; every size of coefficient; `extreme coefficients`; versions 0 to 3, and the ignored bits |
  | `EachSizeIsRight` | The hashes of 1 to 33 pixels a side, along each axis |
  | `RowsCanBeAskedForAgain` | The 16 and 8 rows before the last one asked for, across the edges of macroblock rows, on 40 by 70 pixels |
  | `DataThatEndsEarlyIsDamage` | The first partition, the only other one, and the second of four, each cut by 1 to 24 bytes: `Check` and decoding agree on every cut. Of the cuts that leave an even length, so that there is no padding byte, they refuse those that `dwebp` refused, whose list is in `vp8-samples.txt` |
  | `WhatIsNotDamage` | Ruling 10's partitions and data left over |
  | `CheckBuildsNoPixels` | `Check` allocates less than a quarter of what decoding does, on 4,096 by 64 pixels |

- [ ] **Step 3: run.** Expected: with stubs, every test fails.
- [ ] **Step 4: build** the decoder by ruling 1, one row of macroblocks at a time:
  - A row is built whole, unfiltered. Its last lines are copied, for the next row's prediction, before the filter runs over it.
  - The filter changes up to three lines of the row above, so a row is given only when the next one is filtered.
  - Past the end of its data, the reader gives zeros and remembers it. That is checked after each macroblock.
- [ ] **Step 5: run** `Vp8DecoderTests`. Expected: all pass. **Mutants:** the corner in the first column 127; the subblocks 7, 11 and 15 without the row above the macroblock; the prediction from filtered lines; the level clamped before its adjustments; the quantizer's index clamped before its delta; the second-order context cleared for a skipped macroblock of subblocks; a high-variance threshold of 14 or 16 in place of 15; each fails `EachKindMatchesDwebp`. The end of the data noticed a byte late fails `DataThatEndsEarlyIsDamage`.
- [ ] **Step 6: the real files again.** A throwaway program compares the built decoder with `dwebp` on the planning's 162 and this machine's 485 files, and on 10,000 random streams. Expected: every sample is the same. None is committed.
- [ ] **Step 7: the notices:** RFC 6386, with the licence that the IETF Trust's provisions of its date give for its code. They are read again first, since it is an Independent Submission.
- [ ] **Step 8: commit** `#252 decode lossy WebP data`.

### Task 3: The JPEG encoder takes luma and chroma

**Files:**
- Create: `src/Maviray.Pdf/Imaging/PlaneRow.cs`.
- Modify: `src/Maviray.Pdf/Imaging/JpegEncoder.cs`; `tests/Maviray.Pdf.Tests/Imaging/JpegEncoderTests.cs`.

**Interfaces:**
- Produces:
  - `internal delegate void PlaneRow(int component, int row, Span<byte> samples)`: component 0 is luma, 1 blue chroma and 2 red chroma, each at full range. A chroma row is half as wide, rounded up.
  - `static byte[] JpegEncoder.Encode(PlaneRow read, int width, int height, int quality)`, at 4:2:0. It asks for each row once, a component's from the top, and for the chroma of 8 rows after the luma of the 16 it goes with.

- [ ] **Step 1: the failing tests,** in `JpegEncoderTests`.

  | Test | It checks |
  | --- | --- |
  | `PlanesMakeTheSameFileAsRgb` | Grey pictures, whose luma is their grey and whose chroma is 128: the bytes of the RGB entry's file at 4:2:0, at 1 by 1, 16 by 16, 17 by 33 and 61 by 47 |
  | `PlanesKeepTheirPlaces` | A step in each component alone, at its own place: Pillow's `YCbCr` samples of the file at quality 100 are within 2 |
  | `EverySizeReadsBack` | Its rows for planes too, 1 to 33 pixels a side |
  | `RowsAreAskedForInOrder` | Each row once, in the order above |
  | `WhatIsOutOfRange` | The new entry's arguments: sides under 1 and over 65,535, quality 0 and 101, a null `read` |

- [ ] **Step 2: run.** Expected: with a stub, the new rows fail.
- [ ] **Step 3: build.** It holds one row of blocks of each component beside the coefficients. The last column and row are repeated to whole blocks (JE-01).
- [ ] **Step 4: run** `JpegEncoderTests`, `JpegEncoderReadersTests`, `DownsampledJpegTests` and the gates. Expected: all pass, and no gate file changes. **Mutants:** blue and red chroma exchanged, `PlanesKeepTheirPlaces` fails; the last row not repeated, `PlanesMakeTheSameFileAsRgb` fails.
- [ ] **Step 5: commit** `#252 let the JPEG encoder take luma and chroma`.

### Task 4: `Image` takes a lossy WebP

**Files:**
- Create in `src/Maviray.Pdf.Images/`: `LossyWebPImage.cs`, `LosslessWebPImage.cs`, `LossyRows.cs`, `VideoColours.cs`, `WebPAlpha.cs`.
- Create: `tests/Maviray.Pdf.Tests/Imaging/LossyWebPImageTests.cs`, `WebPAlphaTests.cs`; `Imaging/Images/texture-lossy.webp`, `texture-lossy-alpha.webp`, `landscape-lossy.webp`.
- Modify: `src/Maviray.Pdf.Images/WebPImage.cs`, `ImageFormats.cs` (docs), `Maviray.Pdf.Images.csproj` (description); `src/Maviray.Pdf/Fluent/ContainerExtensions.cs` (the docs of both `Image` calls); `tests/Maviray.Pdf.Tests/Imaging/WebPImageTests.cs`, `WebPFileTests.cs`, `ImageFormatsTests.cs`, `TestImagesTests.cs`, `Images/make_images.py`.

**Interfaces:**
- Consumes: Tasks 1 to 3; `Vp8lDecoder`; `AreaScaler.Scale(SampleRow, ...)`, which asks for each row once, from the top.
- Produces:
  - `internal abstract class WebPImage : DecodedImage`, with today's `static WebPImage Read(byte[] file)`, which gives a `LosslessWebPImage`, today's class, or a `LossyWebPImage`.
  - `LossyWebPImage`, whose `AsItIs` and `Downsampled` give a JPEG, and whose `Decode` gives RGB and the mask.
  - `internal sealed class LossyRows`: the canvas's rows from the top, by ruling 3, as `void CopyPlane(int component, int row, Span<byte> samples)`, a `PlaneRow` at full range, and as `void CopyRgb(int row, Span<byte> samples)`. One of the two is used in each run.
  - `internal static class VideoColours`: ruling 4, with `byte Luma(byte sample)`, `byte Chroma(byte sample)` and `(byte Red, byte Green, byte Blue) Rgb(int luma, int blue, int red)`, the chroma in sixteenths.
  - `internal sealed class WebPAlpha(ReadOnlyMemory<byte> chunk, int width, int height)`, with `void ReadRow(Span<byte> alphas)`.

**The test images,** by `make_images.py`, the same from Pillow 13.0.0 and 12.1.1:

| File | What it is | SHA-256 |
| --- | --- | --- |
| `texture-lossy.webp` | The 61 by 47 texture at quality 80, 980 bytes | `6c661adddd2e3bc69190f672688281156025f7a67c653cabdc32f8e5d4137309` |
| `texture-lossy-alpha.webp` | The same, its alpha growing across it, 1,028 bytes | `6f791b5a5644fdb513c0fb28d5f77e8f1052a246dfe0b00d4ada400b54b883cf` |
| `landscape-lossy.webp` | The 480 by 360 landscape at quality 80, 13,956 bytes | `e1cbea3592ae823d81e9a1f0fe59a57aecc66b8145e0e3667b3a6202add2de5c` |

- [ ] **Step 1: the images.** Add `scratchpad/p252/add.py`'s lines to `make_images.py`, run it in a copy of the folder, copy the three files, and pin them in `TestImagesTests`. Expected: every other file there keeps its SHA-256.
- [ ] **Step 2: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `WebPAlphaTests.EachFilterMatchesTheWrittenAlphas` | Each filter, raw and compressed, on 23 by 17 pixels, against the written alphas and Pillow's; the preprocessing and reserved bits set; data left over |
  | `WebPAlphaTests.EachDamageHasItsMessage` | Compressions 2 and 3; an alpha that is a byte short, raw and compressed |
  | `LossyWebPImageTests.EachFileMatchesPillow` | The three images, written sizes of 1 by 1, 1 by 40 and 33 by 17, and a compressed and a raw alpha. `Decode`: within 2 of Pillow's RGB and 0.5 on average, and the mask the same. The JPEG that `AsItIs` gives, read by Pillow: within 32 and 4 on average |
  | `TheColoursAreRec601s` | `VideoColours`: black 16, white 235, both ends of the range, and the six primaries of Rec. 601, by hand |
  | `ItIsWrittenAsAJpeg` | `/DCTDecode`, `/DeviceRGB` at 8 bits, and 4:2:0 in its frame header; quality 90's tables; a profile's `/ICCBased`; an `/SMask` at 8 bits, without loss, only with transparency in use |
  | `TheFirstFrameIsPlacedOnItsCanvas` | A frame of 13 by 7 at (4, 6) on 21 by 15: alpha 0 around it; inside, the JPEG is as near as the frame's own is, within 2 on its outermost pixels |
  | `TransparentEdgesStayClean` | A light shape, with bright colours under alpha 0 around it: over white, as it is and scaled to half, no pixel is darker than the shape by more than 32 |
  | `ItIsScaledToAJpeg` | `Downsampled` to half at quality 85: a JPEG at 4:2:0 of that size, within 4 on average of Pillow's `BOX` reduction, and the mask within 1 |
  | `ASideOver65535IsWrittenWithoutLoss` | A canvas of 65,536 by 16 is RGB; 65,535 by 16 is a JPEG. Scaled, by the new size |
  | `ExifTurnsAndSizesIt` | Orientation 6 at 300 pixels per inch, with Display P3 |
  | `TheLimitIsWorkedOutFromTheHeader` | 16,383 by 5,461 with little data ends early; by 5,462 is over the limit, and so is by 5,461 with an `ALPH`. Refusing allocates under 1 MiB |
  | `ScalingKeepsToTheLimit` | Ruling 6's bytes, at the size where they pass 256 MiB: the problem that DS-06 words |
  | `ItCopiesWhatItNeeds` | Every byte of the caller's array is set to 0 after `Read`: the same JPEG |
  | `ImageFormatsTests.ImageTakesEachFormat` | A lossy WebP with alpha, with each `ImageFit`: `pdfimages -list` gives `rgb`, 8 bits, `jpeg`, and its soft mask |

- [ ] **Step 3: run.** Expected: with stubs, every new or changed test fails.
- [ ] **Step 4: build** rulings 2 to 8.
- [ ] **Step 5: the texts.** The docs of `Image` and `Register`, and the package's description, no longer say that a lossy WebP is refused. They say that it is written as a JPEG of quality 90.
- [ ] **Step 6: run** the classes above, with both versions of Pillow; `PublicApiTests`, `PackageTests` and `AddOnAssemblyTests`; then the suite and the gates. Expected: all pass, and every file matches. **Mutants:** the video range not widened, and the nearest chroma in place of the interpolated one, each fail `EachFileMatchesPillow`; black around the frame, `TheFirstFrameIsPlacedOnItsCanvas` fails; a mask for an opaque `ALPH`, `ItIsWrittenAsAJpeg` fails; the mask left out of the limit, `TheLimitIsWorkedOutFromTheHeader` fails.
- [ ] **Step 7: commit** `#252 let Image take lossy WebP files`.

### Task 5: `ExactPixels`

**Files:**
- Modify: `src/Maviray.Pdf.Images/ImageFormats.cs`, `PublicApi.txt`, `LossyWebPImage.cs`; `src/Maviray.Pdf/Imaging/RasterImage.cs`, `Fluent/SettingsBuilder.cs`, `Fluent/Document.cs`, `Writer/PdfWriterOptions.cs`, `Writer/ImageResources.cs`, `Writer/PdfDocumentWriter.cs`.
- Create: `tests/Maviray.Pdf.Tests/Fluent/ExactPixelsTests.cs`.

**Interfaces:**
- Produces:
  - `public static SettingsBuilder ImageFormats.ExactPixels(this SettingsBuilder settings, bool value = true)`.
  - In the core, internal: `SettingsBuilder.UsesExactPixels`, `PdfWriterOptions.ExactPixels`, a third parameter `bool exactPixels = false` of `ImageResources`, and `virtual RasterImage RasterImage.WithExactPixels`: the image itself, unless it would be compressed again as a JPEG.

- [ ] **Step 1: the failing tests,** in `ExactPixelsTests`.

  | Test | It checks |
  | --- | --- |
  | `ALossyWebPIsWrittenWithoutLoss` | RGB at 8 bits, Flate-compressed, equal to `Decode`, with its mask and its profile; without the setting, and with `ExactPixels(false)` after it, the JPEG |
  | `ItIsScaledWithoutLoss` | With `DownsampleImages(150, quality: 40)`: RGB of the scaled size, equal to a PNG's of the same pixels |
  | `NothingElseChanges` | A document with a JPEG, a PNG, a GIF, a BMP and a lossless WebP: the same bytes with the setting and without, as it is and with `DownsampleImages` |
  | `TheSettingIsTheDocuments` | One file, one document with the setting and then one without |
  | `ItNeedsSettings` | `ArgumentNullException` for null, and the same builder returned |
  | `ItIsAllowedInPdfA` | PDF/A-2b with the lossy WebP, both ways: veraPDF passes |

- [ ] **Step 2: run.** Expected: with a stub, the first two, the fourth and the null check fail.
- [ ] **Step 3: build** IF-04 and ruling 11.
- [ ] **Step 4: run** the class, `PublicApiTests`, `PackageTests`, the suite and the gates. Expected: all pass, and every file matches. **Mutants:** the setting left out of scaling, `ItIsScaledWithoutLoss` fails; a second call ignored, `ALossyWebPIsWrittenWithoutLoss` fails.
- [ ] **Step 5: commit** `#252 write a lossy WebP's exact pixels when asked`.

### Task 6: Damage, time and the fuzz target

**Files:**
- Modify: `tests/Maviray.Pdf.Tests/Imaging/DamagedWebPTests.cs`, `DamageCheck.cs`, `WebPTimingTests.cs`; `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`; `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs`, `FuzzCorpusTests.cs`; `docs/qa/guides/fuzzing.md`.
- Create: seeds in `tests/Maviray.Pdf.Tests/Fuzz/Corpus/webp/`.

- [ ] **Step 1: the tests.**

  | Test | It checks |
  | --- | --- |
  | `DamagedWebPTests` | Four more files under 400 bytes: `lossy, segments, partitions`; `lossy, subblocks, simple filter`; `lossy, raw alpha`; `lossy frame, compressed alpha`, the frame inside its canvas. Every truncation, of the data in whole chunks too, and every byte set to 0x00, 0x7F, 0x80 and 0xFF. `DamageCheck` writes each one that reads as it is, scaled, and both with `ExactPixels` (RG-02) |
  | `WebPTimingTests.TheLargestLossyImageIsWritten` | 16,383 by 5,461 of mixed modes and coefficients: read in 10 seconds, and written as a JPEG in 30, allocating under 400 MiB. In `TimingCollection`, Release only |
  | `FuzzTargetsTests.AHugeImageIsReadAndNotWritten` | The same size in one colour: accepted, and allocates under 5 MiB |

- [ ] **Step 2: run.** Expected: they may pass at once, since they check Tasks 1 to 5 from outside, so mutants show that they can fail: a partition's stated size taken without its check fails `DamagedWebPTests`; the coefficients held as 32-bit integers in the encoder fails `TheLargestLossyImageIsWritten`.
- [ ] **Step 3: the target** `webp` also writes a lossy image with `ExactPixels`, as it is and scaled, up to the same sizes.
- [ ] **Step 4: the seeds:** the four files, written with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`. Expected: only four files are added, each under 4 KB. The fuzzing guide names them.
- [ ] **Step 5: run** the classes, `FuzzCorpusTests`, the suite, the gates, and the solution's Release build. Expected: all pass; every file matches; no warning. `FuzzTargets.Run` also takes a few minutes of random changes to the seeds in a throwaway program: the fuzzer itself runs only in CI, since this machine's antivirus removes the harness. The times are ledgered.
- [ ] **Step 6: commit** `#252 fuzz the lossy WebP reader`.

### Task 7: The records

**Files:** Create `docs/releases/0.14.0/execution-logs/<date>-issue-252-webp-lossy.md`. Modify `docs/releases/0.14.0/README.md` and `docs/releases/0.14.0/specs/2026-12-27-p4-image-formats-design.md`.

- [ ] **Step 1: the log,** in #251's form: each task's red and green runs and mutants; the comparisons with `dwebp` and Pillow; the times and the memory; the seeds; each ruling made while building; the suite's count and the gates.
- [ ] **Step 2: the bug fix's record:** #258's row in the index gets its pull request, its merge and its CI runs. That pull request carries #257's record.
- [ ] **Step 3: the index.** A row for #252, "P4.12 WebP, lossy", says "In review", with links to this plan and its log.
- [ ] **Step 4: the spec.** A dated note under WP-03: what surrounds a smaller frame (ruling 3), and a canvas that a JPEG can't hold (ruling 5).
- [ ] **Step 5: the full suite once more,** and the gates. Expected: all pass. Then commit `#252 record lossy WebP`, with this plan.
- [ ] **Step 6: CI.** Build and Fuzz both run. Expected: Build passes, CI's Pillow 12.1.1 within the same differences; the guard is within its ceilings; every gate file keeps its hash; and Fuzz passes for its six targets.
