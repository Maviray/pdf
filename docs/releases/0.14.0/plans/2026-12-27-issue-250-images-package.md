# P4.10 The images package, GIF and BMP: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a fifth package, `Maviray.Pdf.Images`, whose `ImageFormats.Register()` lets `Image` take GIF and BMP files, read by decoders of its own (NA-01, IF-01 to IF-03, IF-05, GF-01, BP-01).

**Architecture:**
- **One path for decoded images.** What `PngImage` does with decoded samples, writing them as they are or scaled, moves to a base class in the core, `DecodedImage`. GIF and BMP derive from it in the package, and WebP and TIFF will.
- **A list of formats in the core.** `ImageFormat` holds each format's name and signature, and its reader once the package has registered it. So the core can name a format it can't read.
- **Two passes over a file.** `Read` walks the file at the call and decodes its pixels without keeping them, to find damage and transparency. `Decode` decodes again when the image is written.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; Pillow 13.0.0 on Windows and 12.1.1 in CI as the reference decoder; qpdf and poppler's `pdfimages`; SharpFuzz and libFuzzer in CI.

**Spec:** [P4 image formats](../specs/2026-12-27-p4-image-formats-design.md): NA-01's `Register`, IF-01 to IF-03, IF-05's downsampling, GF-01, BP-01, RG-01, and P4.10's row under Work items.

## Global Constraints

- **A document that draws only JPEG and PNG files doesn't change by a byte** (RG-01), with the package registered or not. The eighteen gate files and the twenty with object streams keep their hashes, and the allocation guard its ceilings.
- **The core's `PublicApi.txt` doesn't change.** The package's is two lines: `static class Maviray.Pdf.ImageFormats` and `  static void Register()`. Every other new type is internal.
- **The core gains no dependency.** The package depends on `Maviray.Pdf` of exactly its own version, and on nothing else (IF-01, L-15).
- **Integers only,** so the samples are the same on every platform.
- **Clean-room:** CompuServe's GIF89a specification, and Microsoft's documentation of the bitmap headers and compressions. Pillow is run only as an outside check, and no decoder's code is read.
- **The process rules hold:** one type per file, no partial types; tests first; `TreatWarningsAsErrors`; XML docs on every public member, and on others as the surrounding code has them; a test's added lines stay ASCII.
- **Tests run** through `scratchpad/p250`'s scripts, which are #235's pointed at `scratchpad/w250`: `cl.sh` for classes, `muts.sh` for mutants in copies side by side, `suite.sh` for the full suite in four parts at once with a check that no test is left out, and `gate16.sh` and `os18.sh` for the gate files.
- **The baseline** on `f736fcb`, in Release, is expected to be 5,310 tests, 5,308 passed and 2 skipped on Windows, as #249's CI ran 5,336. Task 1 runs it first.
- **Each task ends with one commit,** `#250 <summary>`. The records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## What was measured while planning

Throwaway scripts in `scratchpad/p250` wrote each kind of file from known pixels, and compared what Pillow 13.0.0 reads (`kinds.py`, `bmp.py`).

- **GIF:** Pillow gives the file's pixels for 2 to 256 colours, both versions, interlaced images of 1 to 90 rows, local tables, transparency, a canvas of 0, and a code table that is full, whether the writer clears it or not. It differs only around a frame smaller than its canvas, which it fills with the first colour.
- **BMP:** Pillow gives the file's pixels for palettes of 1, 4 and 8 bits and for 24 bits, in all six headers where they were tried, for 32 bits with alpha, for `RLE8` and `RLE4`, for a last row without its padding, and for a pixel offset of 0. It differs or refuses here, so the builder's own pixels are the reference:

  | File | Pillow |
  | --- | --- |
  | 16 bits, 5-5-5 or 5-6-5 | cuts off, by at most 1 |
  | 16 bits with alpha | ignores the alpha |
  | 32 bits, alphas all 0 | keeps them |
  | 32 bits with an alpha mask and no masks for colours in use (`BI_RGB`) | ignores the alpha |
  | Other masks, such as 10-10-10-2 or 4-4-4-4 | refuses |
  | A palette of 300 colours; skipped pixels in `RLE8` | refuses |
  | An absolute run of an odd count in `RLE4` (added on 2026-12-27, after CI's first run) | 12.1.1, as CI has it, loses the last pixel; 13.0.0 reads it |

- **Speed:** a GIF of 107 KB can hold 268,435,456 pixels, the limit. A prototype reads one, checking every index, in 0.4 s (`spk`).
- **A second copy of the core** loads beside the first in an `AssemblyLoadContext` of its own, with a package that uses the copy (`alc`). So a test can see the core as a process without the package has it.

## Rulings made while planning

1. **The core's formats.** `ImageFormat` has four instances, tried in this order after PNG and JPEG:

   | Name | Signature |
   | --- | --- |
   | `WebP` | `RIFF`, four bytes, `WEBP` |
   | `GIF` | `GIF87a` or `GIF89a` |
   | `BMP` | `BM` |
   | `TIFF` | `II` 42 0, `MM` 0 42, `II` 43 0 or `MM` 0 43 |

   `Register` sets the reader of each format the package reads: one reference each, so calling it again, or from several threads, changes nothing.
2. **The messages** for a file that isn't read:

   | File | Message |
   | --- | --- |
   | A format without a reader | `The image is a GIF file. The Maviray.Pdf.Images package reads it: add the package, and call ImageFormats.Register() once, when the application starts.` |
   | No known format, nothing registered | `The image is neither a JPEG nor a PNG file.`, as today |
   | No known format, with the package | `The image isn't a JPEG, PNG, GIF or BMP file.`, which names each format that has a reader |

   Until P4.11 and P4.13, a WebP or TIFF file gets the first message even with the package registered. *No release comes between, so no caller sees it.*
3. **What the tests' process sees.** The package is registered before any test runs, by a module initializer, so no test's result depends on another's. The core without the package is tested in a second copy (`AssemblyLoadContext`).
4. **The limit** (IF-02): width times height times the bytes of a pixel, or whole rows for a palette, and a byte a pixel more where the header allows transparency: in a GIF a transparent index, or a frame that doesn't cover its canvas; in a BMP a usable alpha mask. Over 268,435,456, it is refused before anything is allocated, with PNG's message and the format's name.
5. **A soft mask is written only when a pixel needs it** (IF-03). `Read` finds out, because a page needs to know before the image is written.
6. **GIF, what is read** (GF-01):
   - **The version** doesn't matter: a `GIF87a` with a graphic control extension is transparent, as browsers draw it.
   - **The last graphic control extension before the first image** counts. Every other extension is skipped, plain text too.
   - **The code size** goes from 2 to 8. The table starts as after a clear code. When it holds 4,096 codes it stays as it is until a clear code.
   - **After the last pixel** nothing of the image data counts, not even an end code. The data's blocks are still walked to their end. *Changed 2026-12-27 by the [final review](../execution-logs/2026-12-27-issue-250-images-package.md): a file that ends inside its data gives what it holds, and only a pixel that it lacks is damage.*
   - **A transparent pixel's index** isn't looked up, so it may be past the palette. It is stored as 0 there, and as it is otherwise.
   - **What the frame doesn't cover** is stored as index 0.
7. **BMP, what is read** (BP-01):
   - **The number of colours** is 2 to the power of the bits, or the header's own number if that isn't 0. Colours past what the bits can index are skipped. With a 12-byte header it is also at most what fits before the pixels, since old files leave some out.
   - **The pixels** start at the file header's offset, or after the palette where that is 0. An offset inside the header or the colours in use is damage.
   - **Masks** count with `BI_BITFIELDS`, at 16, 24 and 32 bits. Without it, the colours are 5-5-5 at 16 bits and 8-8-8 above.
   - **An alpha mask** counts in headers of 56 bytes and more, at 16 and 32 bits. Without `BI_BITFIELDS` it counts only when it is one run of bits that the colours leave free, because writers fill the field in for 24-bit files too.
   - **A mask in use** is one run of bits inside the pixel, and doesn't overlap another. A colour whose mask is 0 is 0.
   - **To 8 bits:** `(510 * value + top) / (2 * top)`, with `top` the mask's largest value.
   - **Run lengths** go with 8 and 4 bits only, and with rows stored from the bottom only, as Microsoft's documentation says. An end-of-bitmap code may come early. The data may lack it once the last pixel is reached.
   - **The resolution** counts when both numbers are above 0, as a PNG's does.
   - **An embedded profile that runs past the end of the file** is damage (IF-02), not a profile to ignore: the file was cut short. One inside the file goes through `IccProfile.Check`, as RGB. *Changed 2026-12-27 by the [final review](../execution-logs/2026-12-27-issue-250-images-package.md): it is ignored with a diagnostic, as any profile that can't be used, since IC-05 lets no profile refuse an image.*
   - **`BI_ALPHABITFIELDS`** (6), of Windows CE, is refused by its number, as any other compression.
8. **What counts as damage in a GIF,** after `The GIF is damaged: ` and before a full stop:

   | What is wrong | Problem |
   | --- | --- |
   | A part past the end of the file | `its {part} runs past the end of the file`, with `screen descriptor`, `global colour table`, `extension at byte {n}`, `image descriptor`, `local colour table` or `image data` |
   | The file ends, or its trailer comes, before an image | `it has no image` |
   | A block that is no extension, image or trailer | `its block at byte {n} is of an unknown kind, 0x{b:X2}` |
   | A graphic control extension whose block isn't 4 bytes long | `its graphic control extension has {n} bytes, not 4` |
   | A frame of no pixels | `its first frame is {w} by {h} pixels` |
   | No colour table | `its first frame has no colour table` |
   | The code size | `its code size is {n}, not 2 to 8` |
   | A code that isn't in the table | `its image data has a wrong code at pixel {n}` |
   | An end code, or the end of the data, before the last pixel | `its image data ends at pixel {n} of {count}` |
   | A visible pixel's index past the palette | `its first frame has colour {i} of a palette of {entries}` |

9. **What counts as damage in a BMP,** in the same form:

   | What is wrong | Problem |
   | --- | --- |
   | A part past the end of the file | `its {part} runs past the end of the file`, with `header`, `palette`, `pixels` or, until the final review, `colour profile` |
   | A width under 1, or a height of 0 | `it is {w} by {h} pixels` |
   | Bits that don't go with the compression | `it is compressed as {RLE8, RLE4 or BITFIELDS}, which doesn't go with {n} bits a pixel` |
   | Run lengths stored from the top | `it is compressed as {RLE8 or RLE4}, which doesn't go with rows stored from the top` |
   | The offset | `its pixels start at byte {n}, inside its header or palette` |
   | A mask | `its {red, green, blue or alpha} mask, 0x{m:X8}, isn't one run of bits inside a pixel` ; `its masks overlap` |
   | An index past the palette | `it has colour {i} of a palette of {entries}` |
   | Run lengths | `its run lengths go past the image at byte {n}` ; `its run lengths end before the image does` |

   And refused with `NotSupportedException`: `The BMP has a header of {n} bytes, which the library doesn't read.` ; `The BMP has {n} bits a pixel, which the library doesn't read.` ; `The BMP holds JPEG data, which the library doesn't read.`, and `PNG` ; `The BMP has compression {n}, which the library doesn't read.`
10. **The fuzzing's sizes** (RG-02): the harness reads every file. It writes a GIF or BMP of up to 16,777,216 pixels as it is, and one of up to 4,194,304 also scaled down. A tiny run-length BMP can hold more, and an instrumented scaler would run into the 10 seconds. Seeds stay under 4 KB, so the fuzzer's own files stay small.

## Review Focus

1. **A transparent GIF from an old program,** whose transparent index lies past its palette: it is drawn, not refused (Task 2: `ATransparentIndexPastThePaletteIsNoDamage`).
2. **A picture that could be transparent and isn't,** such as a logo with an unused transparent colour or a 32-bit BMP that is opaque throughout: no soft mask (Task 2: `OnlyTransparencyInUseMakesAMask`; Task 3: `AlphaCountsOnlyWhereItMeansSomething`).
3. **A plain 24-bit BMP with a long header whose mask fields are filled in,** as ImageMagick writes: read as 8-8-8, opaque (Task 3: `MasksThatDontCountAreIgnored`).
4. **A tiny file that says it is huge:** refused or read at once, without memory for its pixels (Tasks 2 and 3: `AHugeHeaderAllocatesNothing`).
5. **An animation cut off after its first frame,** a download that stopped: its first frame is drawn (Task 2: `OnlyTheFirstFrameIsRead`).

---

### Task 1: Decoded images share one path

**Files:**
- Create in `src/Maviray.Pdf/Imaging/`: `SampleLayout.cs`, `DecodedImage.cs`, `DecodedSamples.cs`.
- Delete: `src/Maviray.Pdf/Imaging/PngSamples.cs`.
- Modify: `src/Maviray.Pdf/Imaging/PngImage.cs`; `tests/Maviray.Pdf.Tests/Imaging/PngSamplesTests.cs`.

**Interfaces:**
- Produces:
  - `internal readonly record struct SampleLayout(int Width, int Height, int Channels, int BitDepth, int MaskBits, ReadOnlyMemory<byte> Palette)`: the channels of a pixel's colour, 1 or 3; a mask of 0, 8 or 16 bits; the palette's RGB bytes, or none. With `SampleFormat Expanded`, `long RowBytes`, a colour row padded to the byte, and `UInt128 Size`, every row and the mask, which no header can overflow.
  - `internal abstract class DecodedImage : RasterImage`, with `internal const long DecodedLimit = 268_435_456`; `protected static void CheckSize(string format, UInt128 bytes)`, which throws ruling 4's exception; `public abstract SampleLayout Layout { get; }`; `public abstract (byte[] Colour, byte[]? Mask) Decode()`; `public DecodedSamples Samples()`; and `HasSoftMask`, `AsItIs` and `Downsampled` as `PngImage` has them for a PNG that doesn't pass through.
  - `internal sealed class DecodedSamples(SampleLayout layout, byte[] colour, byte[]? mask)`, whose `CopyRow` is a `SampleRow`: `PngSamples.CopyRow`, for any layout.

- [ ] **Step 0: the baseline.** `suite.sh base`. Expected: 5,308 of 5,310 pass, two skipped; eighteen of eighteen and twenty of twenty gate files match. The count is ledgered.
- [ ] **Step 1: the tests' two calls.** `PngSamplesTests.EachKindExpands` reads `image.Samples()` and `image.Layout.Expanded` in place of `PngSamples`. Run it. Expected: it doesn't build.
- [ ] **Step 2: move the code.** `PngImage` derives from `DecodedImage`, and keeps `AsItIs` only for a PNG that passes through. `PngDecoder` doesn't change. No behaviour does.
- [ ] **Step 3: run** `PngSamplesTests`, `PngImageTests`, `PngXObjectTests`, `DownsampledPngTests`, `DownsampledImagesTests`, `DamagedPngTests` and `DownsampleImagesTests`, then the suite and the gates. Expected: all pass, and every file matches. **Mutants:** a palette's row copied as grey, and the mask's bytes taken for the colours', each fail `EachKindExpands`.
- [ ] **Step 4: commit** `#250 share a PNG's decoded path with other formats`.

### Task 2: GIF

**Files:**
- Create: `src/Maviray.Pdf.Images/Maviray.Pdf.Images.csproj`, `GifImage.cs`, `GifCodeReader.cs`; `tests/Maviray.Pdf.Tests/Imaging/TestGifBuilder.cs`, `GifImageTests.cs`; `tests/Maviray.Pdf.Tests/Imaging/Images/texture.gif`, `texture-transparent.gif`, `texture-frames.gif`, `texture-1-bit.bmp`, `texture-grey.bmp`, `texture-palette.bmp`, `texture-rgb.bmp`, `texture-32-bit.bmp`.
- Modify: `Maviray.Pdf.slnx`; `src/Maviray.Pdf/Maviray.Pdf.csproj` (`InternalsVisibleTo Maviray.Pdf.Images`); `tests/Maviray.Pdf.Tests/Maviray.Pdf.Tests.csproj`; `Imaging/Images/make_images.py`, `Imaging/TestImagesTests.cs`; `Validation/pillow_check.py`, `Validation/Pillow.cs`; `FontsSystem/SystemFontsAssemblyTests.cs` (the core's friends).

**Interfaces:**
- Consumes: `DecodedImage`, `SampleLayout`.
- Produces:
  - `internal sealed class GifImage : DecodedImage`, with `static GifImage Read(byte[] file)`, for a file that starts with GIF's signature. Its layout is 1 channel of 8 bits on a palette, with a mask of 0 or 8 bits.
  - `internal sealed class GifCodeReader(ReadOnlyMemory<byte> data, int codeSize)`, with `int Read(Span<byte> pixels)`, which fills the span, or returns how many pixels came before an end code or the end of the data, and throws ruling 8's wrong code. It keeps what is left of a string for the next call.
  - `Pillow.ReadRgba(string imagePath)`: a `RawImage` of mode `RGBA`, the first frame unturned (`pillow_check.py rgba <image> <out>`).
  - `TestGifBuilder(int width, int height, params (byte R, byte G, byte B)[] table)`, with `Pixels(params byte[] indices)`, and the fluent setters `Canvas(int width, int height)`, `At(int x, int y)`, `Version(string)`, `CodeSize(int)`, `Transparent(byte index)`, `Interlaced()`, `LocalTable()`, `KeepFullTable()`, `Before(params byte[] blocks)` (before the image), `After(params byte[] blocks)`, `BlockLength(int)`, and `byte[] Build()`. Its LZW writer is its own.

**The test images,** by `make_images.py` with Pillow 13.0.0, all of the 61 by 47 texture:

| File | What it is | SHA-256 |
| --- | --- | --- |
| `texture.gif` | 64 colours, interlaced, `GIF87a` | `e678fc72c0e893b865abb86caef6478fba41b38b87d640a355e7111d6d518ac4` |
| `texture-transparent.gif` | The same, its rectangle's colour transparent | `e7dc1f630960709fe7123d2fafb2363e4c5b4f5af3c79529b0a9a5c99ad3aab7` |
| `texture-frames.gif` | Two frames | `7bfdb64f31d7b268f643a6f75727c2157b990b78c6d541b134f538e535d43c90` |
| `texture-1-bit.bmp` | 1 bit | `96ce9d92ae317e08dbd546543a7b81e7d130cdb94306bc02f22736ba5ff5c244` |
| `texture-grey.bmp` | 8 bits, a palette of 256 greys | `a66c8329a9166c826ab080da0032c8de1bfe2f36a9962f1e27379c2fa25af452` |
| `texture-palette.bmp` | 8 bits, 64 colours | `0a08933b57065677b7c64c93538cc007471d4640c793cf991fb0407c1c6ebf72` |
| `texture-rgb.bmp` | 24 bits, 144 pixels per inch | `981dd07d3bc5653c2e76a6121a044e40c52ce2851e558d460c6c7b0bd6e59028` |
| `texture-32-bit.bmp` | 32 bits, written from RGBA at half opacity, without an alpha mask | `d83fd000bbb4b3209cc53b3ef3d8de17409e5bf84e5798d790501ca0d80a3a26` |

- [ ] **Step 1: the images.** Add `scratchpad/p250/add.py`'s lines to `make_images.py`, run it in a copy of the folder, copy the eight files, and pin them in `TestImagesTests`. Expected: the 30 JPEGs there keep their SHA-256, and the eight have the table's.
- [ ] **Step 2: the failing tests,** in `GifImageTests`. A comparison takes the samples of `Decode` through the palette, with alpha 255 where there is no mask, and leaves a colour out where both alphas are 0.

  | Test | It checks |
  | --- | --- |
  | `EachKindMatchesPillow` | The three files, and the builder's: 2, 4, 8, 16 and 256 colours; `GIF87a`; interlaced images of 1, 2, 3, 4, 5, 9 and 90 rows; a local table; a transparent index; data blocks of 1 byte; 120 by 90 pixels of noise, whose code table fills, cleared and kept |
  | `TheFirstFrameIsPlacedOnItsCanvas` | 9 by 6 at (5, 4) on 19 by 13: its pixels there, alpha 0 and index 0 around it |
  | `TheCanvasGrowsToHoldTheFrame` | 9 by 6 at (2, 1) on 4 by 4: 11 by 7. A canvas of 0 by 0: 9 by 6, without a mask |
  | `OnlyTransparencyInUseMakesAMask` | A transparent index that no pixel has: no mask, and `HasSoftMask` false; one that a pixel has: alpha 0 there, 255 elsewhere |
  | `ATransparentIndexPastThePaletteIsNoDamage` | 128 colours, transparent index 200: stored as 0, alpha 0 |
  | `OnlyTheFirstFrameIsRead` | `texture-frames.gif` cut after its first frame, and with 0xFF for every byte after it: the pixels of the whole file |
  | `TheLastControlExtensionBeforeTheImageCounts` | Two before it, with a comment, an application and a plain text extension between; and one after it, which doesn't count |
  | `BytesAfterTheLastPixelDontCount` | Two more codes, a wrong one among them, and no end code |
  | `EachDamageHasItsMessage` | Every row of ruling 8 |
  | `TheLimitIsWorkedOutFromTheHeader` | 16,384 by 16,384 with little data: it ends early. The same with a transparent index: 536,870,912 bytes, over the limit |
  | `AHugeHeaderAllocatesNothing` | Both calls allocate under 1 MiB on their thread |
  | `ItIsWrittenAsAPalette` | `/Indexed` on `/DeviceRGB`, 8 bits, the table's bytes, and an `/SMask` of 8 bits only with transparency |
  | `ItScalesAsAPngDoes` | A PNG of the same palette, indices and `tRNS`: `Downsampled` to half gives the same bytes, colours and mask |
  | `ItCopiesWhatItNeeds` | Every byte of the caller's array is set to 0 after `Read`: `Decode` gives the same samples |
  | `ItHasNoSizeOrTurnOfItsOwn` | 96 pixels per inch, although its pixel aspect ratio is set; orientation 1; no profile |

- [ ] **Step 3: run.** Expected: with stubs, every test fails.
- [ ] **Step 4: build** rulings 4, 5, 6 and 8. The project is `Maviray.Pdf.Fonts.System`'s, with its own id, description and tags. It shares its internals with `Maviray.Pdf.Tests` and `Maviray.Pdf.Fuzz`, and keeps its internal types in the namespace `Maviray.Pdf.Imaging`. A code's string is written backwards from tables of prefixes, last pixels and lengths.
- [ ] **Step 5: run** `GifImageTests` and `TestImagesTests`. Expected: all pass. **Mutants:** the code width raised one code late, and the table cleared when it is full, each fail `EachKindMatchesPillow`; interlaced rows from row 0 in the second pass, the same; the first control extension kept, `TheLastControlExtensionBeforeTheImageCounts` fails; the mask not counted in the limit, `TheLimitIsWorkedOutFromTheHeader` fails.
- [ ] **Step 6: commit** `#250 read GIF files`.

### Task 3: BMP

**Files:**
- Create: `src/Maviray.Pdf.Images/BmpImage.cs`, `BmpHeader.cs`, `BmpRunLengths.cs`; `tests/Maviray.Pdf.Tests/Imaging/TestBmpBuilder.cs`, `BmpImageTests.cs`.

**Interfaces:**
- Consumes: `DecodedImage`, `SampleLayout`, `IccProfile.Check`, `Pillow.ReadRgba`.
- Produces:
  - `internal sealed class BmpImage : DecodedImage`, with `static BmpImage Read(byte[] file)`, for a file that starts with `BM`. Its layout is 1 channel of 1, 4 or 8 bits on a palette, or 3 of 8 bits with a mask of 0 or 8.
  - `TestBmpBuilder(int width, int height, int bits)`, with the fluent setters `Header(int length)`, `Palette(params (byte R, byte G, byte B)[] colours)`, `ColoursUsed(uint)`, `Masks(params uint[] masks)` (sets `BI_BITFIELDS`), `Compression(uint)`, `Values(params uint[] pixels)` (row by row from the top), `Data(params byte[] bytes)` (in place of rows), `TopDown()`, `Resolution(int x, int y)`, `Gap(int bytes)`, `Offset(uint)`, `Profile(byte[] profile, uint space = 0x4D424544)`, and `byte[] Build()`.

- [ ] **Step 1: the failing tests,** in `BmpImageTests`, compared as Task 2's.

  | Test | It checks |
  | --- | --- |
  | `EachKindMatchesPillow` | The five files, and the builder's: 1, 4 and 8 bits in each of the six headers; 5 colours of 8 bits; 24 bits in headers of 12, 40 and 124 bytes, and with a palette to skip; 32 bits without masks; 32 bits with alpha in headers of 56, 108 and 124 bytes, and with red first; rows from the top; a gap before the pixels; an offset of 0; a last row without padding; `RLE8` in runs and absolute; `RLE4` in both |
  | `OtherMasksAreScaledToTheNearest` | 5 bits: 3 gives 25; 6 bits: 10 gives 40; 4 bits: 1 gives 17; 2 bits: 1 gives 85; 1 bit: 1 gives 255; 10 bits: 512 gives 128. As 5-5-5, 5-6-5, 5-5-5-1, 4-4-4-4 and 10-10-10-2, and a red mask of 0 gives 0 |
  | `AlphaCountsOnlyWhereItMeansSomething` | Alphas of 0 throughout, and of 255 throughout: no mask. One of 0 among others: a mask. 5-5-5-1 and 4-4-4-4: a mask of 8 bits. 32 bits with an alpha mask and no `BI_BITFIELDS`: a mask |
  | `MasksThatDontCountAreIgnored` | 24 bits in a header of 124 bytes, without `BI_BITFIELDS`, its four masks filled in; 16 bits the same, its alpha mask 0xFF000000: opaque, and 8-8-8 and 5-5-5 |
  | `SkippedPixelsTakeTheFirstColour` | `RLE8` and `RLE4` with a delta, an early end of a line and an early end of the bitmap; and data that ends after the last pixel without an end code |
  | `ThePaletteIsWhatTheFileHolds` | 300 colours of 8 bits: the first 256; a 12-byte header with 5 colours before its pixels: 5; 16 colours at 4 bits when the header says 0 |
  | `TheProfileIsRead` | A Display P3 profile in a header of 124 bytes, on 24 bits and on a palette; a damaged one, ignored with its reason; a linked one, and calibrated colours, ignored without one |
  | `TheResolutionIsRead` | 5,669 and 2,835 a metre: 143.9926 and 72.009 an inch. One of 0: 96 for both |
  | `EachDamageHasItsMessage` | Every row of ruling 9, and its four refusals |
  | `TheLimitIsWorkedOutFromTheHeader` | 24 bits, 9,459 by 9,460: 268,446,420 bytes, over it. `RLE8`, 16,384 by 16,384, only an end code: read, all of the first colour |
  | `AHugeHeaderAllocatesNothing` | Both calls allocate under 1 MiB on their thread |
  | `ItIsWrittenAsItIsStored` | 1, 4 and 8 bits: `/Indexed` at that depth, the spare bits of a row 0. 24 bits: `/DeviceRGB` at 8 bits. A profile: `/ICCBased`, and a palette on it |
  | `ItCopiesWhatItNeeds` | As a GIF's, with run lengths and with a profile |
  | `ItScalesAsAPngDoes` | A palette, RGB, and RGB with alpha: the bytes of a PNG of the same pixels, scaled to half |

- [ ] **Step 2: run.** Expected: with stubs, every test fails.
- [ ] **Step 3: build** rulings 4, 5, 7 and 9.
- [ ] **Step 4: run** `BmpImageTests`. Expected: all pass. **Mutants:** the scaling cut off instead of rounded, `OtherMasksAreScaledToTheNearest` fails; alphas of 0 kept, `AlphaCountsOnlyWhereItMeansSomething` fails; the alpha mask read at 24 bits, `MasksThatDontCountAreIgnored` fails; absolute runs without their padding, `EachKindMatchesPillow` fails; rows from the bottom read from the top, the same.
- [ ] **Step 5: commit** `#250 read BMP files`.

### Task 4: `ImageFormats.Register`, and the package

**Files:**
- Create: `src/Maviray.Pdf/Imaging/ImageFormat.cs`; `src/Maviray.Pdf.Images/ImageFormats.cs`, `PublicApi.txt`; `tests/Maviray.Pdf.Tests/Imaging/ImageFormatsTests.cs`, `RegisteredImageFormats.cs` (the module initializer); `tests/Maviray.Pdf.Tests/AddOnAssemblyTests.cs`.
- Delete: `tests/Maviray.Pdf.Tests/FontsSystem/SystemFontsAssemblyTests.cs`, whose tests move to `AddOnAssemblyTests`.
- Modify: `src/Maviray.Pdf/Imaging/RasterImage.cs`; `src/Maviray.Pdf/Fluent/ContainerExtensions.cs` (the docs of both `Image` calls); `tests/Maviray.Pdf.Tests/Imaging/RasterImageTests.cs`, `Fluent/ImageTests.cs`, `Fluent/PublicApiTests.cs`, `FontsDefault/PackageTests.cs`; `.github/workflows/build.yml`, `publish-nuget.yml`; `docs/versions-and-packages.md`.

**Interfaces:**
- Consumes: `GifImage.Read`, `BmpImage.Read`.
- Produces:
  - `internal sealed class ImageFormat`, with `static ImageFormat WebP`, `Gif`, `Bmp` and `Tiff`; `string Name`; `Func<byte[], RasterImage>? Reader { get; set; }`; `static ImageFormat? Of(ReadOnlySpan<byte> file)`; and `static NotSupportedException Unknown()`, by ruling 2.
  - `public static class ImageFormats`, with `public static void Register()`.

- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `ImageFormatsTests.WithoutThePackageTheErrorNamesIt` | In a second copy of the core: ruling 2's first message for a file of each signature, BigTIFF's too; the second for `[]` and for a HEIC's start; a JPEG and a PNG read |
  | `ImageFormatsTests.RegisteringTwiceOrTogetherIsHarmless` | In a second copy of the core and the package, eight threads behind a barrier each register twice and read a GIF: all read it |
  | `ImageFormatsTests.ImageTakesEachFormat` | `Image(bytes)` and `Image(path)`, with each `ImageFit`, for a GIF and a BMP. qpdf passes the document, and `pdfimages -list` gives each image's size, `index` or `rgb`, its bits, `image` as its encoding, and its soft mask |
  | `ImageFormatsTests.OneFileIsWrittenOnce` | One GIF drawn three times on two pages is one image, and `DownsampleImages(72)` writes it once, scaled, with no diagnostic |
  | `RasterImageTests.ItKnowsTheFormatBySignature` | Ruling 2's third message for an unknown file; `GifImage` and `BmpImage` for theirs; a GIF cut to 5 bytes is unknown |
  | `ImageTests.ItChecksItsArguments` | A HEIC's start in place of the GIF's |
  | `AddOnAssemblyTests` | For both packages: no reference but the core and the runtime, no registry, process or interop, no native code, trimmable. The core's friends are `Maviray.Pdf.Fuzz`, `Maviray.Pdf.Images` and `Maviray.Pdf.Tests` |
  | `PackageTests.ThePackagesPack` | `Maviray.Pdf.Images` holds its DLL, its XML docs, the README, the licence and the notices, and depends on `Maviray.Pdf` at `[version]` only |
  | `PublicApiTests` | `Maviray.Pdf.Images` matches its listing |

- [ ] **Step 2: run.** Expected: they don't build, then fail against stubs.
- [ ] **Step 3: build** rulings 1 to 3. `RasterImage.Read` tries PNG, JPEG, then `ImageFormat.Of`. The docs of `Image` say that the package adds formats, how, and what it refuses.
- [ ] **Step 4: the lists of packages:** `build.yml`'s check of the XML docs, `publish-nuget.yml`'s comment, and the versions page, which says five packages. Expected: `actionlint` finds only the unknown label `ubuntu-26.04`, as on `develop`.
- [ ] **Step 5: run** the classes above, then the suite and the gates. Expected: all pass, and every file matches with the package registered. **Mutants:** `Register` without BMP, `ImageTakesEachFormat` fails; the core's message without the package's name, `WithoutThePackageTheErrorNamesIt` fails.
- [ ] **Step 6: commit** `#250 let Image take the formats of Maviray.Pdf.Images`.

### Task 5: Damage, time and the fuzz targets

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Imaging/DamagedGifTests.cs`, `DamagedBmpTests.cs`, `GifTimingTests.cs`; seeds in `tests/Maviray.Pdf.Tests/Fuzz/Corpus/gif/` and `bmp/`.
- Modify: `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`, `Program.cs`, `Maviray.Pdf.Fuzz.csproj`; `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs`, `FuzzCorpusTests.cs`; `.github/workflows/fuzz.yml`; `docs/qa/guides/fuzzing.md`.

- [ ] **Step 1: the tests.**

  | Test | It checks |
  | --- | --- |
  | `DamagedGifTests` | Four files under 300 bytes: plain; transparent and interlaced; a local table with a frame inside its canvas; two frames with extensions. Every truncation and every byte set to 0x00, 0x7F, 0x80 and 0xFF reads, or throws one of the two exceptions, and nothing else. What reads is written as it is and with `DownsampleImages`, within ruling 10's sizes; qpdf parses every 50th |
  | `DamagedBmpTests` | The same for six: 4 bits; `RLE8`; `RLE4`; 16 bits with masks; 32 bits with alpha; 24 bits with a profile |
  | `GifTimingTests.AnImageAtTheLimitReadsInTenSeconds` | 16,384 by 16,384 of one colour, its code table kept full. In `TimingCollection`, Release only |
  | `FuzzTargetsTests.EachTargetAcceptsItsKind` and `EachTargetRefusesTheStartOfAFile` | The names `font`, `jpeg`, `png`, `gif` and `bmp`, and the new two |
  | `FuzzTargetsTests.AHugeImageIsReadAndNotWritten` | An `RLE8` BMP of 16,384 by 16,384 is accepted, and allocates under 1 MiB |

- [ ] **Step 2: run.** Expected: the fuzz tests fail, for the unknown targets. The damage and timing tests may pass at once, since they check Tasks 2 and 3 from outside, so mutants show that they can fail: the bounds check of a GIF's local table left out, `DamagedGifTests` fails; a run length written without its check against the row's end, `DamagedBmpTests` fails.
- [ ] **Step 3: the targets.** `gif` and `bmp` register the package, read the file, check its profile, and write it by ruling 10. A scaled one raises no `ImageNotDownsampled`.
- [ ] **Step 4: the workflow:** the two targets in the matrix, `src/Maviray.Pdf.Images/**` in the paths, and both DLLs instrumented.
- [ ] **Step 5: the seeds:** the damage tests' ten files as `seed-<kind>`, `texture-transparent.gif`, and `texture-palette.bmp`, written with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`. Expected: only twelve files are added, each under 4 KB.
- [ ] **Step 6: the fuzzing guide:** the two targets, the package, ruling 10's sizes and the seeds.
- [ ] **Step 7: run** the classes, `FuzzCorpusTests`, the suite, the gates, and the solution's Release build. Expected: all pass; every file matches; no warning. The largest files of ruling 10 are timed, and the times ledgered. The fuzzer itself runs only in CI, since this machine's antivirus removes the harness.
- [ ] **Step 8: commit** `#250 fuzz the GIF and BMP readers`.

### Task 6: The records

**Files:** Create `docs/releases/0.14.0/execution-logs/<date>-issue-250-images-package.md`. Modify `docs/releases/0.14.0/README.md`.

- [ ] **Step 1: the log,** in #234's form: each task's red and green runs and mutants; what differs from Pillow, and why; the times; the seeds; each ruling made while building; the suite's count and the gates.
- [ ] **Step 2: the index.** The spec's row says that it was approved and merged in #249 as `f736fcb`, with the two runs of `scratchpad/p249-ci-record.md`. A row for #250, "P4.10 The images package, GIF and BMP", says "In review", with links to this plan and its log.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: all pass. Then commit `#250 record the images package`, with this plan.
- [ ] **Step 4: CI.** The pull request changes `src`, the harness, the corpus and the workflows, so Build and Fuzz both run. Expected: Build passes with five packages, CI's Pillow 12.1.1 agreeing on every kind; the guard is within its ceilings; every gate file keeps its hash; and Fuzz passes for its five targets.
