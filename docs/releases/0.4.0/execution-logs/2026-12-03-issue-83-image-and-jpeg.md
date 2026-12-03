# P2.11 Image and JPEG: execution log

Issue [#83](https://github.com/Maviray/pdf/issues/83). Plan: [2026-12-03-issue-83-image-and-jpeg.md](../plans/2026-12-03-issue-83-image-and-jpeg.md).

The maintainer approved the spec and the plan on 2026-12-03. The spec's pull request, [#82](https://github.com/Maviray/pdf/pull/82), was still open, so the branch `feature/83-image-and-jpeg` is cut from `develop` at `bc22687`, before it. The code doesn't depend on the docs. The plan was built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-03

- **Task 1, the JPEG reader** (`373e314`):
  - **Red as planned:** the build failed without `Maviray.Pdf.Imaging`, then 76 of 81 tests failed on stubs. The 5 that passed expect only the defaults: 96 dpi, and "not RGB by its ids".
  - **Green:** `RasterImage`, `JpegImage`, `ExifReader` and `ExifData`, and the test-side `TestJpegBuilder`.
  - **Mutants:** 7 of 7 failed a test: `APP1` kept, the JFIF thumbnail kept, the trailer kept, `FF 00` read as a marker, the centimetre ignored, big-endian Exif read as little-endian, and RGB by its ids ignoring the Adobe marker.
  - **Rulings:**
    - the marker walk lives in `JpegImage.cs`, with private nested records, not in a `JpegMarkers.cs`;
    - `ExifData` has a file of its own;
    - a segment length under 2 gets its own message, `its segment at byte n has a length of L, less than 2.`, and `FF 00` outside a scan reads `it has no marker at byte n.`;
    - only the first JFIF `APP0` and the first Adobe `APP14` are kept;
    - `TestJpegBuilder` also has `Segment`, `End` and `Length`.
- **Task 2, writing and drawing an image** (`174a93d`):
  - **Red:** the build failed without `EncodedWith`, `ImageResources` and `DrawImage`. **Green:** all 35 tests of the four classes.
  - **Mutants:** 4 of 4 failed a test: orientations 5 and 7 swapped, an image written on every use, names not by first use, and encoded data compressed again.
  - **Ruling: qpdf can't check a file whose JPEG isn't real.** `qpdf --check` decodes DCT data at every `--decode-level`, and warns on a built JPEG whose scan is made up. So `ADrawnImageIsInItsPagesResources` checks the file's structure with `PdfFileStructure`, and `JpegXObjectTests` reads the XObject's text from the file. The sampler's real JPEGs get qpdf in Task 5. Cost if wrong: a structural error that only qpdf would see in these files goes unseen until the sampler.
- **Task 3, the Image element, the fluent API and PDF/A** (`09aaeee`):
  - **Red:** the build failed without `ImageFit`. The first green run failed one test, `APathIsReadAtTheCall`, whose expectation was wrong: IM-03's `Contain` scales up, so 495 × 330 is right in 495 × 742, not 48 × 32.
  - **Mutants:** 5 of 5 failed a test: `Contain` as `Stretch`, the infinite width taken as is, the orientation's axes not swapped, the zero-height `None` removed, and the PDF/A check skipped for 3b. The infinite-width mutant was rewritten once, because the analyzers refused its first form (CA1822).
  - **The public API** gains `ImageFit` and two `Image` overloads, and nothing else. `PublicApi.txt` was regenerated and its diff read.
  - **Rulings:**
    - **Task 5's images came forward.** `make_images.py`, the committed JPEGs, `TestImages` and their pinned SHA-256 values came in here, because the veraPDF test's helper also runs qpdf, which needs real JPEGs. They were made with Pillow 13.0.0 and libjpeg-turbo, installed locally.
    - **`.gitattributes` marks `*.jpg` and `*.png` binary.**
    - **`OneFileInTheHeaderAndTheContentIsOneObject` reads the page dictionaries' `/XObject` references** from the file's text, where the plan named `pdfimages`, which is Task 5's.
    - **Added tests:** `APathIsReadAtTheCall` and `ItIsNamedImage`.
- **Task 4, damage tests for the JPEG reader** (`dc043ca`):
  - Every truncation and every byte changed to `0x00`, `0x7F`, `0x80` or `0xFF`, on three built files. No escape: every file reads, or throws `InvalidDataException` or `NotSupportedException`, and every file that reads is written.
  - **Mutants:** dropping the bounds check on IFD0's entries, or on a segment's length, fails the damage tests. Dropping the check for a frame header under 6 bytes survived them, because no such change makes a frame length from 2 to 7, so a "short frame" case joined `JpegImageTests`, and fails it.
  - **Rulings:**
    - a prefix shorter than the signature's 3 bytes throws `NotSupportedException`;
    - a file that reads is drawn with `Contain` in a 100 × 100 box, because a changed size byte can make a real image that no `Width` fit can place, and its `LayoutException` is right;
    - no qpdf sample, as in Task 2: `PdfFileStructure` checks the written files.
- **Task 5, the image sampler's JPEG pages** (`8b9c811`):
  - **The checks:** `qpdf --check`, three pages, and `pdfimages -list` with each image as its JPEG. rgb.jpg is one object, on pages 2 and 3. Each stream is its file without its metadata, `/Decode` on CMYK, and `/ColorTransform 0` on rgb-ids. The render agrees with Pillow, the fits and the own size land where the layout puts them, and the sampler without CMYK passes veraPDF as PDF/A-2b. CI installs `python3-pil`.
  - **Rulings:**
    - **`Qpdf.Stream` returns the dictionary as a `JsonElement`,** because qpdf's JSON pretty-prints arrays.
    - **The render check skips the pixels within 2 of a quadrant's edge.** Poppler's Splash draws a 48-pixel image across 49 device pixels at 1:1, blending one column and one row, with or without anti-aliasing. The flat quadrants' inner pixels still tell every orientation, colour transform and inversion apart. Cost if wrong: an error confined to a quadrant's outer 2 pixels goes unseen.
    - **A CMYK quadrant whose two readings are within 64 is skipped,** and each CMYK image needs 3 quadrants that tell them apart. Black, all K, inverts to all C, M and Y, which also converts to black. Cyan, magenta and yellow tell them apart.
  - **Mutants:** 3 of 3 failed a sampler test. No `/Decode` for CMYK fails the stream and render checks. Orientation 2 drawn as 1 fails the render check. `ColorTransform` left out fails the stream check: poppler renders RGB by its ids correctly without it.
- **IM-10:** the hello-world, fonts, text, invoice and e-invoice gate files of the Task 5 run have the SHA-256 values of the [0.3.0 index](../../0.3.0/README.md): `78781de5…`, `90b7fac5…`, `58c1f7f4…`, `37a74f25…` and `003716e2…`.
- **Whole-branch review** by a fresh reviewer: ready with fixes. Nothing critical, one important finding, and four minor ones.
  - **What it ran:** the full suite with every validator required, 2,156 of 2,157, the gate hashes, and probes:
    - a phone-style JPEG with Exif, XMP, an ICC profile, a comment and a second JPEG after `EOI` comes out as 678 of 2,067 bytes, which Pillow decodes;
    - a 64 MB scan of `FF 00` and `FF FF` runs reads in about 120 ms. The walk is linear.
  - **The orientation matrices** all agree with Exif's meanings and PDF's unit square.
- **Fixed: a bad Exif resolution lost an intact orientation** (`97e3cf3`).
  - **Why:** a resolution of 0/0, or one whose value lies outside the block, gave up the whole block, as ruling 8 of the plan had it. An intact orientation 6 then read as 1, and the photo was drawn turned, where browsers and Pillow show it upright.
  - **The fix,** the reviewer's: such a value gives only no resolution. Damage to the block's structure (its header, IFD0's offset, its entry count) still gives up the block. Ruling 8 is amended so.
  - **Red, then green:** `ABadResolutionKeepsTheOrientation`, with a 0 denominator and with an offset outside the block, gave orientation 1 where 6 belongs, and `EveryTruncationIsReadWithoutThrowing` now expects orientation 6 once IFD0's entries are whole.
- **Rulings on what the reviewer set aside:**
  - **Each `Image` call keeps its own copy of the image's data.** An icon in 10,000 rows is 10,000 copies in memory and one in the PDF. The call doesn't know its document, and NFR-05 counts the file as part of the tree. Cost if wrong: memory in proportion to the calls.
  - **JFIF or Adobe markers after the first scan still count for "RGB by its ids".** libjpeg decides before the first scan, but such a file is contrived.
  - **JPEG-LS and other non-T.81 variants read as damaged,** not unsupported. Both are documented exceptions; only the wording differs.
  - **A file near 2 GiB could overflow a segment's end,** and throw `ArgumentOutOfRangeException`. No such array is practical.
  - **An Exif orientation written as LONG is ignored,** because TIFF requires SHORT.
  - **A JFIF density with one axis 0 falls back to Exif, then 96,** because a source counts only when both axes are positive, as for Exif.
  - **`Save` and `ToBytes` don't list the `IOException` of `Image(path)`.** `Image(path)` documents it, and the callback's exceptions propagate.
  - **`Stretch` in a Row's `Auto` item takes the Row's height,** as IM-03 has it.
  - **How Acrobat, Chrome, Firefox and Preview draw `/ColorTransform 0` and CMYK's `/Decode`** is the viewer check's, at the release.
- **Deferred minors:**
  - three doc comments sit on the wrong member, where a new member was inserted below an existing comment: `Poppler.ListImages` and `ListFonts`, `PdfCanvasTests.EachOrientationIsItsMatrix` and `Draw`, and `ConformanceVeraPdfTests.GreyAndRgbJpegsPass` and `ALineOf20000MarksPasses`;
  - the damage tests could sample qpdf's JSON parse, `--json=2 --json-stream-data=none --decode-level=none`, which reads the whole file without decoding DCT, besides `PdfFileStructure`;
  - the sampler has no real extended (`SOF1`) JPEG, though IM-02 accepts one;
  - stray bytes between header segments are refused, where libjpeg and browsers resync with a warning.
- **Full suite** on `97e3cf3`, in Release with every validator required, Pillow among them: 2,157 of 2,157.
- **The release index** gets #83's row once #82, which creates it, is merged into `develop`, and `develop` into this branch.
- **CI run [47029913212](https://github.com/Maviray/pdf/actions/runs/47029913212)** on `675af1d`, the pull request's first run, passed 2,157 of 2,157 tests, and the text tests without ICU 306 of 306. Ubuntu's Pillow is 12.1.1, where the images were made with 13.0.0, and the sampler's checks pass with both. Its hello-world, fonts, text, invoice and e-invoice gate files have the SHA-256 values of the 0.3.0 index.

## 2026-12-03, after the merge

- **#87 was squash-merged** into `develop` as `f8d8939`, after #82. Its tree is that of the branch head, `675af1d`, plus #82's four files. The commit that records the CI run came after the merge, and goes in with the minors, as `2a6fbff`.
- **The maintainer asked for every deferred minor to be fixed** ("fix all in 87"). #87 had merged by then, so they are fixed on `fix/83-review-minors`, cut from `develop` at `f8d8939`:
  - **Three doc comments are back on their members** (`9fe1a13`).
  - **qpdf parses the files with made-up JPEGs** (`9fe1a13`). `Qpdf.CheckStructure` runs `qpdf --json=2 --json-stream-data=none --decode-level=none`, which reads every object and stream without decoding any. Two self-tests show that it accepts a file whose JPEG isn't real, which `Qpdf.Check` refuses, and refuses a wrong `/Length`. The damage tests check every 50th file they write with it, 41 files in all, as IM-09 asks, and so does `ADrawnImageIsInItsPagesResources`.
  - **Stray bytes between segments are skipped** (`4728b60`), with a stuffed `FF 00` outside a scan, and left out of the data, as libjpeg and browsers skip them.
    - **Red, then green:** `StrayBytesBetweenSegmentsAreSkipped` failed with `it has no marker at byte 20.`
    - The message `it has no marker at byte n.` is gone. Its two damage cases became that test, and "nothing but stray bytes", which still ends before its end marker.
    - A stray byte right after `SOI` still isn't a JPEG, because the signature is `FF D8 FF`.
  - **The sampler has an extended JPEG** (`f3d60f3`). `extended.jpg` is rgb.jpg with its frame marker changed to `SOF1`, which decodes the same at 8 bits, as the script asserts with Pillow. When the script ran again, only the new file changed. Its checksum is pinned, and the sampler draws it on page 2.
- **Full suite** on `f3d60f3`'s code, in Release with every validator required: 2,160 of 2,160.
- **The release index** gives #83 as merged in #87, now that #82 has created it.
