# P2.11 Image and JPEG: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `container.Image(data)` and `container.Image(path)` draw a JPEG in one of three fits. The JPEG's compressed data goes into the PDF unchanged, without its metadata, turned by its Exif orientation, and once per document however often it's drawn. PNG follows in P2.12.

**Architecture:**
- **`Maviray.Pdf.Imaging`,** the codecs' namespace in the design document, holds `RasterImage` and `JpegImage`. `JpegImage` walks the file's markers at the call. It keeps the image data without its metadata, and the frame, orientation, resolution and SHA-256 digest.
- **The writer** gets `ImageResources`, as fonts have `FontResources`. An image is named `/Im1`, `/Im2` and so on by first draw, and written then, once per digest. `PdfStream` can carry data that is already encoded.
- **The canvas** gets `DrawImage`. `PdfCanvas` draws it as `q`, a `cm` matrix with the orientation in it, `Do`, and `Q`.
- **`ImageElement`,** named `Image`, sizes the image by its fit (IM-03) and never splits.
- **The fluent API** adds `ImageFit` and two `Image` overloads. They record an `ImageNode`, whose build collects the image for the PDF/A check.

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler (`pdftoppm`, `pdfimages`), veraPDF, and Pillow, which is new here.

**Spec:** [P2 Images](../specs/2026-12-03-p2-images-design.md), decisions IM-01 to IM-05, IM-07 and IM-08, IM-09's damage tests for JPEG, IM-10, and IM-11's JPEG pages. Work item [#83](https://github.com/Maviray/pdf/issues/83). Branch `feature/83-image-and-jpeg`, cut from `develop` once #82 is merged.

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member, clean-room. The JPEG reader is written from ITU-T T.81, JFIF 1.02, Adobe Technical Note 5116, Exif (CIPA DC-008) and TIFF 6.0.
- The digest is `SHA256.HashData`, from the base class library.
- No public name copies another library's: not `FitWidth`, `FitHeight` or `FitArea` (L-02).
- The element protocol is L-03's, and `LayoutEngine` doesn't change. Every comparison of a length with its space goes through `LayoutTolerance.Fits`.
- A document without an image is written byte for byte as in 0.3.0 (IM-10). The log compares the hello-world, fonts, text, invoice and e-invoice gate files with the SHA-256 values of the [0.3.0 index](../../0.3.0/README.md).
- Each task ends with one commit, subject `#83 <summary>`. The records are the last commit.

## Rulings made while planning

1. **The element is `ImageElement`,** named `Image` in paths, as `TextElement` is named `Text`.
2. **`RasterImage` is the codecs' common base.** `RasterImage.Read` dispatches on the signature. In P2.11, a PNG throws `NotSupportedException` with `The image is a PNG, which the library can't read yet.`, and P2.12 replaces that.
3. **Images are written at their first draw, by `ImageResources`.** It works as `FontResources` does, except that fonts are written at the close. The names `/Im1`, `/Im2` and so on run through the document, in the order of first draw.
4. **`PdfStream` gains `EncodedWith`,** a `PdfName?` set at init. Data that is already encoded is written as it is, with that filter, at every compression level. D-08's rule that the dictionary may not hold `/Filter` stands.
5. **The images reach the PDF/A check through `BuildContext`.** It gains an optional third member, `List<RasterImage>? Images`, which `ImageNode.Build` adds to. `ConformanceRules.Check` takes the list, and checks it after the attachments (E-08).
6. **Fill bytes before a marker are dropped,** inside a scan and between segments. The marker is written as `FF xx`, so the data the PDF holds is the image's own.
7. **A JFIF `APP0` shorter than 14 bytes is dropped,** and its density ignored. An `APP14` that doesn't start with `Adobe` is dropped. A marker that has a length and isn't named in IM-05, such as a reserved `JPGn`, is kept.
8. **Exif is read from the first `APP1` that starts with `Exif\0\0`, and only from its IFD0.** An offset or count that leaves the block ignores the whole block. **Narrowed after the review:** only damage to the block's structure (its header, IFD0's offset, its entry count) does. A resolution of 0/0, or one whose value lies outside the block, gives only no resolution, so an intact orientation still counts ([log](../execution-logs/2026-12-03-issue-83-image-and-jpeg.md)).
9. **"No height" for `Contain` and `Stretch`** is `available.Height <= LayoutTolerance.Points`. Their `None` carries the size the `Width` fit would give, as what they need.
10. **"Zero as the writer rounds it"** is a drawn width or height under 0.00005 pt, which `0.####` writes as `0`.
11. **The test JPEGs are made once by a committed Pillow script, and committed with pinned SHA-256 values,** as the test fonts are. Pillow is a validator like fontTools: CI installs `python3-pil`. A missing Pillow skips its checks, or fails them when `MAVIRAY_PDF_REQUIRE_VALIDATORS` is `true`.
12. **A CMYK render is judged by its quadrants' centres.** Each must be nearer, by Euclidean distance in RGB, to Pillow's reading than to Pillow's reading of the inverted file. Poppler and Pillow convert CMYK to RGB by different formulas.

## Review Focus

1. **Fill bytes, restart markers and `FF 00` in a scan,** and `APPn` or `COM` segments between progressive scans: the scan bytes come out unchanged, and the metadata goes (Task 1).
2. **A damaged Exif block:** an offset past its end, a huge count, IFD0 pointing at itself. The image reads with orientation 1, and no exception escapes (Task 1).
3. **Orientation 6 with different horizontal and vertical resolutions:** the own size swaps the axes together with their resolutions (Task 3).
4. **One file in the page header and the content, and saved twice in parallel:** one XObject, referenced from every page, and identical bytes from both saves (Task 3).
5. **An image in a Row's `Auto` item, and in a table's flexible column measured at an infinite width:** its own width (Task 3).

---

### Task 1: The JPEG reader

**Files:**
- Create: `src/Maviray.Pdf/Imaging/RasterImage.cs`, `JpegImage.cs`, `JpegMarkers.cs` (the marker walk), `ExifReader.cs`
- Test: `tests/Maviray.Pdf.Tests/Imaging/TestJpegBuilder.cs`, `JpegImageTests.cs`, `ExifReaderTests.cs`, `RasterImageTests.cs`

**Interfaces, produced:**
- `internal abstract class RasterImage` with:
  - `static RasterImage Read(byte[] file)`;
  - `string Digest`: the file's SHA-256, lowercase hex;
  - `int PixelWidth` and `int PixelHeight`, as stored;
  - `int Orientation`, from 1 to 8;
  - `double HorizontalResolution` and `double VerticalResolution`, in pixels per inch of the stored axes, 96 by default;
  - `virtual bool IsCmyk => false`;
  - `abstract void Write(PdfFileWriter file, PdfReference reference)`, which Task 2 implements.
- `internal sealed class JpegImage : RasterImage` with:
  - `static JpegImage Read(byte[] file)`;
  - `int Components`;
  - `bool HoldsRgb`: ids `R`, `G` and `B`, with neither a JFIF nor an Adobe marker;
  - `ReadOnlyMemory<byte> Data`: the stream's bytes per IM-05.
- `internal readonly record struct ExifData(int Orientation, double? HorizontalResolution, double? VerticalResolution)` and `static ExifData ExifReader.Read(ReadOnlySpan<byte> app1Payload)`. It never throws. Damage gives `new(1, null, null)`.
- Test side: `TestJpegBuilder` builds JPEGs segment by segment. Its methods are `Jfif(units, x, y, thumbnail = (0, 0))`, `Jfxx()`, `Adobe(transform)`, `Exif(orientation, xResolution, yResolution, unit, bigEndian)`, `App(n, bytes)`, `Comment(text)`, `Tables()`, `Frame(marker = 0xC0, precision = 8, width, height, ids)`, `Scan(data)`, `Raw(bytes)` and `Build()`. Scan data is arbitrary bytes, because the reader doesn't decode it.

**Messages.** `NotSupportedException`:
- `The image is neither a JPEG nor a PNG file.`
- `The JPEG is lossless (SOF3), which PDF can't hold.`, and `hierarchical (SOF5)` or `arithmetic-coded (SOF9)` in its place, with the marker's number;
- `The JPEG has 12 bits per sample, and PDF holds 8.`
- `The JPEG has 2 components, and PDF holds 1, 3 or 4.`
- `The JPEG gives its height in a DNL marker, which the library doesn't read.`

`InvalidDataException`, each starting `The JPEG is damaged: `:
- `its segment at byte 20 runs past the end of the file.`
- `its frame header at byte 20 doesn't match its length.`
- `it has a second frame header, at byte 90.`
- `its scan at byte 40 comes before a frame header.`
- `it has no scan.`
- `it ends before its end marker.`
- `it has no marker at byte 33.`
- `its frame has a width of 0.`
- `it has a restart marker outside a scan, at byte 33.`
- `it has a second start marker, at byte 33.`

- [ ] **Step 1: the failing tests.**
  - `RasterImageTests.ItKnowsTheFormatBySignature`: `FF D8 FF …` reads as a `JpegImage`; PNG's eight bytes throw the PNG message; `GIF89a`, an empty array and `FF D8` alone throw `neither a JPEG nor a PNG`.
  - `JpegImageTests.ItReadsTheFrame` (theory): `SOF0`, `SOF1` and `SOF2` at 8 bits, with 1, 3 and 4 components, give `PixelWidth`, `PixelHeight` and `Components`. `IsCmyk` is true for 4 components only.
  - `ItRefusesWhatPdfCantHold` (theory): `SOF3`, `SOF5` to `SOF7`, `SOF9` to `SOF11` and `SOF13` to `SOF15`; precision 12; 2 and 5 components; height 0. Each throws its message.
  - `ItRefusesADamagedFile` (theory): one built file for each damaged message above, at the offsets in it.
  - `ItKeepsTheImageAndDropsTheMetadata`. Built: `SOI`, JFIF at 72 dpi with a 2 × 1 thumbnail, JFXX, Exif, `APP2`, Adobe, `COM`, `Tables()`, `SOF2`, a scan whose data holds `FF 00`, `FF D3` and fill bytes `FF FF` before the next marker, `COM`, `APP1` and another scan, `EOI`, then 1,000 bytes of "video". `Data` equals a built file with `SOI`, the JFIF without its thumbnail (length 16, thumbnail 0 × 0), Adobe, the tables, the frame, both scans with their data (the fill bytes gone), and `EOI`.
  - `ItKnowsRgbByItsComponentIds`: ids `R`, `G` and `B` without JFIF or Adobe give `HoldsRgb`; with JFIF, with Adobe, or with ids 1, 2 and 3, it is false.
  - `ItReadsTheResolution` (theory): JFIF at 72 × 144 dpi gives 72 and 144; at 100 dots per centimetre, 254; with units 0 and Exif at 300 dpi, 300; Exif in centimetres at 100, 254; JFIF at 0 dpi with no Exif, 96; nothing, 96.
  - `TheDigestIsTheFilesSha256`: two reads of one array give equal digests, equal to `SHA256.HashData` in lowercase hex. A different trailer gives another digest.
  - `ExifReaderTests.ItReadsTheOrientation` (theory): 1 to 8, in little- and big-endian; 0 and 9 give 1. `ItReadsTheResolution`: `XResolution` 300/1, `YResolution` 150/1, `ResolutionUnit` 2 give 300 and 150; unit 3 gives them × 2.54. `ADamagedBlockIsIgnored` (theory): an IFD0 offset past the end, an entry count of 65,535, IFD0 pointing at its own header, a rational with denominator 0, and a block cut mid-entry. Each gives `(1, null, null)`.
- [ ] **Step 2:** run `dotnet test --project tests/Maviray.Pdf.Tests --filter-namespace "Maviray.Pdf.Tests.Imaging"`. Expected: the build fails, then, on stubs, the assertions do.
- [ ] **Step 3: implement.**
  - The walk: after `SOI`, each step expects `FF`, skips fill bytes, and reads the marker.
    - `D8` is damaged, `D0`–`D7` are damaged outside a scan, `01` has no length, and `D9` ends the walk.
    - `DA` reads its header, then the scan's bytes up to the next `FF` that is followed by neither `00`, `D0`–`D7` nor `FF`.
    - Every other marker has a length.
  - The kept segments and scans are copied into `Data` as IM-05 says.
  - `Write` throws `NotImplementedException` until Task 2.
- [ ] **Step 4:** the tests pass. Mutants, each failing a test:
  - `APP1` kept;
  - the JFIF thumbnail kept;
  - the trailer kept;
  - `FF 00` read as a marker;
  - the density unit's centimetres ignored;
  - big-endian Exif read as little-endian;
  - `HoldsRgb` ignoring Adobe.

  Then the suite. Commit `#83 read JPEG files`.

### Task 2: Writing an image, and drawing it

**Files:**
- Create: `src/Maviray.Pdf/Writer/ImageResources.cs`
- Modify: `PdfStream.cs`, `PdfFileWriter.cs`, `ContentStreamBuilder.cs`, `PdfPageWriter.cs`, `PdfDocumentWriter.cs`, `src/Maviray.Pdf/Imaging/JpegImage.cs`, `src/Maviray.Pdf/Drawing/ICanvas.cs`, `PdfCanvas.cs`, `NullCanvas.cs`
- Test: `tests/Maviray.Pdf.Tests/Writer/ImageResourcesTests.cs`, `JpegXObjectTests.cs`, `PdfStreamTests.cs`; `tests/Maviray.Pdf.Tests/Drawing/PdfCanvasTests.cs`, `RecordingCanvas.cs`, `CanvasCall.cs`

**Interfaces:**
- Consumes: `RasterImage` and `JpegImage` from Task 1.
- Produces:
  - `PdfStream.EncodedWith { get; init; }` (ruling 4);
  - `ImageResources(PdfFileWriter file)` with `(PdfName Name, PdfReference Reference) Use(RasterImage image)`;
  - `ContentStreamBuilder(FontResources? fonts, ImageResources? images = null)`, `ContentStreamBuilder DrawImage(RasterImage image)`, which writes `/ImN Do`, and `IReadOnlyCollection<(PdfName Name, PdfReference Reference)> ImagesUsed`;
  - `ICanvas.DrawImage(RasterImage image, double x, double y, double width, double height)`, with the box's top left at (x, y) and its size as drawn;
  - `CanvasCall` gains `RasterImage? Image`, recorded as kind `Image`.

**The JPEG's XObject**, in this key order: `/Type /XObject /Subtype /Image /Width w /Height h /ColorSpace /DeviceGray|/DeviceRGB|/DeviceCMYK /BitsPerComponent 8`, then `/Decode [1 0 1 0 1 0 1 0]` for CMYK and `/DecodeParms << /ColorTransform 0 >>` when `HoldsRgb`. `/Length` and `/Filter /DCTDecode` come from the writer.

**The matrix,** for a box at (X, Y) in PDF space, its bottom left, of the drawn size W × H:

| Orientation | `a b c d e f` |
| --- | --- |
| 1 | `W 0 0 H X Y` |
| 2 | `-W 0 0 H X+W Y` |
| 3 | `-W 0 0 -H X+W Y+H` |
| 4 | `W 0 0 -H X Y+H` |
| 5 | `0 -H -W 0 X+W Y+H` |
| 6 | `0 -H W 0 X Y+H` |
| 7 | `0 H W 0 X Y` |
| 8 | `0 H -W 0 X+W Y` |

- [ ] **Step 1: the failing tests.**
  - `PdfStreamTests.EncodedDataIsWrittenAsItIs`: a stream with `EncodedWith = /DCTDecode` is written with `/Filter /DCTDecode` and its bytes unchanged, at `Optimal` and at `NoCompression`.
  - `ImageResourcesTests.EachDigestIsWrittenOnceAndNamedByFirstUse`: two reads of file A, then file B, give `/Im1`, `/Im1` and `/Im2`, with two objects written. The first `Use` of each writes its object at once, before any page ends.
  - `JpegXObjectTests.TheDictionaryIsTheFramesAndTheDataTheImages` (theory, through `qpdf --show-object` and the raw stream): grey, RGB, CMYK and RGB-by-ids, each with the dictionary above. The raw data equals `Data`.
  - `PdfCanvasTests.EachOrientationIsItsMatrix` (theory, 1 to 8): a box at (36, 36) of 32 × 48 on an 842 pt page gives `q`, the row of the table above with X 36, Y 758, W 32 and H 48 (orientation 6, for example, is `0 -48 32 0 36 806 cm`), `/Im1 Do` and `Q`.
  - `ADrawnImageIsInItsPagesResources`: one image on pages 1 and 3 of three. Pages 1 and 3 have `/XObject << /Im1 n 0 R >>`, page 2 has no `/XObject`, and `qpdf --check` passes.
- [ ] **Step 2:** run the tests. Expected: the build fails, then the assertions do.
- [ ] **Step 3: implement.**
  - `PdfFileWriter` writes a stream with `EncodedWith` through `WriteEncoded`, with that filter and without compressing.
  - `EndPage` adds `/XObject` beside `/Font` when the page drew an image.
  - `NullCanvas.DrawImage` does nothing.
  - `PdfCanvas.DrawImage` places the box at `X = _x + x` and `Y = page.Height − (_y + y) − height`, then draws `SaveState`, `Transform` with the orientation's matrix, `DrawImage` and `RestoreState`.
- [ ] **Step 4:** the tests pass. Mutants, each failing a test:
  - orientations 5 and 7 swapped;
  - an image written on every use;
  - names by digest order instead of first use;
  - `EncodedWith` data compressed again.

  Then the suite. Commit `#83 write images and draw them`.

### Task 3: The Image element, the fluent API and PDF/A

**Files:**
- Create: `src/Maviray.Pdf/Elements/ImageElement.cs`, `src/Maviray.Pdf/Fluent/ImageFit.cs`, `src/Maviray.Pdf/Fluent/Nodes/ImageNode.cs`
- Modify: `ContainerExtensions.cs`, `Nodes/BuildContext.cs`, `PageBuilder.cs`, `Document.cs`, `ConformanceRules.cs`, `src/Maviray.Pdf/PublicApi.txt`
- Test: `tests/Maviray.Pdf.Tests/Elements/ImageElementTests.cs`; `tests/Maviray.Pdf.Tests/Fluent/ImageTests.cs`, `ConformanceTests.cs`, `ConformanceVeraPdfTests.cs`

**Interfaces:**
- Consumes: Tasks 1 and 2.
- Produces:
  - `public enum ImageFit { Width, Contain, Stretch }`;
  - `ContainerExtensions.Image(this IContainer container, byte[] data, ImageFit fit = ImageFit.Width)` and `Image(this IContainer container, string path, ImageFit fit = ImageFit.Width)`;
  - `internal sealed class ImageElement(RasterImage image, ImageFit fit) : Element`, named `Image`, with `Size OwnSize`;
  - `BuildContext(TextStyle Inherited, FontRegistry Fonts, List<RasterImage>? Images = null)`;
  - `PageBuilder.Build(FontRegistry fonts, List<RasterImage>? images = null)`;
  - `ConformanceRules.Check(…, IReadOnlyList<RasterImage> images)`.

**Sizes (IM-03).**
- The drawn axes swap the stored ones for orientations 5 to 8, each with its resolution: `OwnSize = (drawnPixelsX × 72 ÷ drawnResolutionX, drawnPixelsY × 72 ÷ drawnResolutionY)`.
- `w` is `available.Width` when it is finite, `OwnSize.Width` otherwise.
- `Width` gives `(w, w × OwnSize.Height ÷ OwnSize.Width)`.
- `Contain` scales `OwnSize` by `min(w ÷ OwnSize.Width, h ÷ OwnSize.Height)`, and `Stretch` gives `(w, h)`. Here `h` is `available.Height`, or `Width`'s height where that is infinite.

**Messages:**
- an undefined fit throws `ArgumentOutOfRangeException` for `fit`: `The fit is Width, Contain or Stretch.`;
- PDF/A throws `InvalidOperationException`: `PDF/A-2b doesn't allow the CMYK JPEG of 48 × 32 pixels: PDF/A needs its colours to match the document's sRGB profile. Convert the image to RGB, or leave the conformance unset.`, with `PDF/A-3b` there for that level.

- [ ] **Step 1: the failing tests.** The images are `TestJpegBuilder` files of 48 × 32 pixels at 72 dpi unless said.
  - `ImageElementTests.EachFitInAFixedSpace` (theory, space 100 × 40): `Width` is `Full`, `(100, 66.6667)` within 1e-9, at a height of 70, and `None` with that size at 40. `Contain` is `Full`, `(60, 40)`, and `Stretch` `(100, 40)`. Each draws one `Image` call at (0, 0) of its size.
  - `AtAnInfiniteWidthTheOwnSize`: at `(∞, 742)`, `Width` gives `(48, 32)`, and at 144 dpi `(24, 16)`.
  - `OrientationSixSwapsTheAxesWithTheirResolutions`: stored 48 × 32 at 72 × 144 dpi, orientation 6: `OwnSize` is `(16, 48)`.
  - `ContainAndStretchMoveOnWithNoHeight`: at a height of 0 and of 1e-7, `None`, needing `Width`'s size; at 5, `Full` and 5 high.
  - `ASizeThatRoundsToZeroDrawsNothing`: `Stretch` in `(0.00004, 40)` is `Full` and makes no call; in `(0.00005, 40)` it makes one.
  - `ItSatisfiesTheElementContract`: `ElementContract.Check` for each fit at `(495, 742)`, `(200, 95)` and `(495, 15)`.
  - `ImageTests.OnAnEmptyPageTheErrorNamesTheImage`: a 48 × 640 image at 72 dpi as a 495 × 742 page's content, `Width` fit, throws `Page 1 > Content > Image: it can never fit. The space is 495 × 742 pt, and it needs 495 × 6600 pt.`
  - `ItChecksItsArguments`: null data, null path and `(ImageFit)3` throw. A missing path throws `FileNotFoundException`. A GIF throws `neither a JPEG nor a PNG` at the call, before `Save`.
  - `ASaveDrawsTheImageAsItsCallReadIt`: a document whose callback reads an array is saved, the array is changed to another JPEG, and the document is saved again. The first file holds the first image's data, and the second file the second's.
  - `OneFileInTheHeaderAndTheContentIsOneObject`: the same bytes in the page header and twice in a three-page content: `pdfimages -list` shows one object on every page. Two saves in parallel give identical bytes in deterministic mode.
  - `InAnAutoItemAndAFlexColumnAtAnInfiniteWidthItTakesItsOwnWidth`: `row.Auto().Image(a144dpi)` draws 24 wide. A table whose only flexible column holds the same image and sits in a Row's `Auto` item is 24 wide.
  - `ConformanceTests.PdfARefusesACmykJpeg` (theory, PDF/A-2b and 3b): the message, from `ToBytes`, before anything is written. RGB and grey JPEGs are accepted.
  - `ConformanceVeraPdfTests.RgbAndGreyJpegsPassAsPdfA2bAndPdfA3b`.
  - `PublicApiTests` fails until `PublicApi.txt` lists `ImageFit` and both overloads.
- [ ] **Step 2:** run the tests. Expected: the build fails, then the assertions do.
- [ ] **Step 3: implement.**
  - `Image(data)` checks its arguments, then calls `RasterImage.Read(data)` at the call, and records `new ImageNode(image, fit)`. `Image(path)` reads with `File.ReadAllBytes` first.
  - `ImageNode.Build` adds the image to `context.Images`, and `Document.Generate` passes one list to every `PageBuilder.Build`, then to `ConformanceRules.Check`.
  - The XML docs say that `Contain` and `Stretch` take the height they are given, so they belong in a `Height`.
  - The call runs inside the compose callback, so its exceptions leave `Save` and `ToBytes`. Their XML docs add `NotSupportedException`, for an image the library can't draw, and extend `InvalidDataException` to a damaged image.
- [ ] **Step 4:** the tests pass. Mutants, each failing a test:
  - `Contain` as `Stretch`;
  - the infinite width taken as is;
  - the orientation's axes not swapped;
  - the zero-height `None` removed;
  - the PDF/A check skipped for 3b.

  Then the suite. Commit `#83 add the Image element and its fluent API`.

### Task 4: Damage tests for the JPEG reader

**Files:**
- Test: `tests/Maviray.Pdf.Tests/Imaging/DamagedJpegTests.cs`

**Interfaces:** Consumes `RasterImage.Read` and the fluent `Image`.

- [ ] **Step 1: the tests,** as `DamagedFontTests`, on three built files: grey `SOF0` with JFIF and Exif; RGB `SOF1` with Adobe, restart markers and two `APPn`; and CMYK `SOF2` with two scans and Exif.
  - `EveryTruncationThrowsInvalidData`: every proper prefix.
  - `EveryByteChangeReadsOrThrowsTheDocumentedExceptions`: every byte set to `0x00`, `0x7F`, `0x80` and `0xFF`. Each file is read, or throws `InvalidDataException` or `NotSupportedException`. A file that is read is drawn in a one-page document by `ToBytes`, which throws nothing. Every 50th of those passes `qpdf --check`. The test lists every escape, as the font test does.
- [ ] **Step 2:** run them. Expected: they pass, or an escape names a bug in Task 1's reader. A bug is fixed test-first, with a test in `JpegImageTests` that fails before the fix and is then ledgered.
- [ ] **Step 3:** the suite. Commit `#83 add damage tests for the JPEG reader`.

### Task 5: The image sampler's JPEG pages

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Imaging/Images/make_images.py` and the JPEGs it writes, `tests/Maviray.Pdf.Tests/Imaging/TestImages.cs`, `tests/Maviray.Pdf.Tests/Validation/pillow_check.py`, `Pillow.cs`, `PdfImageReport.cs`
- Modify: `Poppler.cs` (`ListImages`), `Qpdf.cs` (`Stream`), the test project (`Validation\*.py` is already copied), `.github/workflows/build.yml` and `publish-nuget.yml` (`python3-pil`, and a line that prints Pillow's version)
- Test: `tests/Maviray.Pdf.Tests/Imaging/TestImagesTests.cs`, `tests/Maviray.Pdf.Tests/Validation/PdfimagesParsingTests.cs`, `tests/Maviray.Pdf.Tests/Fluent/ImageSamplerTests.cs`

**Interfaces, produced (test side):**
- `TestImages.FilePath(string name)`, which looks in parent folders as `TestFonts.FilePath` does;
- `Pillow.Read(string imagePath, bool inverted = false) -> PpmImage`: the image as Pillow reads it, turned by `ImageOps.exif_transpose`, as RGB, through `pillow_check.py ppm <in> <out> [--inverted]`. Python counts as installed when `import PIL` works, as `FontTools` does it;
- `Poppler.ListImages(string path) -> IReadOnlyList<PdfImageReport>` from `pdfimages -list`, with `PdfImageReport(int Page, string Type, int Width, int Height, string Color, int Components, int BitsPerComponent, string Encoding, int Object)`;
- `Qpdf.Stream(string path, int number) -> (string Dictionary, byte[] RawData)`, from `qpdf --json=2 --json-object=N --json-stream-data=inline --decode-level=none`.

**The images,** made by `make_images.py` with Pillow at quality 95 and `subsampling=0`, at 72 dpi unless said. The canonical image is 48 × 32: quadrants red, green, blue and yellow, from the top left in reading order.
- `orientation-1.jpg` to `orientation-8.jpg`: the canonical image, stored so that its Exif orientation turns it back.
- `grey.jpg`, `rgb.jpg` and `progressive.jpg`.
- `rgb-ids.jpg`: `keep_rgb=True`, then its `APP14` removed. It has no JFIF, so it is 96 dpi.
- `cmyk-adobe.jpg`: quadrants cyan, magenta, yellow and black.
- `cmyk-plain.jpg`: the same, its `APP14` removed.
- `metadata.jpg`: Exif with `Make`, `Model` and a GPS IFD, and the comment `secret-comment`.
- `rgb-144dpi.jpg`: the canonical image at 144 dpi.

**The sampler,** A4 with margins of 36, whose content is a Column with spacing 8:
- **page 1:** the orientations, each in `Width(48)`;
- **a `PageBreak`, then page 2:** grey, rgb, rgb-ids, cmyk-adobe, cmyk-plain, progressive and metadata, each in `Width(48)`;
- **a `PageBreak`, then page 3:**
  - `Width(100).Height(40)` with rgb, `Contain`;
  - the same with `Stretch`;
  - `Width(96)` with rgb;
  - a Row of `Auto` with rgb-144dpi, and an empty `Flex`.

Each image's top left is at x 36, with y from 36 down by its height plus 8.

- [ ] **Step 1: the images.** Install Pillow locally (`pip install pillow`). Run `python -I make_images.py`, commit the JPEGs, and pin their SHA-256 values in `TestImagesTests.ImagesAreTheRecordedOnes`, as `TestFontsTests` does.
- [ ] **Step 2: the failing tests.**
  - `PdfimagesParsingTests.ItReadsTheListing`, on a recorded `pdfimages -list` output.
  - `ImageSamplerTests.ItPassesQpdfAndListsEachImageAsItsJpeg`: `qpdf --check`, three pages, and each image `jpeg` with `gray`, `rgb` or `cmyk` and 1, 3 or 4 components at 8 bits. rgb.jpg is one object, on pages 2 and 3.
  - `EachStreamIsItsFileWithoutItsMetadata`:
    - the raw stream's bytes from the first `SOS` to `EOI` equal the file's;
    - before that, the segments are the file's, in order, without the `APPn` other than `APP0` and `APP14` and without `COM`;
    - metadata.jpg's stream holds neither `Exif` nor `secret-comment`;
    - CMYK streams have `/Decode [ 1 0 1 0 1 0 1 0 ]`, and rgb-ids `/ColorTransform 0`.
  - `EachImageRendersAsPillowReadsIt`. On pages 1 and 2, rendered at 72 dpi, each pixel of each image is within 3 per channel of `Pillow.Read`. A CMYK image is judged by its quadrants' centres instead (ruling 12).
  - `TheFitsAndTheOwnSizeDrawWhereTheLayoutPutsThem`. On page 3, each image's quadrant centres show their colours within 24 per channel, at its expected box:
    - `Contain`: 60 × 40 at (36, 36);
    - `Stretch`: 100 × 40 at (36, 84);
    - `Width`: 96 × 64 at (36, 132);
    - `Auto`: 24 × 16 at (36, 204).

    The points 4 pt right of and below each box are white.
  - `WithoutItsCmykImagesItPassesVeraPdfAsPdfA2b`.
- [ ] **Step 3: implement** the helpers, and the CI line `sudo apt-get install -y --no-install-recommends qpdf poppler-utils python3-fonttools python3-pil`.
- [ ] **Step 4:** the tests pass with `REQ=true`, and veraPDF runs. Mutants, each failing a test:
  - no `/Decode` for CMYK;
  - orientation 2 drawn as 1;
  - `ColorTransform` left out.

  Then the suite. Commit `#83 add the image sampler's JPEG pages`.

### Task 6: Records

- [ ] The log `docs/releases/0.4.0/execution-logs/2026-12-03-issue-83-image-and-jpeg.md`: what each task did, its rulings, its mutants, the suite's count, and the five gate files' SHA-256 compared with the 0.3.0 index.
- [ ] The release index: #83 "In review", with links to the plan and the log.
- [ ] Commit `#83 record P2.11`, then push, open the pull request into `develop`, and read CI's run.
