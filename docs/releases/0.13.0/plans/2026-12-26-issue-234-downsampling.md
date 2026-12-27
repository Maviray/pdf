# P4.8 Downsampling: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `SettingsBuilder.DownsampleImages(resolution, quality)`, under which each image drawn at more than 1.5 times the resolution is written once, scaled down to the largest size its draws need (NA-01, DS-01 to DS-07).

**Architecture:**
- **The canvas** hands the images' writer the size in points that each of an image's stored axes covers on the page. With the setting on, the writer keeps the largest size in pixels each file needs, and writes the images when the document closes.
- **`AreaScaler`** averages rows in 64-bit integers without rounding on the way, so its result is the exact average, rounded once. `JpegSamples` and a new `PngSamples` give it their rows.
- **Each format makes its own streams,** as its file is or scaled, and the writer keeps the shorter.
- **A reason** why an image can't be scaled goes back to the `DiagnosticSink`, which kept the place of the image's first draw.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, veraPDF and poppler's `pdfimages` as outside readers.

**Spec:** [P4 image downsampling](../specs/2026-12-24-p4-image-downsampling-design.md): NA-01, DS-01 to DS-07, RG-01, and P4.8's row under Work items.

## Global Constraints

- **A document without the setting is written as before, byte for byte** (RG-01), and runs no pass it didn't run. The sixteen gate files and the eighteen with object streams keep their hashes, and the allocation guard its ceilings.
- **`PublicApi.txt` gains two lines:** `  Maviray.Pdf.SettingsBuilder DownsampleImages(double resolution, int quality = 85)` and `  ImageNotDownsampled = 5`. Every other new type and member is internal. `ICanvas` and `Element` don't change.
- **The same bytes on every platform:** samples are averaged in integers. The one floating-point step, a size on the page times the resolution, is rounded by D-03's rule: 15 significant digits, then four decimals, a half away from zero.
- **The process rules hold:** one type per file, no partial types; tests first; `TreatWarningsAsErrors`; XML docs on every public member, and on others as the surrounding code has them; a test's added lines stay ASCII.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w234` and `LOGDIR` to `scratchpad/p234`, by the scripts of `scratchpad/p234` (`cl.sh`, `muts.sh`, `suite.sh`, `gate16.sh`, `os18.sh`). `suite.sh` runs the full suite in four parts side by side, and checks that no test is left out.
- **The baseline** on `443d31a`, in Release, is expected to be 5,066 tests, 5,064 passed and 2 skipped on Windows, as #241's CI ran 5,092. Task 1 runs it first.
- **Each task ends with one commit,** `#234 <summary>`. The records are the last commit.
- **Mutants** run in copies of the worktree, side by side.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## What was measured while planning

A throwaway prototype (`scratchpad/p234/proto`) of ruling 1's scaler, on this machine, in Release:

- **It is exact:** 68,730 samples of 300 random images, grey and RGB, 8 and 16 bits, with and without alpha, equal the average in rational numbers.
- **A photo of 4,000 by 3,000** scaled to 473 by 355, 8 cm at 150 pixels per inch:

  | JPEG | Bytes | Scaled | Decode, scale and encode |
  | --- | --- | --- | --- |
  | 4:2:0 | 2,963,243 | 17,026 | 99, 136 and 4 ms |
  | 4:4:4 | 5,304,962 | 25,312 | 189, 109 and 6 ms |
  | progressive, 4:2:0 | 2,636,089 | 17,026 | 143, 134 and 3 ms |

- **PNGs of 2,000 by 1,500** scale in 18 to 44 ms. A palette image of 64 colours takes 203,439 bytes as it is and 512,604 scaled to 1,333 by 1,000, so DS-02's rule keeps it.
- **Deflate's output depends on how the data is handed over:** 777 bytes at a time gives other bytes than the whole at once. So both sides of DS-02's comparison are compressed as the file writer compresses, whole, and the comparison can't stop early.
- **D-03's rounding is needed:** of 2,000,000 draws turned by up to 360 degrees, 326 would need one pixel more than the same draw unturned by a plain ceiling, and none by the rule.
- **The threshold needs a ratio:** of 30,000 images drawn at exactly 1.5 times the setting, such as 300 pixels per inch with a setting of 200, a third would be scaled if their pixels were compared with 1.5 times the rounded need, and none by the rounded ratio.

## Rulings made while planning

1. **The scaler's precision** (DS-03): none is lost on the way. For an axis of W pixels scaled to w, a stored pixel is w units long and a new one W, so each overlap is a whole number, and the weights of a new pixel sum to W times H.
   - **Two axes, one after the other:** each stored row is summed across into the new width, and those sums are added, times the row's overlap, to the one or two new rows it reaches.
   - **Rounding,** once at the end, to the nearest, a half up: `(sum + D / 2) / D`, with D = W * H, or the sum of the weighted alphas for a colour weighted by alpha.
   - **No sum overflows 64 bits:** DS-06's limit keeps W * H times the bytes of a pixel under 2^28, so the largest sum, 16-bit colour times 16-bit alpha, stays under 2^58.
   - **An alpha that averages to 0** (DS-03) is one that rounds to 0. That pixel takes the plain average of the colours.
2. **When a draw needs downsampling** (DS-01): `need = points / 72 * resolution` for each axis. The higher of the two ratios, pixels over need, rounded by D-03's rule, must be over 1.5. Then an axis gets its need, rounded by D-03's rule and then up, at least 1 and at most its pixels. The points are the lengths of the box's sides through the pushed transforms, by `Math.Sqrt`, and orientations 5 to 8 swap them.
3. **Draws that together need all the pixels:** the largest size is kept for each axis, so two draws that each need fewer pixels along one axis can add up to the image's own size. It is then written as it is, with no diagnostic, because it isn't refused. *DS-07's wording would raise one with no reason to give, so the spec gets a dated note.*
4. **When images are written** (DS-02): in `PdfDocumentWriter.Close`, after the fonts, so that a damaged font stops the document before the work on images. Shadows are written when drawn, as today. A profile is written with the first image that uses it, as today.
5. **What is compared** (DS-02): the bytes both ways would add as streams, colours and soft mask together, at the document's compression level. With `CompressionLevel.NoCompression` a scaled PNG isn't compressed, so it is often kept as its file's compressed data. *Amended after the review:* the original's compressed copy is held only while it is no longer than the scaled image's.
6. **What counts towards 256 MiB** (DS-06), all added up as if held at once:

   | Image | Counted |
   | --- | --- |
   | JPEG | the decoder's blocks, as P4.6 counts them; the scaler's rows; the new image; the encoder's coefficients, 2 bytes each at 4:4:4 for sides rounded up to 16; and its file twice, at a byte a sample |
   | PNG | the samples expanded to 8 or 16 bits and from a palette to RGB, with their mask; the scaler's rows; and the new image twice, for its compressed copy |

   A palette or a grey PNG under 8 bits is held packed and expanded a row at a time, so it takes less than is counted. The count follows the spec, and also bounds the time a small file can take.
7. **The reasons** (DS-07), after "The JPEG of 4000 x 3000 pixels is written as it is, not downsampled: " with the sign that `ColorProfileIgnored` uses for the x, and before a full stop:
   - over the limit, for both formats: "it would take N bytes to decode and scale, more than the 268,435,456 the library allows", N with separators. It replaces the decoder's "decoding it takes N bytes, ...";
   - the JPEG decoder's own reasons, as they are.
8. **Where the first draw's place comes from:** `ImageElement` tells the sink of each draw in the render pass, and the sink builds the path only with the setting on, and once for each file.
9. **The chroma of a scaled JPEG** is `JpegSamples.LumaFactors`, and a file that holds RGB becomes YCbCr, so its `/ColorTransform 0` goes (DS-04).

## Review Focus

1. **A thumbnail before the full-size draw,** on an earlier page: the file is written once, at the larger size, and both pages show it (Task 3: `OneFileIsWrittenOnceAtTheLargestSize`).
2. **A photo drawn at its own size,** at exactly 1.5 times the setting, isn't encoded again (Task 3: `ExactlyOneAndAHalfTimesIsKept`).
3. **A logo with transparent pixels that are black underneath:** no dark edge after scaling (Task 1: `TransparentPixelsDontDarkenTheEdge`).
4. **Very long and thin images,** or ones drawn very small: at least 1 pixel along each axis, and no crash (Task 2: `OnePixelIsTheLeast`; Task 3: `AnAxisNeedsAtLeastOnePixel`).
5. **A turned photo,** by its orientation or by `Rotate`: the right axis is scaled, and by the same amount as unturned (Task 3: `TheAxesFollowTheOrientation`, `TurningChangesNothing`).

---

### Task 1: The area average

**Files:**
- Create: `src/Maviray.Pdf/Imaging/AreaScaler.cs`, `SampleFormat.cs`, `SampleRow.cs`; `tests/Maviray.Pdf.Tests/Imaging/AreaScalerTests.cs`.

**Interfaces:**
- Produces:
  - `internal readonly record struct SampleFormat(int Channels, int ColourBytes, int MaskBytes)`: 1, 3 or 4 colour channels of 1 or 2 bytes, and a mask of 0, 1 or 2 bytes; `long Size(int width, int height)`, the bytes of an image of it;
  - `internal delegate void SampleRow(int row, Span<ushort> colour, Span<ushort> alpha)`, which fills a row: every sample, and `alpha` only with a mask;
  - `internal static (byte[] Colour, byte[]? Mask) AreaScaler.Scale(SampleRow read, (int Width, int Height) from, (int Width, int Height) to, SampleFormat format)`, big-endian for 2 bytes, reading each row once, in order;
  - `internal static long AreaScaler.RowBytes(int width, int newWidth, SampleFormat format)`, what its rows and sums take.

- [ ] **Step 0: the baseline.** `suite.sh base`. Expected: 5,064 of 5,066 pass, two skipped; sixteen of sixteen and eighteen of eighteen gate files match. The count is ledgered.
- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `EachPixelIsWeightedByItsPart` | 0, 90, 255 across to 2 pixels: 30, 200; the same down |
  | `AHalfIsRoundedUp` | 0, 1 to 1 pixel: 1; 2, 5: 4; 16 bits, 65,535 and 0: 32,768 |
  | `ItIsRoundedOnce` | 2 by 2 of 0, 1, 0, 0 to 1 pixel: 0, where rounding after each axis gives 1 |
  | `TransparentPixelsDontDarkenTheEdge` | Colour 200 at alpha 255 beside 0 at alpha 0: colour 200, alpha 128 |
  | `AnInvisiblePixelTakesThePlainAverage` | Alphas 0 and 0, colours 10 and 20: 15 and 0; alphas 1, 0, 0, 0, colours 80, 0, 0, 0: 20 and 0 |
  | `ItIsTheExactAverage` | 300 seeded images up to 40 by 40, to every kind of smaller size, in each format: every sample equals the average worked out in `BigInteger` by its definition |
  | `TheLargestSumsFit` | 4,096 by 8,192 RGB of 16 bits, all 65,535, with alpha 65,535, to 1 pixel: 65,535 for all four, from a `SampleRow` that holds no image |
  | `AnAxisCanStay` | 5 by 4 to 5 by 2, and to 2 by 4: the axis that stays keeps its samples apart |

- [ ] **Step 2: run.** Expected: they fail against stubs.
- [ ] **Step 3: build** ruling 1.
- [ ] **Step 4: run** `AreaScalerTests`. Expected: all pass. **Mutants:** a half rounded down, `AHalfIsRoundedUp` fails; the colour not weighted by alpha, `TransparentPixelsDontDarkenTheEdge` fails; the plain average only where the sum of alphas is 0, `AnInvisiblePixelTakesThePlainAverage` fails; the sums in 32 bits, `TheLargestSumsFit` fails.
- [ ] **Step 5: commit** `#234 scale samples by their exact area average`.

### Task 2: Scaled JPEGs and PNGs

**Files:**
- Create: `src/Maviray.Pdf/Imaging/ImageStreams.cs`, `PngSamples.cs`; `tests/Maviray.Pdf.Tests/Imaging/PngSamplesTests.cs`, `DownsampledJpegTests.cs`, `DownsampledPngTests.cs`.
- Modify: `src/Maviray.Pdf/Imaging/RasterImage.cs`, `JpegImage.cs`, `PngImage.cs`, `JpegDecoder.cs`; `src/Maviray.Pdf/Writer/PdfFileWriter.cs`; `tests/Maviray.Pdf.Tests/Imaging/JpegDecoderTests.cs`, `ProgressiveJpegTests.cs` (the reason's new words); `tests/Maviray.Pdf.Tests/Writer/PdfFileWriterTests.cs`.

**Interfaces:**
- Consumes: Task 1; `JpegDecoder.Decode`, `JpegSamples.CopyRow` and `LumaFactors`, `JpegEncoder.Encode`, `PngDecoder.Decode`.
- Produces:
  - `internal sealed record ImageStreams(PdfStream Colours, PdfStream? Mask)`, with `long Length`, both streams' data; `ImageStreams Encoded(PdfFileWriter file)`; and `void Write(PdfFileWriter file, PdfReference reference)`, which writes the mask first, under a number reserved then, and sets `/SMask` last in the dictionary, as today;
  - on `RasterImage`: `abstract ImageStreams AsItIs(PdfReference? profile)`; `abstract ImageStreams? Downsampled(int width, int height, int quality, PdfReference? profile, out string? problem)`, null with a reason; and `Write`, no longer abstract, which is `AsItIs(profile).Write(file, reference)`;
  - `PdfStream PdfFileWriter.Encoded(PdfStream stream)`: the stream with its data compressed as `Write` compresses it, or the stream itself where `Write` doesn't;
  - `JpegDecoder.Decode(JpegImage image, out string? problem, long beside = 0)`: `beside` is added to what the decoder counts;
  - `internal sealed class PngSamples`, with `static SampleFormat FormatOf(PngImage image)`, `static PngSamples Decode(PngImage image)` and `void CopyRow(int row, Span<ushort> colour, Span<ushort> alpha)` (DS-05: a palette to RGB, grey of 1, 2 and 4 bits times 255, 85 and 17).

- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `EachKindExpands` (`PngSamplesTests`) | Every colour type and depth, interlaced or not, and `tRNS` for grey, RGB and a palette: the format, and each sample and alpha, against the test builder's own samples |
  | `AJpegIsScaled` | `texture-444`, `texture-420`, `texture-422-restarts`, `texture-progressive`, `grey`, `extended` and `texture-cmyk-progressive`, at half and at a third, quality 100: the dictionary's size, 8 bits and colour space; decoded again, a mean of at most 1 from the exact average of the file's decoded samples at 4:4:4, grey and CMYK. Subsampled chroma is compared in Y only |
  | `ItsChromaKeepsItsFactors` | 4:2:0, 4:2:2 and 4:4:4 sources: Y's factors in the new frame are 2 by 2, 2 by 1 and 1 by 1 |
  | `AnRgbJpegLosesItsColorTransform` | `rgb-ids.jpg`: `/ColorTransform 0` as it is, none scaled |
  | `ACmykJpegKeepsItsDecode` | `/Decode [1 0 1 0 1 0 1 0]`, `/DeviceCMYK` or its profile's space, and an `APP14` with transform 0 |
  | `TheQualityIsTheSettings` | Quality 30 and 90 give the quantization tables of `JpegQuantizers` |
  | `APngIsScaled` | Every colour type and depth, and each `tRNS`: `/DeviceGray` or `/DeviceRGB`, or `/ICCBased` with a profile, never `/Indexed`; 8 or 16 bits; the samples and the mask equal `AreaScaler`'s from the builder's; no `/DecodeParms`; a mask only where the file has transparency |
  | `OnePixelIsTheLeast` | 4,000 by 1 and 1 by 4,000, as a JPEG and a PNG, to 10 by 1 and 1 by 10 |
  | `AnImageOverTheLimitHasItsReason` | A palette PNG of 1 bit, 9,500 by 9,500, which takes 11 MB packed: refused at once, by ruling 7's words with ruling 6's count. A JPEG that decodes under the limit, but not with its scaled copy: the same |
  | `AnImageUnderTheLimitIsScaled` | The palette PNG at 9,000 by 9,000 to 100 by 100 |
  | `WhatIsAllocatedIsCounted` | For a JPEG of each kind and a PNG of each kind, 800 by 600 to 500 by 400: the bytes allocated are at most ruling 6's count and 300,000 more |
  | `ADamagedJpegHasTheDecodersReason` | One of `JpegDamageTests`' files: null, and its reason |
  | `EncodedIsWhatWriteWrites` (`PdfFileWriterTests`) | At each compression level, a stream and its `Encoded` form are written as the same bytes; one already encoded, and an empty one, come back as they are |

- [ ] **Step 2: run.** Expected: they fail against stubs; `PngXObjectTests`, `JpegXObjectTests` and `ImageResourcesTests` still pass.
- [ ] **Step 3: build** rulings 6, 7 and 9. `Encoded` and `Write` share one compression.
- [ ] **Step 4: run** the new classes, `PngXObjectTests`, `JpegXObjectTests`, `ImageResourcesTests`, `JpegDecoderTests`, `ProgressiveJpegTests` and `PdfFileWriterTests`. Expected: all pass. **Mutants:** a palette's alpha past its `tRNS` taken as 0; grey of 2 bits times 64; the chroma always at 4:4:4; the quality left at 85; the encoder left out of the count. Each fails a named test.
- [ ] **Step 5: commit** `#234 scale a JPEG or a PNG into new streams`.

### Task 3: The size each file needs, written at close

**Files:**
- Create: `src/Maviray.Pdf/Writer/ImageDownsampling.cs`; `tests/Maviray.Pdf.Tests/Writer/ImageDownsamplingTests.cs`, `DownsampledImagesTests.cs`.
- Modify: `src/Maviray.Pdf/Writer/ImageResources.cs`, `ContentStreamBuilder.cs`, `PdfDocumentWriter.cs`, `PdfWriterOptions.cs`; `src/Maviray.Pdf/Drawing/PdfCanvas.cs`.

**Interfaces:**
- Consumes: Task 2's `AsItIs`, `Downsampled`, `Encoded` and `Length`.
- Produces:
  - `internal sealed record ImageDownsampling(double Resolution, int Quality, Action<RasterImage, string> NotDownsampled)`, with `(int Width, int Height) PixelsFor(RasterImage image, (double Width, double Height) area)`, `area` being the points its stored width and height cover (ruling 2);
  - `PdfWriterOptions.Downsampling`, an `ImageDownsampling?`, null unless set;
  - `ContentStreamBuilder.DrawImage(RasterImage image, (double Width, double Height)? area = null)` and `ImageResources.Use(RasterImage image, (double Width, double Height)? area = null)`; without an area a draw needs the image's own pixels;
  - `void ImageResources.WriteAll()`, which `PdfDocumentWriter.Close` calls after the fonts, and which has nothing to write without the setting.

- [ ] **Step 1: the failing tests.** `ImageDownsamplingTests` calls `PixelsFor`, at 150 pixels per inch unless said. `DownsampledImagesTests` draws on a `PdfCanvas` over a `PdfDocumentWriter`, and reads the file's image objects.

  | Test | It checks |
  | --- | --- |
  | `TheNeedIsRoundedUp` | 1,200 by 900 on 72 by 54 points: 150 by 113 |
  | `OnlyMoreThanOneAndAHalfTimesIsScaled` | On 72 points: 225 stays, 226 becomes 150 |
  | `ExactlyOneAndAHalfTimesIsKept` | Images of 1 to 6,000 pixels at 300, 225 and 144 pixels per inch, with settings of 200, 150 and 96: all stay |
  | `EachAxisIsOnItsOwn` | On 72 by 72 points: 1,000 by 100 becomes 150 by 100, and 225 by 400 becomes 150 by 150 |
  | `AnAxisNeedsAtLeastOnePixel` | 1,000 by 1,000 on 0.01 by 0.01 points: 1 by 1; at a resolution of `double.Epsilon`, 1 by 1, and of `double.MaxValue`, 1,000 by 1,000 |
  | `TheAxesFollowTheOrientation` | 800 by 400 pixels at orientations 1 to 8, in a box of 72 by 144 points as seen, on the canvas: 150 by 300 for 1 to 4, and 300 by 150 for 5 to 8 |
  | `ScaleCounts` | `Transform.Scaling(0.5, 0.25)`, and two nested: the need is halved and quartered along its axis |
  | `TurningChangesNothing` | Rotations by each tenth of a degree to 360, flips and offsets: the need of the unturned draw |
  | `OneFileIsWrittenOnceAtTheLargestSize` | A thumbnail, then a larger draw on the next page, and the other way round: one object, at the larger size, that both pages name |
  | `TheLargestIsTakenForEachAxis` | Two stretched draws, one needing more across and the other more down: the larger of each |
  | `DrawsThatNeedAllThePixelsTogether` | Two stretched draws, each needing all the pixels of one axis: the file's own data, and no reason reported (ruling 3) |
  | `ADrawWithinTheThresholdKeepsTheFile` | A small draw and one at 1.2 times: the object equals the one written without the setting |
  | `ImagesAreWrittenAtCloseInFirstDrawOrder` | Two pages and three images: `/Im1` to `/Im3` by first draw, their objects after every page's and the fonts', in that order; a shadow's image where it is drawn |
  | `TheSmallerIsKept` | A palette PNG of 1 bit with 64 by 64 random pixels, drawn at 1.6 times the setting (*amended while building:* at twice it, the scaled image is the smaller): as it is, and no reason reported. An RGB texture: scaled. An RGBA file whose scaled streams are shorter only without their mask: as it is |
  | `AnImageThatCantBeScaledIsReported` | A damaged JPEG: written as it is, and its reason reported once |
  | `AProfileIsSharedByScaledImages` | Two scaled files with one profile: one `ICCBased` stream |

- [ ] **Step 2: run.** Expected: they fail against stubs.
- [ ] **Step 3: build** rulings 2 to 5.
- [ ] **Step 4: run** both classes, `ImageResourcesTests`, `PdfCanvasTests` and `PdfDocumentWriterTests`. Expected: all pass. **Mutants:** a threshold of 1.5 or more; the ratio of the lower axis; the pixels against 1.5 times the rounded need; a plain ceiling; the orientation's swap left out; the last draw's size in place of the largest; a tie that takes the scaled image; the mask left out of the length. Each fails a named test.
- [ ] **Step 5: commit** `#234 write each image once, at the size its draws need`.

### Task 4: The setting and its diagnostic

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Fluent/DownsampleImagesTests.cs`, `ImageNotDownsampledTests.cs`.
- Modify: `src/Maviray.Pdf/Fluent/SettingsBuilder.cs`, `DiagnosticKind.cs`, `Document.cs`, `ContainerExtensions.cs` (both `Image` summaries); `src/Maviray.Pdf/Layout/DiagnosticSink.cs`; `src/Maviray.Pdf/Elements/ImageElement.cs`; `src/Maviray.Pdf/PublicApi.txt`; the spec, whose DS-06 and DS-07 get a dated note (rulings 3 and 6) and its status line a mention.

**Interfaces:**
- Consumes: `ImageDownsampling`, `PdfWriterOptions.Downsampling`.
- Produces: NA-01's two names; `DiagnosticSink`'s new parameter `bool keepsImagePlaces = false`, `void ImageDrawn(RasterImage image, Element element, int page)` and `void ImageNotDownsampled(RasterImage image, string reason)`.

- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `ItChecksItsArguments` | A resolution of 0, -1, NaN and both infinities, and a quality of 0 and 101: `ArgumentOutOfRangeException`, with `resolution` or `quality` as its name; 1 and 100 pass |
  | `TheLastCallCounts` | 150, then 75 at quality 30: the size and the quantization tables of the second |
  | `WithoutItNothingChanges` | A document of every kind of image: no image is written after the last page, and the bytes are the ones a pinned SHA-256 names, taken before the change |
  | `ItScalesInADocument` | A photo in a column 200 points wide, inside `Scale(0.5)`, in a header on three pages, and in a table's cell: the size each needs |
  | `TheBytesAreTheSameOnEveryPlatform` | A deterministic document with a JPEG, a CMYK JPEG, an RGBA PNG and a palette PNG, all scaled: a pinned SHA-256 |
  | `ObjectStreamsHoldNoImage` | The same document with object streams: the same image streams, and qpdf passes |
  | `PdfAAcceptsWhatItAccepted` | Every kind in PDF/A-2b, scaled: qpdf and veraPDF pass, and `pdfimages -list` gives each image's new size, bits, components and encoding. A CMYK JPEG without a profile is refused as without the setting |
  | `TheKindIsFive` | `(int)DiagnosticKind.ImageNotDownsampled` is 5 |
  | `ItNamesTheFirstDraw` | A damaged JPEG drawn on pages 2 and 3, in a column: one diagnostic, raised after the last page, with page 2, its path, and ruling 7's message in full |
  | `OneForEachFile` | Two damaged files and one that is over the limit: three diagnostics, in first-draw order |
  | `AFileKeptForAnotherReasonRaisesNone` | Kept because it is smaller, because one draw is within the threshold, or by ruling 3: none |
  | `WithoutAHandlerItIsWritten` | The damaged JPEG and no handler: the document is written |

- [ ] **Step 2: run.** Expected: they fail; `WithoutItNothingChanges` passes, on the hash it takes from the old code.
- [ ] **Step 3: build** rulings 7 and 8. The setting's XML docs say what NA-01 asks, name the diagnostic, and say that a file is written once, at the largest size. `ImageNotDownsampled`'s say when it is raised and what is drawn.
- [ ] **Step 4: run** both classes, `PublicApiTests`, `ColorProfileDiagnosticTests`, `ImageElementTests` and `ImageTests`. Expected: all pass. **Mutants:** the place of the last draw; the diagnostic raised for a file kept as smaller; the first call's setting kept. Each fails a named test.
- [ ] **Step 5: commit** `#234 add the setting and its diagnostic`.

### Task 5: Damaged files and the fuzzer

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Imaging/DamagedDownsamplingTests.cs`.
- Modify: `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`; `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs`; `docs/qa/guides/fuzzing.md` (the JPEG's contract, and its status date).

**Interfaces:**
- Produces: `internal static (byte[] Document, IReadOnlyList<Diagnostic> Diagnostics) FuzzTargets.WriteDownsampled(byte[] file, JpegImage image)`: the image stretched over a box of 100 by 100 points, with a resolution of 0.36 times its larger side, half of what the image has there; it returns that document and its diagnostics. *Amended while building:* `Contain` can make a JPEG of extreme density too thin to be drawn.

- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `EveryByteChangeIsScaledOrKept` | The four kinds of `DamagedJpegTests` and the four of `DamagedScanTests`, each byte set to 00, 7F, 80 and FF: a file that reads is written with the setting on; one that decodes raises no `ImageNotDownsampled`, and any other raises one, with the decoder's reason. Each file's objects are where its cross-reference table says, and every 200th passes qpdf's structure check. Each scan kind has changes of both sorts |
  | `ADecodedFileIsWrittenOnceMoreScaled` (`FuzzTargetsTests`) | `WriteDownsampled` of `texture-444.jpg`: an image object of half its size, and no diagnostic |
  | `AnUndecodedFileMustSaySo` (`FuzzTargetsTests`) | The target's check, given a reason and no diagnostic, or no reason and a diagnostic that isn't about the limit, throws `InvalidOperationException` |

- [ ] **Step 2: run.** Expected: they fail against stubs.
- [ ] **Step 3: build.** The `jpeg` target writes each JPEG it read with the setting on too, and checks the diagnostics against what the decoder gave. An image of 1 by 1 pixels has nothing to scale, so it raises none whatever its data.
- [ ] **Step 4: run** the new class, `FuzzTargetsTests` and `FuzzCorpusTests`. Expected: all pass. **Mutant:** a decoder's refusal that isn't reported, `EveryByteChangeIsScaledOrKept` fails. Then the harness builds, and runs its corpus once.
- [ ] **Step 5: commit** `#234 write damaged and fuzzed JPEGs with the setting on`.

### Task 6: The records

**Files:** Create `docs/releases/0.13.0/execution-logs/<date>-issue-234-downsampling.md`. Modify `docs/releases/0.13.0/README.md`, and #233's log with #241's last CI rows (`scratchpad/p241-ci-record.md`).

- [ ] **Step 1: the full suite,** `suite.sh`, on the final code, and `dotnet build -c Release --no-incremental` of the solution. Expected: no failure and the same two skipped; sixteen of sixteen and eighteen of eighteen gate files keep their hashes; no warning. The allocation guard runs in CI.
- [ ] **Step 2: measure** a photo of 4,000 by 3,000 in a document with the setting and without: time and bytes, for the log.
- [ ] **Step 3: write the log,** with each task's red, green and mutants, the rulings made while building, and the figures; the index's row for #234, #233's minors as merged in #241 as `443d31a`, and a line for the release notes on the setting.
- [ ] **Step 4: commit** `docs: record #234's downsampling`.

Then one fresh reviewer reads the whole branch, and its minors go to the maintainer as deferred, with a question.
