# #250 P4.10 The images package, GIF and BMP: execution log

Issue [#250](https://github.com/Maviray/pdf/issues/250). Plan: [2026-12-27-issue-250-images-package.md](../plans/2026-12-27-issue-250-images-package.md).

- **Approval:** the maintainer approved the plan on 2026-12-27: all six tasks, with local commits, and a question before the branch is pushed.
- **The branch:** `feature/250-images-package`, cut from `develop` at `f736fcb`, the merge of [#249](https://github.com/Maviray/pdf/pull/249).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `f736fcb`, in Release on Windows: 5,310 tests, 5,308 passed and 2 skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The eighteen gate files keep 0.13.0's hashes, and the twenty files with object streams theirs.
- **The mutants** ran in copies of the sources, not in the worktree. Every mutant below was caught, one of Task 5's by Task 2's tests.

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
