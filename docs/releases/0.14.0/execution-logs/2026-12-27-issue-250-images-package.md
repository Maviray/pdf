# #250 P4.10 The images package, GIF and BMP: execution log

Issue [#250](https://github.com/Maviray/pdf/issues/250). Plan: [2026-12-27-issue-250-images-package.md](../plans/2026-12-27-issue-250-images-package.md).

- **Approval:** the maintainer approved the plan on 2026-12-27: all six tasks, with local commits, and a question before the branch is pushed.
- **The branch:** `feature/250-images-package`, cut from `develop` at `f736fcb`, the merge of [#249](https://github.com/Maviray/pdf/pull/249).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `f736fcb`, in Release on Windows: 5,310 tests, 5,308 passed and 2 skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs.
- **The mutants** ran in copies of the sources, not in the worktree. Every mutant of the build and of the fixes was caught, one of Task 5's by Task 2's tests. Two of the final review's weren't, and were its minor finding, which is fixed too.

## 2026-12-27

- **Task 1, the shared path of a decoded image** (`8fe8a7b`):
  - **Red:** the tests didn't build, for the two members they ask for, `Layout` and `Samples`.
  - **What was built:** `SampleLayout`, `DecodedSamples` and the abstract `DecodedImage`, which hold what `PngImage` had for samples it decodes itself: the limit, the expanding of a palette or a grey, the soft mask, the colour space and the scaling. `PngImage` is one now, and `PngSamples` is gone.
  - **Green:** its classes, 242 of 242, and the suite, 5,308 of 5,310 and the same 2 skipped. No gate file changed.
  - **The mutants:** 4. A palette's row copied as grey, the mask's bytes taken for the colours, the limit not checked, and the limit without the mask.

- **Task 2, GIF** (`617901b`):
  - **Red:** on a stub, all 63 of `GifImageTests` failed.
  - **What was built:** the project `Maviray.Pdf.Images`, whose `GifImage` and `GifCodeReader` read the first frame by GF-01 and ruling 6. Eight test images, three GIFs and five BMPs, come from `make_images.py`; `Pillow.ReadRgba` gives an image's pixels as Pillow decodes them.
  - **Green:** 107 of 107, with `TestImagesTests` and the assembly's rules.
  - **Against Pillow** 13.0.0, every kind matches byte for byte. One thing is left out of the comparison: Pillow fills the canvas that a frame doesn't cover with the first colour, where GF-01 leaves it transparent. `TheFirstFrameIsPlacedOnItsCanvas` checks it against the pixels the file was built from.
  - **The mutants:** 10. Among them the code width raised one code late, the table cleared when it is full, the second interlaced pass from row 0, the first control extension kept, and a visible index past the palette let in. One passed at first, the global colour table preferred to the local one, as no kind had both; the kind "both tables" catches it now.
  - **Rulings:**
    - **`TestGifBuilder` also takes image data and codes as given,** which the damage tests need. Cost if wrong: none, it is test code.
    - **The kind "both tables"** is one more than the plan's. Cost if wrong: none.

- **Task 3, BMP** (`af400d2`):
  - **Red:** on a stub, 112 of 113 failed. The other, `ItCopiesWhatItNeeds`, passed because the stub gives the same data whatever the file.
  - **What was built:** `BmpImage`, `BmpHeader` and `BmpRunLengths`, by BP-01 and ruling 7.
  - **Green:** 113 of 113.
  - **Against Pillow** 13.0.0, every kind it reads as the file has it matches byte for byte. Where Pillow cuts a value of fewer than 8 bits off and BP-01 rounds, and for masks that Pillow refuses, `OtherMasksAreScaledToTheNearest` compares with values worked out by hand.
  - **The mutants:** 15. Among them the scaling cut off, alphas that are all 0 kept, an alpha mask read at 24 bits, absolute runs without their padding, rows read from the top, a mask past the pixel let in, a linked profile read, and a delta that isn't checked. Two didn't compile in their first form and were written again.
  - **Rulings:**
    - **"Its pixels run past the end of the file"** is plural, where ruling 9's pattern has "runs". Cost if wrong: one word.
    - **Two tests more than the plan's,** `RunLengthsEndWithTheLastPixel` and `WhatIsntReadHasItsMessage`, for behaviour that the plan's rulings give and its table leaves out. Cost if wrong: none.

- **Task 4, `ImageFormats.Register`** (`669bf90`):
  - **Red:** with a `Register` that does nothing, 14 of 34 failed. The other 20 don't need the registration: the package had its project since Task 2.
  - **What was built:** `ImageFormat`, the core's list of the four signatures and their readers; `ImageFormats.Register`; and the package's place in the workflows, the tests and [versions and packages](../../../versions-and-packages.md). The tests register the package before any of them runs, and test the core without it in a second copy of the assembly.
  - **Green:** 34 of 34, and the suite, 5,510 of 5,512 and the same 2 skipped, with the gate files' hashes unchanged. `actionlint` finds only the runner label `ubuntu-26.04`, which it doesn't know, as on `develop`.
  - **The mutants:** 5. `Register` without BMP, the message without the package's name, BigTIFF not known, any `RIFF` file taken for a WebP, and the message for an unknown file naming a format without a reader.
  - **Rulings:**
    - **`WithoutThePackageTheCoreReadsWhatItDid`** is a test of its own, for the unknown file, the JPEG and the PNG. Cost if wrong: none.
    - **`OneFileIsWrittenOnce` draws the GIF 10 points wide:** scaled to half, its RGB pixels take more than the file's indexes, and a document keeps the smaller. Cost if wrong: none.
    - **The docs of `ColorProfileIgnored` and `DownsampleImages`** say "an image" where they named JPEG and PNG. Cost if wrong: none.

- **Task 5, damage, time and the fuzz targets** (`7f1aad9`):
  - **Red:** 5 of the fuzz tests failed, for the unknown targets. The damage and timing tests passed at once, as they check Tasks 2 and 3 from outside, so mutants show that they can fail.
  - **What was built:** the targets `gif` and `bmp`, which the workflow runs with both libraries instrumented; `DamageCheck`, which the two damage tests share; and the [fuzzing guide](../../../qa/guides/fuzzing.md)'s part.
  - **Green:** 108 of 108.
  - **Damage:** ten files of 81 to 350 bytes, cut to every length and with each byte set to 0x00, 0x7F, 0x80 and 0xFF, one at a time: 5,612 changes. Nothing but the two documented exceptions is thrown, and every file that reads is written, as it is and scaled down.
  - **Time** (Windows, Release): reading a GIF of 16,384 by 16,384 pixels, the most the limit allows, from a file of 101,419 bytes, 0.46 s. The fuzz targets, on the slowest of the images they write, 0.25 s, and 0.40 s with both libraries instrumented.
  - **The seeds:** twelve, of 81 to 3,318 bytes. No other corpus file changed.
  - **The mutants:** 6. Five fail these tests: the bounds check of a local colour table left out, a run let past its row, huge images written, the memory limit accepted as a reason for a GIF, and the package not registered. The sixth, a colour past a GIF's palette let in, passes them, as no single changed byte leads there; `GifImageTests` caught it in Task 2.
  - **Rulings:**
    - **Ruling 10's sizes stay, for another reason than it gives.** It expected an instrumented scaler to reach the fuzzer's 10 seconds. Measured, a GIF of 8,192 by 8,192 pixels, written both ways, takes 1.2 s. The sizes keep each run short. Cost if wrong: the fuzzer writes no image of more than 16,777,216 pixels.
    - **`DamageCheck` also checks that a file that reads still reads with more of it.** Cost if wrong: none, it is test code.
    - **`CheckDownsampled` takes any image, and accepts the memory limit as a reason only for a JPEG,** with a test of its own, `ADecodedImageThatIsReportedIsAFinding`. Cost if wrong: a finding that isn't one.
  - **The suite:** 5,549 in Release, 5,547 passed and the same 2 skipped: the baseline's 5,310 and 239 new test cases. The solution builds with no warning. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs (RG-01).

- **Task 6, the records:** this log, the plan, and the release index, with a row for #250 and the spec's approval.

- **The final review,** by a fresh reviewer for the whole branch, at `1f6ffd7`: nothing critical, two important findings and one minor. Its verdict was to merge once they are fixed.
  - **What it ran,** on its own copy: 18,000 random files, each against the pixels it was made from, with no difference; 1,489 GIF and BMP files found on the machine; 937 PNG and JPEG files, which give the same PDFs as `develop`, byte for byte; 240 documents through qpdf and pdfimages; 3.12 million damaged files, the slowest 0.45 s, and 260,000 more with both libraries instrumented, with no finding; and 12 mutants, of which the tests caught 10.
  - **Finding 1, important: a GIF was refused with all its pixels there.** Tk's demo picture `earth.gif` ends inside its last block, after the end code. Ruling 6 walked the blocks to their end, and called that damage.
  - **Finding 2, important: a BMP was refused for its profile.** Ruling 7 called a profile that runs past the end of the file damage. By IC-05 a profile is never the reason an image is refused.
  - **Both are fixed** in `ba24428`, with their tests first: seven cases failed, of `AFileCutAfterTheLastPixelIsRead`, `EachDamageHasItsMessage` and `AProfilePastTheEndOfTheFileIsIgnored`.
    - **The GIF:** what the file holds of its image data is decoded, and only a pixel that it lacks is damage, by its number. `earth.gif` now has Pillow's pixels, and so do three GIFs of the reviewer's: without a trailer, without the empty block too, and cut inside padding.
    - **The BMP:** it is drawn without the profile, and the `ColorProfileIgnored` diagnostic says that the profile runs past the end of the file.
    - **Mutants:** 6, all caught. Among them a cut block left out, a block's length not bounded, and a profile that ends with the file ignored.
    - **A note in IF-02,** and one at each of the plan's rulings 6, 7 and 9, say so.
  - **The suite,** after the fixes: 5,554 in Release, 5,552 passed and the same 2 skipped: the 5,549 and 5 new test cases, so 5,580 are expected on Linux. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs (RG-01).
  - **The minor, fixed** in `1354022` at the maintainer's request, before the pull request was opened. A pixel offset of 0 was tested only for a palette of 8 bits. The code was right, but two mutants passed the tests: the masks after a 40-byte header not counted, and the palette of a 24-bit file not counted. `AnOffsetOf0IsWhereThePixelsFollow` has a case for each, which compares the file with its twin that gives the true offset. Each case catches its mutant, and no other test does.
  - **The suite,** with those two cases: 5,556 in Release, 5,554 passed and the same 2 skipped, so 5,582 are expected on Linux. The gate files and those with object streams keep their hashes.
  - **What the reviewer left to judge stands,** by these rulings:
    - **Files that end before the last pixel, or have an index past the palette,** stay refused, as IF-02 says. Cost if wrong: a caller must repair a file that a browser draws in part.
    - **A BMP whose palette is shorter than its header says** stays refused, except with a 12-byte header (ruling 7). Cost if wrong: a rare file with too large a number of colours is refused.
    - **A GIF's code size of 1, a graphic control extension that isn't 4 bytes long, and stray bytes between blocks** stay refused, since GIF89a allows none of them. Cost if wrong: a rare broken file is refused that some viewers draw.
    - **OS/2's headers of 16 and 64 bytes, and `BI_ALPHABITFIELDS`,** stay refused by name, since BP-01 lists what is read. Cost if wrong: files from OS/2 and Windows CE must be converted.
    - **A 32-bit BMP without an alpha mask** stays opaque, as BP-01 says. Pillow writes a picture with transparency that way. Cost if wrong: such a picture loses its transparency.
    - **"Without loss"** stays in the docs, though channels of more than 8 bits are rounded to 8 (BP-01). Cost if wrong: a sentence is too strong for a rare kind of file.
    - **Different resolutions across and down** stretch a BMP, as they do a PNG (IM-03). Cost if wrong: a file with careless numbers looks stretched.
    - **A WebP or TIFF file** still gets the message to add the package, until P4.11 and P4.13 (ruling 2). No release comes between.
    - **The README** doesn't list the package yet, since it changes on release branches only. 0.14.0's must add it.
    - **The field that holds a registered reader** isn't volatile. It is one reference, written whole. Cost if wrong: a thread that races `Register` sees the message to add the package once.

- **CI** on pull request [#256](https://github.com/Maviray/pdf/pull/256):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [52149639059](https://github.com/Maviray/pdf/actions/runs/52149639059) | `d8daf0c` | Build failed on one test: 5,581 of 5,582 passed, none skipped, all but `EachKindMatchesPillow` for "RLE4, absolute". The tests without ICU didn't run. The allocation guard was within its ceilings: invoice 1,246,664 bytes, report 142,006,880, table 328,570,384, catalogue 617,957,928. The eighteen gate files in its `generated-pdfs` artifact keep 0.13.0's hashes, and the twenty files with object streams theirs |
  | [52149638927](https://github.com/Maviray/pdf/actions/runs/52149638927) | `d8daf0c` | Fuzz passed: `font`, `jpeg`, `png`, `gif` and `bmp` each an hour, from 18:06 to 19:06 UTC on 2026-12-27, with no finding. The two new targets reached 4,618 features in 2,339,476 runs (`gif`) and 6,084 in 6,194,312 (`bmp`) |
  | [52158303412](https://github.com/Maviray/pdf/actions/runs/52158303412) | `3e4113f` | Build passed, with the fix below: 5,583 of 5,583, none skipped; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,664 bytes, report 141,992,768, table 328,834,880, catalogue 617,937,432. The eighteen gate files in its `generated-pdfs` artifact keep 0.13.0's hashes, and the twenty files with object streams theirs |
  | [52158303450](https://github.com/Maviray/pdf/actions/runs/52158303450) | `3e4113f` | Fuzz passed: the same five an hour each, from 19:16 to 20:16 UTC on 2026-12-27, with no finding. `gif` reached 4,745 features in 4,372,092 runs, and `bmp` 6,120 in 8,389,514 |
  | [52165721155](https://github.com/Maviray/pdf/actions/runs/52165721155) | `a076dcd` | Build passed, on the CI record: 5,583 of 5,583, none skipped; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,664 bytes, report 142,152,776, table 328,827,512, catalogue 617,933,304. The eighteen gate files in its `generated-pdfs` artifact keep 0.13.0's hashes, and the twenty files with object streams theirs |
  | [52165720975](https://github.com/Maviray/pdf/actions/runs/52165720975) | `a076dcd` | Fuzz passed: the same five an hour each, from 20:18 to 21:18 UTC on 2026-12-27, with no finding. `gif` reached 4,705 features in 3,548,555 runs, and `bmp` 6,060 in 3,785,097 |

- **The test that failed in CI** was wrong, not the reader:
  - **The cause:** Pillow 12.1.1, which CI has from Ubuntu, loses the last pixel of an absolute run in `RLE4` whose count is odd. Pillow 13.0.0, with which the plan's measurements and the tests were made on Windows, doesn't. Files written by hand, with runs of 3 to 9 pixels, show it: 12.1.1 can't read the four with odd counts, and reads the three with even ones. On the test's own file, Windows' own decoder and Pillow 13.0.0 give the reader's pixels, all 247; 12.1.1 differs from them in 59.
  - **Red:** the test classes run on Windows with 12.1.1 failed in the same one case.
  - **The fix** (`6536d1b`), in the tests only: Pillow still checks `RLE4`'s absolute runs, in even counts. `AnAbsoluteRunOfAnOddCountHasItsLastPixel` checks runs of 3, 5 and 7, with their bytes and pixels written out. Their padding holds a colour past the palette, which would be damage if it were read.
  - **Green:** 197 of 197 with each of the two versions.
  - **The mutants:** 3, each caught by the new test alone: an odd run without its last pixel, one with too few bytes, and one that reads its padding.
  - **The suite:** 5,557 in Release, 5,555 passed and the same 2 skipped, so 5,583 are expected on Linux. The gate files and those with object streams keep their hashes.
