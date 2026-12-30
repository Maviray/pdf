# P4.14 TIFF, fax and JPEG: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Image` and `Tiff` take fax and JPEG pages. Their data goes into the PDF as it is wherever every viewer reads it there, and any other page is decoded and written again (TF-04, TF-05).

**Architecture:**
- **Two more kinds of `TiffData`,** one for fax and one for JPEG, give a strip's pixels as rows. So strips, tiles, planes, alphas and white as 0 come from `TiffPixels`, as they do now.
- **`TiffImage` gets three subclasses,** which differ in how they are written: a fax page, a JPEG page that goes in unchanged, and a JPEG page that is decoded. The last shares its JPEG with a soft mask with the lossy WebP.
- **The core's JPEG code is reused:** its reader learns to leave out every marker that is only metadata, its decoder to take the colours from the caller, and its scaling to give the bare JPEG.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; Pillow 13.0.0 on Windows and 12.1.1 in CI; qpdf, veraPDF and poppler's `pdfimages`; SharpFuzz and libFuzzer in CI.

**Spec:** [P4 image formats](../specs/2026-12-27-p4-image-formats-design.md): IF-02 to IF-05, TF-02 to TF-05, RG-01, and P4.14's row under Work items.

## Global Constraints

- **A document that draws only JPEG and PNG files doesn't change by a byte** (RG-01). The eighteen gate files and the twenty with object streams keep their hashes, and the allocation guard its ceilings. A lossy WebP's bytes don't change either.
- **The public API doesn't change,** only its docs. Every new type is internal, in the namespace `Maviray.Pdf.Imaging`.
- **No package gains a dependency.** Integers only, so the output is the same on every platform.
- **Clean-room:** the text of ITU-T T.4, T.6 and T.81, of TIFF 6.0, and of Adobe's TIFF Technical Note 2 only. Pillow, libtiff, tifffile and the PDF viewers are run only as outside checks, and no reader's code is read.
- **The process rules hold:** one type per file, no partial types; tests first; `TreatWarningsAsErrors`; XML docs as the surrounding code has them; a test's added lines stay ASCII.
- **Tests run** through `scratchpad/p253`'s scripts, pointed at `scratchpad/w254`. The classes that use Pillow also run with 12.1.1 before a push.
- **The baseline** is #253's: 6,523 tests, 6,521 passed and 2 skipped on Windows; 6,549 in CI. Task 1 runs it first.
- **Each task ends with one commit,** `#254 <summary>`. The records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## What was measured while planning

A throwaway fax decoder and encoder were written from the standards. PDFs of one image each were shown in four viewers: PDFium, poppler, MuPDF and pdf.js. The real files are 506 test pictures of other image libraries, which aren't committed.

**Fax:**

| Measured | Result |
| --- | --- |
| 70 real fax pages, decoded | 66 give libtiff's pixels. Two are damaged on purpose. The other two are below |
| `testfax4.tiff` | Damaged: PDFium, poppler and MuPDF go wrong at the row where the decoder does. Only libtiff recovers |
| `g3aoe.tif`, from a fax server | Its all-black rows lack their last code, for a run of 0 (ruling 2). No viewer shows its data right |
| The 57 of them that decode and are in one strip, their data unchanged in a PDF | All four viewers show 56 right, whether the data is whole or cut after its last row. The other says that it ends before its last row, and three viewers get it wrong |
| Group 4 data with a side over 65,535 pixels | PDFium and pdf.js show it wrong. The same pixels without fax compression are right in all four |
| Fax data under a palette | poppler's `pdfimages` gives wrong colours |
| The Group 4 encoder against libtiff's | The same bytes for 50 of 50 pictures, 1 to 5,200 pixels wide |

**JPEG:**

| Measured | Result |
| --- | --- |
| 35 real JPEG pages | 4 are lossless, and refused. 10 can go in as one strip, and 12 joined. 9 must be decoded: 7 in several tiles, one with different tables in each strip, one with an alpha |
| Their strips | Each ends with its end marker and has exactly the size that the page's fields give |
| RGB with the component ids 0, 1, 2 or 1, 2, 3 | Right in all four viewers with `/ColorTransform 0`, without an Adobe marker |
| YCbCr with the ids `R`, `G`, `B` | MuPDF takes it for RGB, whatever `/ColorTransform` says |
| CMYK | Not inverted in any viewer, with an Adobe marker or without. Photoshop's page, which has one, isn't inverted either |
| Strips joined by restart markers | Right in all four viewers. With coarser chroma, the pixels beside a joint differ slightly, as viewers smooth chroma across it |

## Rulings made while planning

Where a ruling could reasonably have gone the other way, it says what it costs if it is wrong.

1. **A fax page** has compression 2, 3 or 4, one channel of 1 bit, and photometric 0, 1 or 3. Where `FillOrder` is 2, each byte's bits are turned round when the strips are copied, so everything after that sees one order. Of `T4Options` only bit 0 counts, two dimensions. The other bits, and `T6Options`, only allow what the data itself shows.
2. **How fax data is read:**
   - **Compression 2:** each row starts at a byte. **3 in one dimension:** an end-of-line code before a row is passed over with its fill, and may be missing. **3 in two:** each row needs one, with its tag bit. **4:** T.6.
   - **A row** must come to exactly the strip's width. Otherwise its code is wrong, which is damage.
   - **An end that the data states,** before the last row, leaves the missing rows white, as TIFF 6.0 has it: T.6's end of block, or two end-of-line codes in a row in Group 3. Data that only stops is damage.
   - **A row of make-up codes alone** that reaches the width is whole when an end-of-line code follows.
   - **The uncompressed mode** is refused where its code comes up: `0000001111` in two dimensions and `000000001111` in one.
   - **What follows the last row** is ignored.

   *If wrong:* a file that only libtiff can recover is refused, and the message names the row.
3. **A byte count of 0,** or none, in a fax page of one strip: the strip reaches to the end of the file. One real file is so.
4. **A fax page keeps its data** when it is in one strip or tile of the page's width, neither side is over 65,535, it has no palette, and every row is plain: no stated end before the last, no missing code, and no run of 0 but the white one that starts a row. What is kept ends with the last byte that a row uses. Its dictionary has `/Filter /CCITTFaxDecode` and `/DecodeParms`:

   | Compression | `/K` | Beside it |
   | --- | --- | --- |
   | 2 | 0 | `/EncodedByteAlign true` |
   | 3, in one dimension | 0 | |
   | 3, in two | 4 | |
   | 4 | -1 | |

   Each has `/Columns`, `/Rows` and `/EndOfBlock false`, and with black as 0 also `/BlackIs1 true`.
5. **Any other fax page** is coded again as one Group 4 image: `/K -1`, `/Columns`, `/Rows`, and the end of block. With a side over 65,535, or a palette, it is written as its pixels instead, without fax compression, as an uncompressed page is.

   *If wrong:* such a page takes more room than it could. The alternative is one that PDFium and pdf.js show wrong.
6. **A JPEG page** has 8 bits a channel, and photometric 0, 1, 2, 5 or 6. YCbCr has its three channels together and no other. New messages, each `The TIFF has ` and then `, which the library doesn't read.`:

   | What | Between them |
   | --- | --- |
   | Fax with more than one bit a pixel | `fax data with {n} channels of {b} bits` |
   | The uncompressed mode | `fax data in the uncompressed mode` |
   | Another depth in a JPEG | `{b} bits a channel in a JPEG` |
   | A palette in a JPEG | `a palette in a JPEG` |
   | YCbCr in planes, or with more channels | `YCbCr in planes or with other channels` |

   `FillOrder` 2 stays refused outside fax. `YCbCrCoefficients`, `YCbCrSubSampling` and `ReferenceBlackWhite` aren't read: the JPEG's own sampling and JFIF's conversion hold, as for a JPEG file.
7. **Each strip or tile** is read as a JPEG file of its own, with the page's `JPEGTables` before its segments. Metadata is dropped from both, and nothing in it decides the colours, as Technical Note 2 asks. The JPEG must have the page's channels, or 1 in planes; the strip's or tile's width; and a height from the rows that the page needs of it to the ones that the fields give. More than 8,192 bytes of tables are damage, so that a page of many tiles can't have a long list read again for each. Twelve tables, all that a JPEG can have, take under 2,800.
8. **A JPEG page goes in unchanged** when it has no alpha and no dropped channel, isn't in planes, isn't YCbCr with the ids `R`, `G`, `B`, and:
   - it is one strip or tile, whose JPEG has exactly the page's size. Any kind that IM-02 accepts will do; or
   - it is in strips that TF-05 lets join. "The same tables and sampling" means that all bytes before the scan's data are equal but for the height. The scan's data may hold no marker, so there is one scan and no restart. The height is then the page's, and a restart interval of one strip goes before the scan.

   *If wrong:* strips whose equal tables come in another order are decoded and compressed again. No real file is so.
9. **What it is written with:** `/DCTDecode`; for RGB `/ColorTransform 0`, and nothing for the others, as IM-05 has it; for grey with white as 0 `/Decode [1 0]`. CMYK has no `/Decode`. `DownsampleImages` scales it as it scales a JPEG file, with `ExactPixels` or without, and reports it when its data turns out to be damaged.
10. **Any other JPEG page** is decoded, and written as a JPEG of quality 90 with its alpha as a soft mask. A YCbCr page keeps its chroma as fine as its first strip has it, and an RGB page as fine as its luma. With `ExactPixels`, or with a side over 65,535, it is written without loss, as every other TIFF is.

    *If wrong:* a page in tiles loses a little quality. That is what the spec says, and `ExactPixels` avoids it.
11. **The limit** of 256 MiB counts a fax page at 1 bit a pixel. A JPEG page is held to it only once it has to be decoded. Before that it has at most 65,535 pixels a side, together and not in planes. Any other is held to it from its fields, as now.
12. **A page's digest** also covers `T4Options` and `JPEGTables`. The strips are hashed with their bits already turned.
13. **What counts as damage,** beside #253's ruling 9, after `The TIFF is damaged: ` and before a full stop:

    | What is wrong | Problem |
    | --- | --- |
    | A wrong fax code, or a row that isn't as long as it should be | `its strip {n} has a wrong code in row {r}` |
    | `JPEGTables` that aren't a list of tables, or too long | `its JPEGTables hold no list of tables`; `its JPEGTables hold {n} bytes of tables, more than a JPEG has` |
    | A strip that doesn't start as a JPEG does | `its strip {n} isn't a JPEG` |
    | Ruling 7's sizes | `its strip {n} is a JPEG of {w} by {h} pixels, not {w} by {h}`; `its strip {n} is a JPEG of {n} channels, not {m}` |

    A strip's own JPEG that is damaged, or of a kind that IM-02 refuses, keeps the JPEG's message and its exception: `The TIFF's strip {n} can't be read. The JPEG is damaged: ...`. With tiles, `tile` stands for `strip`. Rows count from 1, in their strip.

## Review Focus

1. **A 60-page scan in Group 4, one strip a page:** a PDF about as large as the TIFF, black on white, sharp (Task 2: `AScanTakesNoMoreRoomThanItsFile`).
2. **Pages from a fax machine or server:** bits in the other order, no end code, an end before the last row, pixels that aren't square. Upright, black on white, in their true proportions (Task 1: `EachFaxKindGivesItsPixels`; Task 2: `APageFromAFaxMachineIsDrawnInItsProportions`).
3. **A photo from an image program or a scanner, compressed as JPEG:** its own colours, whatever its markers say, and no quality lost where its data can stay (Task 4: `TheTagDecidesTheColours`, `TheCompressedDataIsTheFiles`).
4. **A page in JPEG tiles:** no seam where the tiles meet, as it is and scaled (Task 3: `TilesMeetWithoutASeam`).
5. **A fax page damaged on the way:** refused, and the message says in which strip and row. Never half a page (Task 1: `EachDamageHasItsMessage`; Task 5: `DamagedTiffTests`).

---

### Task 1: `Image` reads fax pages

**Files:**
- Create: `src/Maviray.Pdf.Images/FaxCodes.cs`, `TiffFaxData.cs`; `tests/Maviray.Pdf.Tests/Imaging/TestFaxEncoder.cs`, `FaxCodesTests.cs`, `TiffFaxDataTests.cs`.
- Modify: `src/Maviray.Pdf.Images/TiffPage.cs`, `TiffTag.cs`, `TiffData.cs`, `TiffImage.cs`, `TiffPixels.cs`; `tests/Maviray.Pdf.Tests/Imaging/TestTiffBuilder.cs`, `TiffPageTests.cs`.

**Interfaces:**
- Produces:
  - `internal static class FaxCodes`: T.4's and T.6's codes once, for the decoder and the encoder. `static int FindRun(bool black, int bits, out int length)`, the run of the code that the next 13 bits start with, or -1; `static FaxMode FindMode(int bits, out int length)`, from the next 7; `static (int Bits, int Length) Run(bool black, int run)`, for 0 to 63 and each make-up length to 2,560. `internal enum FaxMode` has T.6's nine modes and `None`.
  - `TiffPage`: the constants `Huffman` = 2, `Group3` = 3 and `Group4` = 4; `bool IsFax`, `HasTurnedBits` and `IsTwoDimensional`.
  - `static TiffData TiffData.For(TiffPage page)`, beside the one that takes a compression.
  - `internal sealed class TiffFaxData(TiffPage page) : TiffData`. `Read` fills whole rows, white as 0. After a strip, `bool IsPlain` and `int Used`, the bytes that its rows use.
  - `TestTiffBuilder.Fax(int compression, bool twoDimensional = false, bool fill = false, bool lineEnds = true, bool ends = true, bool turned = false)`.

- [ ] **Step 0: the baseline,** the whole suite and the gates. Expected: as under Global Constraints. The count is ledgered.
- [ ] **Step 1: the failing tests.** `TestFaxEncoder` writes all four kinds from rows, with a table of codes of its own, as T.4 prints them.

  | Test | It checks |
  | --- | --- |
  | `FaxCodesTests.EachCodeIsTheStandards` | Every run and mode, both ways, against the test's table; what starts with no code |
  | `TiffFaxDataTests.EachFaxKindGivesItsPixels` | Each kind, with and without fill, line ends and end codes, in both bit orders, times photometric 0 and 1, times one strip, strips of 7 rows and tiles of 16 by 32, at widths of 1, 7, 8, 9, 217, 1,728, 2,561 and 5,200: white, black, noise, text, a line that ends at the last pixel |
  | `EachFileMatchesPillow` | Each kind as Pillow writes it, read back |
  | `AStatedEndLeavesTheRestWhite` | T.6's end of block and Group 3's two line ends, before the first, a middle and the last row |
  | `ARowMayLackItsLastCode` | An all-black row of 1,728 pixels in Group 3, followed by a line end, and by something else |
  | `TheUncompressedModeIsRefused` | In one dimension and in two; `T4Options` and `T6Options` that only allow it |
  | `EachDamageHasItsMessage` | A row a pixel too long, and one that is short at a line end; a change to the left of the last one; no such code; a two-dimensional row without its line end; each kind cut at every byte |
  | `TiffPageTests.AFaxPagesFieldsAreRead` | Rulings 1 and 3, and the message for 2 channels, 8 bits and photometric 2 |
- [ ] **Step 2: run.** Expected: with stubs, every new test fails.
- [ ] **Step 3: build** rulings 1 to 3. A row is a list of the places where its colour changes. The next one of the row above is looked for from the last one found, so a row costs no more than its own changes and those above it.
- [ ] **Step 4: run** the classes, with both versions of Pillow. Expected: all pass. **Mutants:** the place above looked for one pixel too far left, `EachFaxKindGivesItsPixels` fails; the white rest left as the last row, `AStatedEndLeavesTheRestWhite` fails; a row's length not checked, `EachDamageHasItsMessage` fails.
- [ ] **Step 5: commit** `#254 read a TIFF's fax pages`.

### Task 2: Fax pages are written as fax

**Files:**
- Create: `src/Maviray.Pdf.Images/Group4Encoder.cs`, `TiffSource.cs`, `TiffFaxImage.cs`; `tests/Maviray.Pdf.Tests/Imaging/Group4EncoderTests.cs`, `TiffFaxImageTests.cs`; `texture-group4.tif` (one strip) and `texture-group3.tif` (two-dimensional, in strips) in `tests/Maviray.Pdf.Tests/Imaging/Images/`.
- Modify: `src/Maviray.Pdf.Images/TiffImage.cs`; `tests/Maviray.Pdf.Tests/Imaging/Images/make_images.py`, `TestImagesTests.cs`.

**Interfaces:**
- Consumes: `FaxCodes`; `TiffFaxData`'s `IsPlain` and `Used`.
- Produces:
  - `internal static class Group4Encoder`: `static byte[] Encode(ReadOnlySpan<byte> rows, int width, int height)`. The rows are packed, 0 is black, and the end of block follows the last.
  - `internal sealed record TiffSource`: what every TIFF image is made of, `TiffPage Page`, `ReadOnlyMemory<byte>[] Segments`, `TiffPixels Pixels`, `SampleLayout Layout`, `string Digest`, `int PagesLeftOut`, `string FileDigest`.
  - `TiffImage` is no longer sealed: `protected TiffImage(TiffSource source)`. `Read` still returns a `TiffImage`, of the subclass that fits.
  - `internal sealed class TiffFaxImage(TiffSource source, ReadOnlyMemory<byte>? kept) : TiffImage`.

- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `Group4EncoderTests.ItGivesLibtiffsBytes` | 50 pictures, 1 to 5,200 pixels wide: the bytes that Pillow's libtiff writes |
  | `ItDecodesToItsPixels` | The same pictures, and sides of 65,535, through `TiffFaxData` |
  | `TiffFaxImageTests.APageInOneStripKeepsItsData` | Each kind, both photometrics and bit orders: ruling 4's dictionary, and the file's bytes up to the last row's, turned where they have to be |
  | `EveryOtherPageIsCodedAgain` | Strips, tiles, one tile wider than the page, a stated early end, a missing last code, a run of 0 inside a row: `/K -1`, and the pixels that `pdfimages` reads back |
  | `ALargePageIsWrittenAsItsPixels` | 64 by 65,535 and by 65,536, 65,536 by 16, and a palette: ruling 5 |
  | `APageFromAFaxMachineIsDrawnInItsProportions` | 204 by 98 pixels to the inch, bits turned, no end code: the size on the page, and the pixels |
  | `AScanTakesNoMoreRoomThanItsFile` | 60 pages of text in Group 4, drawn with `Tiff`: the PDF is at most 2 KB a page larger than the file |
  | `AScanIsScaledOnlyWhereThatIsSmaller` | IF-05: a page of text stays as it is; a page of noise becomes grey |
  | `PdfATakesFaxPages` | veraPDF passes both PDF/A levels, with a profile and without |
  | `WhatTellsTwoPagesApart` | `T4Options` alone makes two images; the two bit orders of one page make one |
- [ ] **Step 2: run.** Expected: with stubs, they fail.
- [ ] **Step 3: build** rulings 4, 5 and 12. The encoder finds a colour's end by words, not by bits.
- [ ] **Step 4: run** the classes, the suite and the gates. Expected: all pass, and every file matches. **Mutants:** `/BlackIs1` left out, a tile wider than the page kept, and the early end kept, each fail their test; the vertical modes held to 2 in place of 3, `ItGivesLibtiffsBytes` fails.
- [ ] **Step 5: the viewers,** by a throwaway program: the library's PDFs of the 70 real pages in all four. Expected: every page that is read shows libtiff's pixels, but `g3aoe.tif`, whose first row libtiff leaves out. This isn't committed.
- [ ] **Step 6: commit** `#254 write a TIFF's fax pages as fax`.

### Task 3: `Image` reads JPEG pages

**Files:**
- Create: `src/Maviray.Pdf.Images/TiffJpegTables.cs`, `TiffJpegData.cs`, `TiffLossyImage.cs`, `LossyStreams.cs`; `tests/Maviray.Pdf.Tests/Imaging/TiffJpegDataTests.cs`, `TiffLossyImageTests.cs`, `TestTiffJpegs.cs`; `texture-jpeg.tif` (YCbCr in strips) and `texture-jpeg-cmyk.tif` among the images.
- Modify: `src/Maviray.Pdf/Imaging/JpegImage.cs`, `JpegDecoder.cs`; `src/Maviray.Pdf.Images/TiffPage.cs`, `TiffTag.cs`, `TiffColours.cs`, `TiffData.cs`, `TiffImage.cs`, `LossyWebPImage.cs`, `ImageFormats.cs`, `TiffFile.cs`, `Maviray.Pdf.Images.csproj`; `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`, `SettingsBuilder.cs`.

**Interfaces:**
- Produces:
  - In the core: `static JpegImage JpegImage.WithoutMetadata(byte[] file)`, as `Read`, but the JFIF and Adobe markers are left out of `Data` and decide nothing. `JpegDecoder.Decode(JpegImage image, out string? problem, long beside = 0, JpegColours? colours = null)`, with the image's own colours for null.
  - `TiffColours.YCbCr` = 6. `ReadOnlyMemory<byte> TiffPage.JpegTables`, the tables' segments alone, from `TiffJpegTables.Read`; `long TiffPage.StoredRows`, the height of a strip or tile as its field gives it.
  - `internal sealed class TiffJpegData(TiffPage page) : TiffData`, with `static JpegImage Jpeg(TiffPage page, ReadOnlyMemory<byte> data, int segment)`, which checks ruling 7.
  - `internal static class LossyStreams`: `Quality` = 90; `bool Fits(int width, int height)`; `ImageStreams Of(int width, int height, PdfObject colourSpace, byte[] jpeg, byte[]? mask)`; and `Scaled`, what `LossyWebPImage.Downsampled` does now, for 1, 3 or 4 channels.
  - `internal sealed class TiffLossyImage(TiffSource source, bool isExact = false) : TiffImage`. Until Task 4 every JPEG page is one.
  - `TestTiffJpegs`: a page's strips or tiles as JPEGs, from samples, with the tables in each or shared, by component ids, sampling and markers.

- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `TiffJpegDataTests.EachKindGivesItsPixels` | Grey with either as 0, RGB, CMYK and YCbCr at each sampling, times tables shared, own and both, times one strip, strips and tiles, times both byte orders: the samples that `JpegDecoder` gives for each strip by itself, in their places. RGB in planes; RGB with an alpha |
  | `EachFileMatchesPillow` | The two images, within 1 of Pillow |
  | `MarkersDontDecideTheColours` | Each photometric with a JFIF marker, and with an Adobe marker of transform 0, 1 and 2, in the strip and in `JPEGTables` |
  | `EachRefusalNamesItsKind` | Ruling 6's rows; a lossless, an arithmetic-coded and a 12-bit strip, with the JPEG's own message |
  | `EachDamageHasItsMessage` | Ruling 13's rows, with `strip` and with `tile`; a strip cut at every byte |
  | `ALongListOfTablesIsRefused` | 8,192 bytes and 8,193; the same with metadata between them, which doesn't count |
  | `TiffLossyImageTests.ItIsWrittenAsAJpeg` | Quality 90; the chroma of ruling 10; no `/Decode` for CMYK; within a mean of 3 of the file's pixels; the alpha as a soft mask |
  | `TilesMeetWithoutASeam` | A gradient in tiles, as it is and scaled: beside a joint, neighbours differ by no more than elsewhere |
  | `ExactPixelsKeepsItsSamples` | The samples of `Decode`, as it is and scaled; off again; a side of 65,536 without it |
  | `LossyWebPImageTests` | Unchanged, and passing: the WebP's bytes are the ones of `develop` |
- [ ] **Step 2: run.** Expected: with stubs, the new ones fail.
- [ ] **Step 3: build** rulings 6, 7 and 10. `LossyStreams` is taken out of `LossyWebPImage` first, with its tests green before and after.
- [ ] **Step 4: the texts:** the docs of `Register`, `ExactPixels`, `Image` and `Tiff`, and the package's description, name fax and JPEG pages as read, and what is still refused.
- [ ] **Step 5: run** the classes with both versions of Pillow, `PackageTests`, `PublicApiTests`, the suite and the gates. Expected: all pass, and every file matches. **Mutants:** the Adobe marker left to decide, `MarkersDontDecideTheColours` fails; the tables after the strip's own, `EachKindGivesItsPixels` fails for tables in both places; the JPEG's width not checked, `EachDamageHasItsMessage` fails.
- [ ] **Step 6: commit** `#254 read a TIFF's JPEG pages`.

### Task 4: JPEG pages go in unchanged

**Files:**
- Create: `src/Maviray.Pdf.Images/TiffWholeJpeg.cs`, `TiffJpegImage.cs`; `tests/Maviray.Pdf.Tests/Imaging/TiffJpegImageTests.cs`.
- Modify: `src/Maviray.Pdf/Imaging/JpegImage.cs`; `src/Maviray.Pdf.Images/TiffPage.cs`, `TiffImage.cs`.

**Interfaces:**
- Consumes: `TiffJpegData.Jpeg`, `TiffSource`.
- Produces:
  - In the core: `byte[]? JpegImage.Scaled(int width, int height, int quality, JpegColours colours, out string? problem)`, which `Downsampled` calls and wraps.
  - `internal static class TiffWholeJpeg`: `static JpegImage? Of(TiffPage page, ReadOnlyMemory<byte>[] segments)`, the page's one JPEG by ruling 8, or null.
  - `internal sealed class TiffJpegImage(TiffSource source, JpegImage jpeg) : TiffImage`, with `JpegImage Jpeg`.
  - `UInt128 TiffPage.DecodedBytes`, for the limit of ruling 11.

- [ ] **Step 1: the failing tests,** in `TiffJpegImageTests`.

  | Test | It checks |
  | --- | --- |
  | `TheCompressedDataIsTheFiles` | One strip and one tile: baseline, extended, progressive, with restarts. The scans are the file's byte for byte; no marker of metadata is left; `pdfimages -j` gives a JPEG that Pillow reads |
  | `StripsAreJoined` | Strips of 1, 2 and 9, at each sampling: the scans' data in order, restart markers 0 to 7 and round again, the interval, the page's height. The pixels equal the strips' decoded by themselves, for 4:4:4 and grey exactly, and within 2 rows of a joint otherwise |
  | `EveryConditionCounts` | TF-05's conditions and ruling 8's, each broken alone: decoded instead. Each just met: joined. 65,535 MCUs a strip and 65,536; an extra channel; planes; tiles |
  | `TheTagDecidesTheColours` | Grey with either as 0, RGB, CMYK and YCbCr, with ids 0-1-2, 1-2-3 and `RGB`, and each marker: ruling 9's dictionary, and the colours that `pdfimages` gives. YCbCr with the ids `RGB` is decoded |
  | `ItScalesAsAJpegDoes` | The same data as a JPEG file and as a page: the same scaled bytes, with `ExactPixels` and without; CMYK and white as 0 too |
  | `DamageShowsOnlyWhenItIsScaled` | A wrong code in the data: drawn as it is, and `ImageNotDownsampled` with the reason when scaled |
  | `TheLimitCountsOnlyWhatIsDecoded` | 20,000 by 20,000 in one strip and joined are read; in tiles refused, by its fields; each allocates no more than its data takes |
  | `PdfATakesJpegPages` | RGB, grey and YCbCr pass veraPDF; CMYK is refused without a profile, and the message names a TIFF |
- [ ] **Step 2: run.** Expected: with stubs, they fail, since every page is still decoded.
- [ ] **Step 3: build** rulings 8, 9 and 11. `Scaled` is taken out of `Downsampled` first, with the JPEG tests green before and after.
- [ ] **Step 4: run** the class, every JPEG class, the suite and the gates. Expected: all pass, and every file matches. **Mutants:** a restart marker's number not started again after 7, the interval worked out for one row of MCUs, grey's sampling taken into its MCU, and the height left as the first strip's, each fail `StripsAreJoined`; the header's comparison left out, `EveryConditionCounts` fails.
- [ ] **Step 5: the viewers,** by a throwaway program: the library's PDFs of the 31 real pages in all four, against libtiff's pixels. Expected: the right colours everywhere, and no page but the 9 is decoded. This isn't committed.
- [ ] **Step 6: commit** `#254 keep a TIFF's JPEG data`.

### Task 5: Damage, time and the fuzz target

**Files:**
- Modify: `tests/Maviray.Pdf.Tests/Imaging/DamagedTiffTests.cs`, `TiffTimingTests.cs`; `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`; `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs`, `FuzzCorpusTests.cs`; `docs/qa/guides/fuzzing.md`.
- Create: seeds in `tests/Maviray.Pdf.Tests/Fuzz/Corpus/tiff/`.

- [ ] **Step 1: the tests.**

  | Test | It checks |
  | --- | --- |
  | `DamagedTiffTests` | Six more files, each under 1 KB: `huffman`; `group 3, two dimensions, turned`; `group 4, strips`; `jpeg, one strip`; `jpeg, joined`; `jpeg, tiles, alpha`. Every truncation, and every byte set to 0x00, 0x7F, 0x80 and 0xFF, by `DamageCheck` |
  | `TiffTimingTests.TheLargestPagesAreRead` | Three more: Group 4 of 46,336 by 46,336 in strips of 64 rows, with a change of colour in about every 50 pixels; YCbCr of 9,456 by 9,456 in JPEG tiles of 16 by 16, and in one tile. Each read in 10 seconds and written in 30 |
  | `ALongListOfChangesTakesTimeByItsLength` | Rows of single pixels, each followed by a white one, in 2 MB of Group 4: under a second |
  | `FuzzTargetsTests` | Each new kind accepted, and a damaged one refused; a kept JPEG page with wrong data is accepted, and reported when it is scaled |
- [ ] **Step 2: run.** Expected: the fuzz tests fail. The others may pass at once, since they check Tasks 1 to 4 from outside, so mutants show that they can fail: a code past the data's end not checked fails `DamagedTiffTests`; the place above looked for from the row's start fails `ALongListOfChangesTakesTimeByItsLength`.
- [ ] **Step 3: the target.** `tiff` writes a `TiffLossyImage` with exact pixels too, and checks a `TiffJpegImage`'s diagnostics against what its decoder says, as it does for a JPEG file.
- [ ] **Step 4: the seeds:** the six files and `texture-group4.tif`, written with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`. Expected: only seven files are added. The fuzzing guide names them.
- [ ] **Step 5: run** the classes, `FuzzCorpusTests`, the suite, the gates, and the solution's Release build. Expected: all pass; every file matches; no warning. `FuzzTargets.Run` also takes a few minutes of random changes to the seeds in a throwaway program, since the fuzzer itself runs only in CI. All 506 real files are read once more: nothing but the documented exceptions, and libtiff's pixels where it reads them too.
- [ ] **Step 6: commit** `#254 fuzz fax and JPEG pages`.

### Task 6: The records

**Files:** Create `docs/releases/0.14.0/execution-logs/<date>-issue-254-tiff-fax-jpeg.md`. Modify `docs/releases/0.14.0/README.md`, `docs/releases/0.14.0/execution-logs/2026-12-29-issue-253-tiff.md` and `docs/releases/0.14.0/specs/2026-12-27-p4-image-formats-design.md`.

- [ ] **Step 1: the log,** in #253's form: each task's red and green runs and mutants; the comparisons with Pillow and the viewers; the times; the seeds; each ruling made while building; the suite's count and the gates.
- [ ] **Step 2: the index.** #253's row and log get their merge and its last CI record. A row for #254, "P4.14 TIFF, fax and JPEG", says "In review", with links to this plan and its log.
- [ ] **Step 3: the spec.** Dated notes: under IF-02, the limit for JPEG pages (ruling 11); under TF-02, a fax strip without its length (ruling 3); under TF-04, which fax pages keep their data, and which are written as pixels (rulings 2, 4 and 5); under TF-05, what "the same tables" means, and YCbCr in planes (rulings 6 and 8).
- [ ] **Step 4: the full suite once more,** and the gates. Expected: all pass. Then commit `#254 record fax and JPEG pages`, with this plan.
- [ ] **Step 5: CI.** Build and Fuzz both run. Expected: Build passes with Pillow 12.1.1; the guard is within its ceilings; every gate file keeps its hash; and Fuzz passes for its seven targets.
