# P4.11 WebP, lossless: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Image` takes lossless WebP files, simple, extended and animated, once `Maviray.Pdf.Images` is registered (WP-01, WP-02).

**Architecture:**
- **The container and the pixels are read apart.** `WebPFile` walks the chunks and gives the canvas, the image's place on it, its data, the profile and Exif. `Vp8lDecoder` takes a lossless stream and the size of its image, so P4.12 can use it for a lossy file's compressed alpha, which has no header of its own.
- **A row at a time.** The decoder keeps the last pixels that a copy can reach, at most 1,048,576, and undoes the transforms on each row. So a picture of any size is checked at the call without being held.
- **`WebPImage`** derives from `DecodedImage`, as `GifImage` and `BmpImage` do, and is written and scaled by the core.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; Pillow 13.0.0 on Windows and 12.1.1 in CI as the reference decoder; qpdf and poppler's `pdfimages`; SharpFuzz and libFuzzer in CI.

**Spec:** [P4 image formats](../specs/2026-12-27-p4-image-formats-design.md): WP-01, WP-02, IF-01 to IF-03, IF-05's downsampling, RG-01, and P4.11's row under Work items.

## Global Constraints

- **A document that draws only JPEG and PNG files doesn't change by a byte** (RG-01). The eighteen gate files and the twenty with object streams keep their hashes, and the allocation guard its ceilings.
- **No `PublicApi.txt` changes.** Every new type is internal, in the namespace `Maviray.Pdf.Imaging`.
- **No package gains a dependency.**
- **Integers only,** so the samples are the same on every platform.
- **Clean-room:** RFC 9649's text only. Pillow is run only as an outside check, and no decoder's code is read.
- **The process rules hold:** one type per file, no partial types; tests first; `TreatWarningsAsErrors`; XML docs as the surrounding code has them; a test's added lines stay ASCII.
- **Tests run** through `scratchpad/p251`'s scripts, which are #250's pointed at `scratchpad/w251`: `cl.sh` for classes, `muts.sh` for mutants in copies side by side, `suite.sh` for the full suite in four parts at once with a check that no test is left out, and `gate16.sh` and `os18.sh` for the gate files. The classes that use Pillow also run with 12.1.1 before a push.
- **The baseline** on `789dd48`, in Release, was run while planning: 5,557 tests, 5,555 passed and 2 skipped on Windows; eighteen of eighteen and twenty of twenty gate files match. #256's CI ran 5,583.
- **Each task ends with one commit,** `#251 <summary>`. The records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## What was measured while planning

Throwaway scripts in `scratchpad/p251` wrote WebP files from known pixels, bit by bit, and compared what Pillow reads. Pillow 13.0.0 and 12.1.1 gave the same answers throughout.

- **Valid files:** Pillow gives the written pixels for 242 kinds out of 242, colours under an alpha of 0 included (`kinds.py`). They cover each predictor and block size, the four transforms in every order of two to four, palettes of 1 to 256 colours, colour caches of 1 to 11 bits, groups of codes, codes of up to 15 bits, every near distance, and copies of up to 4,096 pixels. A further 960 pictures of 1 to 8 pixels across use each near distance, 57 of which would reach forward there and count as 1 (`clamp.py`).
- **A prototype of the decoder** (`spk`) gives the same pixels as Pillow for all of those, for 336 files that libwebp wrote at every effort, and for all 116 different lossless files found on this machine.
- **Where Pillow differs from the rulings below,** the builder's own pixels are the reference:

  | File | Pillow | Here |
  | --- | --- | --- |
  | Alphas in the pixels, the alpha bit 0 | opaque | their alphas (ruling 4) |
  | A frame smaller than its canvas, without the alpha flag | black around it | transparent around it, as IF-02 says |
  | Predictor 14 or above | read as black | damage (ruling 7) |
  | The last chunk without its padding byte | refuses | read (ruling 1) |
  | An `ICCP` after the image | used | ignored, with the diagnostic (ruling 3) |
  | `ALPH` beside `VP8L`, a second image, a longer `VP8X`, reserved bits set | refuses | read, as RFC 9649 lets a reader (rulings 1 and 2) |

- **Time:** the slowest file found at the limit, 89 megapixels in 46 bytes, takes 0.8 s to read. Instrumented for the fuzzer, the slowest takes 1.7 s. A 12-megapixel photo, a file of 25 MB, takes 0.4 s.
- **Memory:** reading takes 4 to 39 MiB at the limit. The exception is a file made for it: 65,536 groups of codes in 6.1 MB took 307 MiB (`grp.py`).

## Rulings made while planning

Where a ruling could reasonably have gone the other way, it says what it costs if it is wrong.

1. **The chunks.**
   - **`RIFF`'s size bounds the file.** Bytes after it are ignored. A size past the end of the file is damage.
   - **The first chunk** is `VP8X`, `VP8 ` or `VP8L`; any other is damage.
   - **Simple and extended files are walked alike.** A chunk counts whether its flag in `VP8X` is set or not. Only the animation flag decides anything: with it, the image is in the first `ANMF`; without it, it is the first `VP8 ` or `VP8L`.
   - **`ALPH`** belongs to a lossy image, so P4.12 reads it.
   - **Skipped:** `ANIM`, `XMP `, `ALPH` beside `VP8L`, a second image, an `ANMF` without the flag, and unknown chunks.
   - **The last chunk** of the file or of a frame may lack its padding byte. *Noted 2026-12-28, after the review:* so it may where `RIFF`'s size, and the last frame's, still count that byte, and run one byte past the file.

   *If wrong:* a file with a broken flag shows a profile or a rotation that a browser doesn't.
2. **The canvas** is the size in `VP8X`, or the image's without one. A still image must have its canvas's size. A `VP8X` of more than 10 bytes is read by its first 10.
3. **The profile** is the first `ICCP`, checked as RGB. One after the image is ignored: `its ICCP chunk comes after its image`. A second one gives `it has a second ICCP chunk`, and the first stays, as a PNG has it. **Exif** is the first `EXIF`, anywhere, with or without the `Exif` prefix.

   *If wrong:* a file whose writer put the profile last is drawn in sRGB, and the diagnostic says so.
4. **The pixels decide on transparency,** not the alpha bit, which RFC 9649 calls a hint that shouldn't affect decoding, nor `VP8X`'s alpha flag. A mask is written when an alpha isn't 255 or the image doesn't cover its canvas.

   *If wrong:* a file whose writer left unused alphas at 0 and the bit at 0 is invisible here and opaque in a browser. None of this machine's files is like that, and libwebp doesn't write one.
5. **The limit** is worked out from the headers, before anything is allocated: 3 bytes for each pixel of the canvas, and 1 more where the alpha bit is set or the image doesn't cover its canvas. Transparency found without the bit is checked against it after reading.
6. **An animation's first frame.** Its offsets are stored halved. The size stated for the frame, and its image, must each lie in the canvas. Where the two sizes differ, the image's counts, as Pillow draws it. The later frames' contents aren't read, but the chunks are walked to the end of the file, and a broken one is damage (IF-02).

   *If wrong:* an animation cut off by a stopped download is refused, where a GIF's is drawn. The spec decides that.
7. **What counts as damage,** after `The WebP is damaged: ` and before a full stop:

   | What is wrong | Problem |
   | --- | --- |
   | A chunk, `RIFF` too, that runs past the end of what holds it, or fewer than 8 bytes in place of one | `its chunk at byte {n} is cut short` |
   | `RIFF` under 4 bytes, `VP8X` under 10, `ANMF` under 16 | `its {RIFF, VP8X or ANMF} chunk has {n} bytes, fewer than {4, 10 or 16}` |
   | The first chunk | `its first chunk isn't VP8X, VP8 or VP8L` |
   | No image, or an animation without a frame; a first frame without an image | `it has no image` ; `its first frame has no image` |
   | A still image of another size than its canvas | `its image is {w} by {h} pixels, on a canvas of {w} by {h}` |
   | A frame or its image outside the canvas | `its first frame, {w} by {h} pixels at ({x}, {y}), leaves its canvas of {w} by {h}` |
   | The lossless data's first byte | `its image data starts with 0x{b:X2}, not 0x2F` |
   | Data that ends early, in the header too | `its image data ends before its last pixel` |
   | A transform given twice | `it has two {predictor, colour, green or palette} transforms` |
   | A predictor over 13 | `its predictor {n} isn't one of 0 to 13` |
   | The colour cache | `its colour cache has {n} bits, not 1 to 11` |
   | A simple code's symbol past its alphabet | `one of its prefix codes has symbol {n} of {count}` |
   | Code lengths past the alphabet | `one of its prefix codes has more lengths than its {count} symbols` |
   | An empty, incomplete or over-full code | `one of its prefix codes isn't complete` |
   | A copy from before the image, or past its end | `it copies {length} pixels from {distance} back at pixel {n} of {count}` |

   And refused with `NotSupportedException`: `The WebP holds lossy image data, which the library doesn't read.`, until P4.12, with no release between; and `The WebP has version {n} of the lossless format, which the library doesn't read.`
8. **What isn't damage in the lossless data:**
   - **An index past the colour table** is transparent black, as RFC 9649 says. IF-02 calls such an index damage for the formats that don't define it.
   - **A code with one symbol** takes no bits, whatever length it states, and a simple code may name its symbol twice.
   - **Data after the last pixel** is ignored.
9. **Memory.** The code tables are the one part that a file can make large beside its pixels. They are packed so that the file of 65,536 groups takes under 256 MiB, what one decoded image may take.

   *If wrong:* larger crafted files take more, in proportion to their own size.

   *Noted 2026-12-28, while building:* one of 15.7 MB took 586 MiB. Codes that take over 256 MiB are now refused: the [log](../execution-logs/2026-12-28-issue-251-webp-lossless.md) says how, under Task 2.
10. **The near distances are worked out,** not copied: the 120 pairs sorted by their distance, then by how far they are to the side, then with the ones to the left of the pixel first. One that would reach forward in a narrow picture is 1. All 120 were checked against Pillow. **The order of the code length codes** is copied from RFC 9649, so `THIRD-PARTY-NOTICES.md` names it, as the spec's constraints ask.
11. **The fuzzing's sizes** are P4.10's: every file is read, one of up to 16,777,216 pixels is written as it is, and one of up to 4,194,304 also scaled down. Seeds stay under 4 KB.

## Review Focus

1. **A logo with transparent surroundings, scaled down:** its edges don't darken from the colours hidden under alpha 0 (Task 3: `ItScalesAsAPngDoes`, with such colours).
2. **An animated sticker whose first frame is smaller than its canvas:** transparent around it, not black, whatever its flags say (Task 3: `TheFirstFrameIsPlacedOnItsCanvas`).
3. **A file with bytes after its end, or without its last padding byte,** as some servers and tools leave it: read (Task 1: `WhatFollowsTheFileIsIgnored`).
4. **A lossy WebP, the most common kind, before P4.12:** refused by name, not as damaged (Task 1: `EachRefusalNamesItsKind`).
5. **A tiny file that says it is huge:** read or refused in a moment, with a few MiB (Task 3: `AHugeHeaderAllocatesLittle`; Task 4: `WebPTimingTests`).

---

### Task 1: The container

**Files:**
- Create: `src/Maviray.Pdf.Images/WebPFile.cs`, `Vp8lHeader.cs`; `tests/Maviray.Pdf.Tests/Imaging/TestWebP.cs`, `WebPFileTests.cs`.
- Modify: `src/Maviray.Pdf/Imaging/ExifReader.cs`; `tests/Maviray.Pdf.Tests/Imaging/ExifReaderTests.cs`.

**Interfaces:**
- Consumes: `IccProfile.Check(byte[] bytes, int components, out string? problem)`, `ExifData`.
- Produces:
  - `ExifReader.ReadTiff(ReadOnlySpan<byte> tiff)`: an `ExifData`, from the TIFF structure without its prefix. `Read` calls it, and doesn't change otherwise.
  - `internal readonly record struct Vp8lHeader(int Width, int Height, bool HasAlpha)`, with `const int Length = 5` and `static Vp8lHeader Read(ReadOnlySpan<byte> data)`.
  - `internal sealed record WebPFile(int Width, int Height, int X, int Y, Vp8lHeader Image, ReadOnlyMemory<byte> Data, IccProfile? Profile, string? IgnoredProfileReason, ExifData Exif)`: the canvas, the image's place on it, and its lossless stream after the header, copied. With `static WebPFile Read(byte[] file)`, for a file that starts with WebP's signature, and `static InvalidDataException Damaged(string problem)`.
  - `internal static class TestWebP`, with `byte[] File(params byte[][] chunks)`, `byte[] Chunk(string id, params byte[] data)`, `byte[] Extended(int width, int height, byte flags = 0)`, `byte[] Frame(int x, int y, int width, int height, params byte[][] chunks)`, and `byte[] Header(int width, int height, bool alpha = false, int version = 0)`, the five bytes of `Vp8lHeader`. The tests of this task put a header and any bytes in `VP8L`.

- [ ] **Step 1: the failing tests,** in `WebPFileTests`, with an image of 13 by 7.

  | Test | It checks |
  | --- | --- |
  | `ASimpleFileIsRead` | Its size, its data, at (0, 0); 96 pixels per inch, orientation 1, no profile |
  | `AnExtendedFileIsRead` | `VP8X`, `ICCP`, an unknown chunk, `VP8L`, `EXIF` and `XMP `, with every flag set and with none: the same result |
  | `TheFirstFrameIsFound` | A canvas of 20 by 15 and frames at (4, 6) and (0, 0), with and without `ANIM`: 20 by 15, the first's data, at (4, 6). A stated size of 12 by 8: the same |
  | `ExifIsReadWithAndWithoutItsPrefix` | Orientation 6 at 300 pixels per inch, before and after the image; the first of two; a damaged block gives none of both |
  | `TheProfileIsTheFirstBeforeTheImage` | Display P3 before the image: used; after it, a second one, and a damaged one: ruling 3's reasons, and `IccProfile.Check`'s |
  | `WhatFollowsTheFileIsIgnored` | Bytes after `RIFF`'s end; an odd last chunk without its padding byte, in the file and in a frame |
  | `EachDamageHasItsMessage` | Ruling 7's rows down to the lossless data's first byte, and data under 5 bytes |
  | `EachRefusalNamesItsKind` | `VP8 ` in a simple file, in an extended one with `ALPH`, and in a frame; version 1 |
  | `ExifReaderTests.TheTiffStructureIsReadAlone` | `ReadTiff` of each block after its prefix equals `Read` of the block |

- [ ] **Step 2: run.** Expected: with stubs, every new test fails, and the old ones of `ExifReaderTests` pass.
- [ ] **Step 3: build** rulings 1 to 3, 6 and 7.
- [ ] **Step 4: run** `WebPFileTests` and `ExifReaderTests`. Expected: all pass. **Mutants:** the offsets not doubled, `TheFirstFrameIsFound` fails; the walk stopped at the image, `AnExtendedFileIsRead` and `EachDamageHasItsMessage` fail; `VP8X`'s Exif flag obeyed, `AnExtendedFileIsRead` fails; the padding byte required, `WhatFollowsTheFileIsIgnored` fails.
- [ ] **Step 5: commit** `#251 read a WebP's chunks`.

### Task 2: The lossless decoder

**Files:**
- Create in `src/Maviray.Pdf.Images/`: `Vp8lDecoder.cs`, `Vp8lBitReader.cs`, `Vp8lCode.cs`, `Vp8lCodeGroup.cs`, `Vp8lPixels.cs`, `Vp8lTransform.cs`, `Vp8lPredictorTransform.cs`, `Vp8lColourTransform.cs`, `Vp8lGreenTransform.cs`, `Vp8lPaletteTransform.cs`.
- Create in `tests/Maviray.Pdf.Tests/Imaging/`: `TestBitWriter.cs`, `TestVp8lWriter.cs`, `Vp8lDecoderTests.cs`.
- Modify: `THIRD-PARTY-NOTICES.md` (RFC 9649, with the Revised BSD licence of the IETF Trust's legal provisions, section 4.e).

**Interfaces:**
- Consumes: `WebPFile.Damaged`, `Vp8lHeader`, `TestWebP`, `Pillow.ReadRgba`.
- Produces:
  - `internal sealed class Vp8lDecoder(ReadOnlyMemory<byte> data, int width, int height)`: a lossless stream without its header. Its constructor reads the transforms and the codes, and `void ReadRow(Span<uint> row)` gives the next row from the top, as ARGB with alpha in the highest byte.
  - `internal sealed class Vp8lPixels`: an entropy-coded image, read a row at a time in the same way; a transform's sub-image, the colour table and the groups' image are read with it too.
  - `internal sealed class TestBitWriter`, with `Put(uint value, int count)`, `PutSimpleCode(params int[] symbols)`, `PutCode(byte[] lengths)` and `byte[] ToArray()`.
  - `TestVp8lWriter(int width, int height, params uint[] argb)`, with the fluent setters `Predict(int bits, Func<int, int, int> mode)`, `Colour(int bits, Func<int, int, uint> element)`, `Green()` and `Palette(params uint[] colours)`, written in the order of the calls; `Cache(int bits)`, `Groups(int bits, Func<int, int, int> group)`, `Copies(Func<int, (int Length, int DistanceCode)?> at)`, `SkewedCodes()`, `NormalCodes()`, `AlphaBit(bool)`; and `byte[] Build()`, a `VP8L` chunk's data. It is `scratchpad/p251/vp8l.py`, in C#.

- [ ] **Step 1: the failing tests,** in `Vp8lDecoderTests`. Every comparison is exact, colours under alpha 0 included.

  | Test | It checks |
  | --- | --- |
  | `EachKindMatchesPillow` | About 30 kinds, each against the written pixels and against Pillow: no transform, opaque and with alpha; palettes of 1, 2, 3, 4, 5, 16, 17 and 256 colours; every predictor in one picture, in blocks of 4, 8 and 512 pixels; the colour and the green transform; four orders of all four transforms; caches of 1, 6 and 11 bits, and one with copies; groups, and group numbers with gaps; skewed codes; no simple codes; copies of 4,096; pictures of 1 by 1, 1 by 9 and 9 by 1 |
  | `EachPredictorIsRight` | Each of the 14 alone, on 23 by 19 pixels of noise with alpha |
  | `EachOrderOfTransformsIsRight` | All 60 orders of two to four |
  | `EachDistanceIsRight` | Distance codes 1 to 120, 121, 122, 125, 140 and 200 on 17 by 11 pixels; 1 to 120 on pictures of 1 and 3 pixels across, where some would reach forward; and the farthest, 1,048,456 back, on 1,024 by 1,030 |
  | `EachCodeIsReadAsTheRfcSays` | By hand, on 3 by 2 pixels: ruling 8's codes; a repeat of the previous length before any is 8; one after zeros takes the last that wasn't 0; a limit on the lengths counts the codes read, not the lengths; distance code 121 is 1 |
  | `AnIndexPastThePaletteIsTransparentBlack` | Index 3 of 3 colours, bundled, and 200 of 17 |
  | `DataAfterTheLastPixelIsIgnored` | Nine bytes of 0xFF |
  | `EachDamageHasItsMessage` | Ruling 7's rows from data that ends early on; for the ends, 23 by 19 pixels cut by 1, 2, 3 and 8 bytes |

- [ ] **Step 2: run.** Expected: with stubs, every test fails.
- [ ] **Step 3: build** the stream, by rulings 7 to 10:
  - **Copies** come from a ring of pixels, the smallest power of two that holds the picture, up to 1,048,576. What is left of a copy at a row's end goes on in the next row.
  - **The colour cache** takes in the pixels since its last use when a cache code is read, and at each row's end.
  - **A code** is a table of 8 bits, and is read bit by bit above that. A group whose four colour codes have one symbol each fills its run without reading.
  - **Transforms** are undone from the last one read to the first, each at its own width, since a palette of up to 16 colours makes the rows before it shorter.
- [ ] **Step 4: run** `Vp8lDecoderTests`, with both versions of Pillow. Expected: all pass. **Mutants:** the pixels of a copy left out of the cache, and the rightmost pixel's upper right neighbour taken as 0, each fail `EachKindMatchesPillow`; near distances with left and right exchanged, one under 1 not made 1, and a ring of half the size, each fail `EachDistanceIsRight`; transforms undone in the order read, `EachOrderOfTransformsIsRight` fails; the limit counted in lengths, `EachCodeIsReadAsTheRfcSays` fails.
- [ ] **Step 5: the real files again.** A throwaway program runs the built decoder over the planning's 336 libwebp files and this machine's 116. Expected: every one equals Pillow's pixels. None of them is committed.
- [ ] **Step 6: commit** `#251 decode lossless WebP data`.

### Task 3: `Image` takes a lossless WebP

**Files:**
- Create: `src/Maviray.Pdf.Images/WebPImage.cs`; `tests/Maviray.Pdf.Tests/Imaging/WebPImageTests.cs`; `tests/Maviray.Pdf.Tests/Imaging/Images/texture-lossless.webp`, `texture-lossless-alpha.webp`, `texture-lossless-palette.webp`, `texture-lossless-frames.webp`.
- Modify: `src/Maviray.Pdf.Images/ImageFormats.cs`, `Maviray.Pdf.Images.csproj` (description and tags); `src/Maviray.Pdf/Fluent/ContainerExtensions.cs` (the docs of both `Image` calls); `tests/Maviray.Pdf.Tests/Imaging/Images/make_images.py`, `Imaging/TestImagesTests.cs`, `Imaging/ImageFormatsTests.cs`, `Imaging/RasterImageTests.cs`.

**Interfaces:**
- Consumes: `WebPFile`, `Vp8lDecoder`, `DecodedImage`, `ImageFormat.WebP`.
- Produces: `internal sealed class WebPImage : DecodedImage`, with `static WebPImage Read(byte[] file)`. Its layout is 3 channels of 8 bits, with a mask of 0 or 8 bits. `ImageFormats.Register` sets it as WebP's reader.

**The test images,** by `make_images.py` with Pillow 13.0.0, all of the 61 by 47 texture:

| File | What it is | SHA-256 |
| --- | --- | --- |
| `texture-lossless.webp` | True colour, 6,230 bytes | `1febe96fb601dc05efcd965fb6402c2d9c85a05c62ec1a7f9349f0c5bb4e918d` |
| `texture-lossless-alpha.webp` | The same, its alpha growing across it | `56f2782fa427f4fd23ddf824f9afc0e5e598a7ace77c593d576e09924d3a179d` |
| `texture-lossless-palette.webp` | 4 colours, 334 bytes | `a212a6acf7a242a1ffc80c11a80f8ffdc91b84f0660c2d2199c87a2a89068eeb` |
| `texture-lossless-frames.webp` | Two frames, the first as `-alpha` | `03c0bd3463c8dfc5912a095d9cc616fa68c5235841f4ab703b72fda9f766e9a6` |

- [ ] **Step 1: the images.** Add `scratchpad/p251/add.py`'s lines to `make_images.py`, run it in a copy of the folder, copy the four files, and pin them in `TestImagesTests`. Expected: the 38 files there keep their SHA-256, and the four have the table's.
- [ ] **Step 2: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `WebPImageTests.EachFileMatchesPillow` | The four files; the builder's, extended with alpha; and a first frame of 13 by 7 at (4, 6) on 20 by 15, with the alpha flag |
  | `TheFirstFrameIsPlacedOnItsCanvas` | The same frame without the alpha flag, opaque: its pixels there, black at alpha 0 around it |
  | `OnlyTransparencyInUseMakesAMask` | The alpha bit set, every alpha 255: no mask, `HasSoftMask` false. The bit not set, one alpha of 254: a mask |
  | `ExifTurnsAndSizesIt` | Orientation 6 at 300 pixels per inch: the size on the page is that of a JPEG with the same Exif and pixels |
  | `TheLimitIsWorkedOutFromTheHeader` | 16,384 by 5,461 with little data: it ends early. By 5,462: 268,468,224 bytes, over the limit. By 5,461 with the alpha bit: 357,892,096, over it. The same without the bit, whole, and of one half-transparent colour: refused after reading |
  | `AHugeHeaderAllocatesLittle` | The first of these allocates under 5 MiB on its thread, the next two under 1 MiB |
  | `ItIsWrittenAsRgb` | `/DeviceRGB` at 8 bits; an `/SMask` of 8 bits only with transparency; a profile's `/ICCBased` |
  | `ItScalesAsAPngDoes` | RGB, and RGB with alpha and bright colours under alpha 0: `Downsampled` to half gives the bytes of a PNG of the same pixels |
  | `ItCopiesWhatItNeeds` | Every byte of the caller's array is set to 0 after `Read`: `Decode` gives the same samples |
  | `ImageFormatsTests.ImageTakesEachFormat` | A WebP beside the GIF and the BMP, with each `ImageFit`: `pdfimages -list` gives its size, `rgb`, 8 bits, `image` as its encoding, and its soft mask |
  | `ImageFormatsTests.RegisteringTwiceOrTogetherIsHarmless` | The WebP is read too |
  | `RasterImageTests.ItKnowsTheFormatBySignature` | `WebPImage` for a WebP; for an unknown file `The image isn't a JPEG, PNG, WebP, GIF or BMP file.` |

- [ ] **Step 3: run.** Expected: with stubs, every new or changed test fails.
- [ ] **Step 4: build** rulings 4 and 5. `Read` decodes every row to find damage and transparency, and keeps none; `Decode` decodes again. A transparent pixel keeps its colour, as in a PNG.
- [ ] **Step 5: the texts.** The docs of `Image` and `Register`, and the package's description and tags, name WebP: a lossless one is read, with an animation's first frame. The docs of `Image` count a WebP among what is refused over 256 MiB, and say that a lossy one is refused. P4.12 takes that sentence out.
- [ ] **Step 6: run** the classes above, `PublicApiTests`, `PackageTests` and `AddOnAssemblyTests`, then the suite and the gates. Expected: all pass, and every file matches. **Mutants:** the alpha bit obeyed, `OnlyTransparencyInUseMakesAMask` fails; the mask left out of the limit, `TheLimitIsWorkedOutFromTheHeader` fails; red and blue exchanged, `EachFileMatchesPillow` fails; `Register` without WebP, `ImageTakesEachFormat` fails.
- [ ] **Step 7: commit** `#251 let Image take lossless WebP files`.

### Task 4: Damage, time and the fuzz target

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Imaging/DamagedWebPTests.cs`, `WebPTimingTests.cs`; seeds in `tests/Maviray.Pdf.Tests/Fuzz/Corpus/webp/`.
- Modify: `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`; `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs`, `FuzzCorpusTests.cs`; `.github/workflows/fuzz.yml` (the comment and the matrix); `docs/qa/guides/fuzzing.md`.

- [ ] **Step 1: the tests.**

  | Test | It checks |
  | --- | --- |
  | `DamagedWebPTests` | Five files under 400 bytes: `plain`; `predictor, colour, green, cache`; `palette, groups, copies`; `extended, alpha, Exif`; `two frames`, the first inside its canvas. By `DamageCheck`, as a GIF's: every truncation, and every byte set to 0x00, 0x7F, 0x80 and 0xFF |
  | `WebPTimingTests.AnImageAtTheLimitReadsInTenSeconds` | 16,384 by 5,461 of one symbol: with cache codes only, and with all four transforms, predictor 13 throughout. In `TimingCollection`, Release only |
  | `WebPTimingTests.ManyGroupsOfCodesStayUnderTheLimit` | 1,024 by 1,024 pixels in 65,536 groups, each code of 16 symbols and up to 15 bits: it reads, and allocates under 256 MiB |
  | `FuzzTargetsTests.EachTargetAcceptsItsKind` and `EachTargetRefusesTheStartOfAFile` | The name `webp`, after `png` |
  | `FuzzTargetsTests.AHugeImageIsReadAndNotWritten` | The WebP of 16,384 by 5,461 of one colour is accepted, and allocates under 5 MiB |

- [ ] **Step 2: run.** Expected: the fuzz tests fail, for the unknown target. The others may pass at once, since they check Tasks 1 to 3 from outside, so mutants show that they can fail: a chunk's length taken without its check, and a run of code lengths without its check against the alphabet, each fail `DamagedWebPTests`; a table of 9 bits in place of 8, `ManyGroupsOfCodesStayUnderTheLimit` fails.
- [ ] **Step 3: the target.** `webp` registers the package and goes the way of `gif` and `bmp`, by ruling 11.
- [ ] **Step 4: the workflow:** `webp` in the matrix and the comment. The package's paths and DLL are there already. Expected: `actionlint` finds what it finds on `develop`, and nothing more.
- [ ] **Step 5: the seeds:** the damage tests' five files as `seed-<kind>`, and `texture-lossless-palette.webp`, written with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`. Expected: only six files are added, each under 4 KB.
- [ ] **Step 6: the fuzzing guide:** the target, the seeds and the date of its status.
- [ ] **Step 7: run** the classes, `FuzzCorpusTests`, the suite, the gates, and the solution's Release build. Expected: all pass; every file matches; no warning. The times and the memory at the limit are ledgered. `FuzzTargets.Run` also takes a few minutes of random changes to the seeds in a throwaway program: the fuzzer itself runs only in CI, since this machine's antivirus removes the harness.
- [ ] **Step 8: commit** `#251 fuzz the WebP reader`.

### Task 5: The records

**Files:** Create `docs/releases/0.14.0/execution-logs/<date>-issue-251-webp-lossless.md`. Modify `docs/releases/0.14.0/README.md`, `docs/releases/0.14.0/specs/2026-12-27-p4-image-formats-design.md`, and `docs/releases/0.14.0/execution-logs/2026-12-27-issue-250-images-package.md` (its CI table only).

- [ ] **Step 1: the log,** in #250's form: each task's red and green runs and mutants; what differs from Pillow, and why; the times and the memory; the seeds; each ruling made while building; the suite's count and the gates.
- [ ] **Step 2: #256's record,** from `scratchpad/p256-ci-record.md`: the two runs on `a076dcd` in #250's log, and #250's row in the index, merged as `789dd48`. The root README still has to list the package, on the release branch.
- [ ] **Step 3: the index.** A row for #251, "P4.11 WebP, lossless", says "In review", with links to this plan and its log.
- [ ] **Step 4: the spec.** A dated note under WP-02: an index past the colour table is transparent black, as RFC 9649 says, and not the damage of IF-02.
- [ ] **Step 5: the full suite once more,** and the gates. Expected: all pass. Then commit `#251 record lossless WebP`, with this plan.
- [ ] **Step 6: CI.** The pull request changes `src`, the harness, the corpus and the workflow, so Build and Fuzz both run. Expected: Build passes, CI's Pillow 12.1.1 agreeing on every kind; the guard is within its ceilings; every gate file keeps its hash; and Fuzz passes for its six targets.
