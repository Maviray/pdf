# #234 P4.8 Downsampling: execution log

Issue [#234](https://github.com/Maviray/pdf/issues/234). Plan: [2026-12-26-issue-234-downsampling.md](../plans/2026-12-26-issue-234-downsampling.md).

- **Approval:** the maintainer approved the plan on 2026-12-26 ("yes").
- **The branch:** `feature/234-downsampling`, cut from `develop` at `443d31a`, the merge of [#241](https://github.com/Maviray/pdf/pull/241).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `443d31a`, in Release on Windows: 5,066 tests, 5,064 passed and 2 skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs.
- **The mutants** ran in copies of the sources, not in the worktree. Every mutant below is caught.

## 2026-12-26

- **Task 1, the area average** (`75d2688`):
  - **Red:** on stubs, all 9 cases of `AreaScalerTests` failed.
  - **What was built:** `AreaScaler`, by ruling 1, with `SampleFormat` and `SampleRow`.
  - **Green:** 9 of 9, random images against the average in rational numbers among them.
  - **The mutants:** 6: a half rounded down; colours not weighted by their alpha; the plain average only where the alphas add up to 0; sums of 32 bits; rounding after each axis; and a mask of 1 byte whatever its depth.

- **Task 2, a JPEG and a PNG scaled** (`c322a9a`):
  - **Red:** on stubs, 121 of 278 cases failed; the others are of the classes it changes.
  - **What was built:** `ImageStreams`, an image's colours and soft mask as they are written; `PngSamples`, a PNG's samples expanded; `RasterImage.AsItIs` and `Downsampled`, with DS-06's count; and `PdfFileWriter.Encoded`, which compresses a stream as the writer does, so that two can be compared.
  - **Green:** 278 of 278.
  - **The mutants:** 12.
  - **Rulings:**
    - **`Encoded`'s buffer starts at the data's length.** A growing one would hold data that Deflate can't shorten up to three times, and ruling 6 counts it once. Cost if wrong: a PNG takes up to its size more memory while it is compared.
    - **The limit and its words are `RasterImage.OverTheLimit`'s,** as both formats need them. Cost if wrong: a name.
    - **The first six entries of an image's dictionary are written in one place,** which a shadow's image uses too. Cost if wrong: none, as no file changes.

- **Task 3, each image written once, at the size its draws need** (`69c7635`):
  - **Red:** on stubs, 26 of 34 cases failed.
  - **What was built:** `ImageDownsampling`, by ruling 2, and `ImageResources.WriteAll`, which the document calls when it closes, after the fonts.
  - **Green:** 193 of 193, with the classes it changes.
  - **The mutants:** 14. Two passed at first, and showed gaps in the tests, which are closed:
    - a plain ceiling: a square root halves the error of a single turn, so the test now turns each draw and turns it back too;
    - a threshold against the need rounded up, which differs only where the need isn't whole: 226 pixels on 72.1 points.
  - **Rulings:**
    - **A draw at 1.6 times the setting shows that the smaller is kept,** and not one at twice, as the plan's table had it: there the scaled palette image is the smaller, 518 bytes against 587. At 1.6 times it takes 2,870. Cost if wrong: none, a test only.
    - **A tie has a test of its own,** `AsManyBytesKeepTheFile`. Cost if wrong: none.

- **Task 4, the setting and its diagnostic** (`2ded700`):
  - **Red:** on stubs, 15 of 19 cases failed. The other 4 pin what doesn't change.
  - **What was built:** `SettingsBuilder.DownsampleImages`, `DiagnosticKind.ImageNotDownsampled`, and the place of each file's first draw, by rulings 7 and 8. The spec's DS-06 and DS-07 have dated notes, from rulings 3 and 6.
  - **Green:** 102 of 102, with the classes it changes.
  - **Without the setting, nothing changes:** a document of 46 images, five JPEGs and a PNG of every colour type and bit depth, interlaced and transparent ones too, has the SHA-256 that a copy of `443d31a` gave it: `74d75003342ae5b0fc1cb0cf09d6ae949e0a8fd358fff651c2372899d92998a8`.
  - **With it,** a document of four images, all scaled, has this one, for both platforms: `3e7d4bab6b8b9e189092adbb4b1cd04ceccfda1c6ed28e9b1a5f2f41667082d8`.
  - **PDF/A-2b** takes all 46 scaled: qpdf and veraPDF pass, and `pdfimages -list` gives each its new size, its bits, its components and its encoding.
  - **The mutants:** 10: the place of the last draw; a path built for each draw; a diagnostic for a file kept as smaller; the first call kept; a quality that is always 85; no places kept, in the sink and in the document; and a resolution of 0, an infinite one and a quality of 101 let through.

- **Task 5, damaged files and the fuzzer** (`4839197`):
  - **Red:** on stubs, the 10 new cases failed.
  - **What was built:** `FuzzTargets.WriteDownsampled` and `CheckDownsampled`. The `jpeg` target writes each JPEG it read with the setting on too, and checks what is reported against what the decoder gave.
  - **Green:** 79 of 79, the corpus among them. `EveryByteChangeIsScaledOrKept` writes every file that reads, of four values for each byte of eight JPEGs.
  - **The mutants:** 3: a refusal that isn't reported; one that writes no image; and a scaled image that is reported.
  - **Rulings:**
    - **The target stretches the image over its box,** where the plan had `Contain`: a JPEG of extreme density would be too thin to be drawn, and an image that isn't drawn is never reported, which would be a false finding. Cost if wrong: none in the library.
    - **`WriteDownsampled` returns the document too,** for the tests to look into. Cost if wrong: none.
    - **The harness ran only its corpus on this machine,** with no finding. Then an antivirus program removed the unsigned harness, 10 seconds into four runs of a minute, so it wasn't run again. The same contract ran in the tests' own process instead, on 747,508 random changes of the corpus: 671,259 were accepted, 578,793 decoded, the slowest took 29 ms, and there was no finding. Cost if wrong: CI's Fuzz run, coverage-guided and an hour long, finds it instead.

- **The suite:** 5,269 in Release, 5,267 passed and the same 2 skipped on Windows: the baseline's 5,066 and 203 new test cases, so 5,295 are expected on Linux. The solution builds with no warning. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs (RG-01).
- **The measurement** (Windows, Release), the best of six runs: a one-page document of one picture, 4,000 by 3,000 pixels, drawn 8 cm wide. The picture is a generated one: the benchmarks' `catalogue-01.jpg`, of 1,200 by 900, enlarged with Pillow, with noise added. A photo takes more or less, by its detail: of 27 pictures that come with Windows, scaled to as many pixels with Pillow at 85, each took 1 to 36 KB.

  | Picture | Without | At 150 | At 300 |
  | --- | --- | --- | --- |
  | JPEG, 4:2:0 | 2,964,581 bytes, 6 ms | 18,358 bytes, 224 ms | 50,881 bytes, 245 ms |
  | JPEG, 4:4:4 | 5,306,300 bytes, 11 ms | 26,644 bytes, 285 ms | 78,036 bytes, 336 ms |
  | JPEG, progressive, 4:2:0 | 2,637,427 bytes, 5 ms | 18,358 bytes, 270 ms | 50,881 bytes, 284 ms |

  And with PNGs of the same picture, at 2,000 by 1,500. The palette image is kept as it is at 300, where it would take more scaled:

  | PNG | Without | At 150 | At 300 |
  | --- | --- | --- | --- |
  | PNG, RGB | 4,727,351 bytes, 96 ms | 440,050 bytes, 205 ms | 1,707,911 bytes, 242 ms |
  | PNG, RGB with alpha | 8,099,096 bytes, 449 ms | 475,937 bytes, 598 ms | 1,786,080 bytes, 639 ms |
  | PNG, a palette of 64 colours | 205,253 bytes, 2 ms | 134,893 bytes, 65 ms | 205,253 bytes, 49 ms |

- **Task 6, the records:** this log; the release index, with a row for #234, #233's minors merged and a line for the release notes; and #241's last CI runs, in [#233's log](2026-12-25-issue-233-jpeg-encoder.md).

- **The final review,** by one fresh reviewer on the whole branch, `443d31a..eba4dbf`. It read the code, the tests, the plan, the spec and the rulings, and ran copies of the sources on Windows:
  - **An area average of its own,** in rational numbers, on 8 scaled PNGs: all 346,881 samples are the same, and so is every size.
  - **77 pages of JPEGs,** in all eight orientations and under seven transforms, rendered with and without the setting: the RMS difference is at most 2.9 of 255, along edges.
  - **16 documents of its own,** without the setting, on `443d31a` and on this branch: the same bytes.
  - **Thin and tiny images, 4,385 changed PNGs, and 16 saves side by side:** no crash, and the same bytes from each save.

  Its verdict: ready to merge with fixes. It didn't repeat the suite or the gate files, and didn't run an e-invoice.
  - **Critical:** none.
  - **Important:** one, fixed.
    - **The comparison held a transparent PNG twice.** A PNG that PDF can't read as it is is decoded once more to compare its size, and its compressed copy got a buffer as long as its samples. Ruling 6 counts neither, and a document could fail that writes without the setting. An RGBA PNG of 8,000 by 8,000 pixels, 264,642 bytes of one colour, in a document under a heap limit of 300 MiB:

      | | Without the setting | With it |
      | --- | --- | --- |
      | Before | written | `OutOfMemoryException`, and under 450 MiB too |
      | Now | written | written |
    - **The fix** (`1c7aeb6`)**:** the original only matters while it is no longer than the scaled image, so both of its streams are compressed into one buffer of that length, `BoundedBuffer`, which drops what it holds once more is written. The data is still handed over whole, so no file changes.
    - **Red:** 8 cases on stubs, `ComparingHoldsNoMoreThanTheScaledImage` for six kinds of PNG among them. A first version, with a buffer for each stream, failed for the palette. **Green:** 169 of 169, with the classes it changes.
    - **The mutants:** 6: no limit on what is held; a buffer for each stream; a tie that takes the scaled image; streams written as they are left out of the measure; a buffer that is over at its limit; and a mask that starts at the colours.
  - **Rulings on what the reviewer set aside:**
    - **Extreme PNGs take seconds:** 1 by 250,000,000 pixels 6.6 s with the setting and 2.5 s without. The limit bounds them. Cost if wrong: a crafted PNG costs seconds.
    - **An RGBA PNG of noise, 8,000 by 8,000, takes 2.6 GB without the setting,** as the writer's buffer for a stream grows by doubling. It is older than this branch. Cost if wrong: such a PNG can fail a document, as it can today.
    - **An image too thin to be drawn isn't reported either,** as it isn't written. Cost if wrong: none.
    - **One draw within 1.5 times keeps the whole file for every draw,** as DS-02 says, and the docs. Cost if wrong: a larger file.
    - **The ratio is rounded to four decimals,** so 1.50004 counts as 1.5, by ruling 2. Cost if wrong: none that shows.
    - **A handler that throws stops the save,** as for every other diagnostic. `Save(path)` keeps the old file. Cost if wrong: none new.
    - **Without compression, a raw scaled PNG is compared with the file's compressed data,** by ruling 5. Cost if wrong: none, the shorter is written.
    - **The `png` fuzz target doesn't use the setting,** which the spec asks of JPEGs only. A PNG that reads always decodes. Cost if wrong: a PNG that fails only when it is scaled is found later.
    - **The pinned hash on Linux and the hour of fuzzing** are CI's to show, before the merge.
    - **The random changes of Task 5 have no record but this log.** CI's Fuzz run is the record. Cost if wrong: none.
  - **Minors, for the maintainer:**
    1. **Two mistakes in the sizes would pass the tests:** a side's length taken from the wrong pair of the matrix's numbers, where a scale of its own for each axis is around a turn, and the mean of the two ratios in place of the higher. The code is right in both.
    2. **A comment in `AreaScaler` gives a bound that is half the real one:** grey with a 16-bit alpha has up to 2^26 pixels, so the largest sum is under 2^58, as ruling 1 says. Nothing overflows.
    3. **The photos of the measurement above are generated pictures,** and the release notes' "18 KB" comes from one. 27 pictures that come with Windows, scaled to as many pixels with Pillow at 85, came to 1 to 36 KB.
    4. **The setting's docs don't say what it costs** in memory and time for each image.
    5. **A line of a doc comment in `PdfDocumentWriter`** is 167 characters long.
  - **The suite,** after the fix: 5,277 in Release, 5,275 passed and the same 2 skipped on Windows, with the 8 new test cases, so 5,303 are expected on Linux. The solution builds with no warning. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs.
- **CI** on pull request [#242](https://github.com/Maviray/pdf/pull/242):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51918953029](https://github.com/Maviray/pdf/actions/runs/51918953029) | `0e55bb7` | Build passed: 5,303 of 5,303, none skipped, so the pinned hashes of the setting's documents are the same on Linux; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,664 bytes, report 142,062,520, table 328,564,624, catalogue 617,933,216. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51918953110](https://github.com/Maviray/pdf/actions/runs/51918953110) | `0e55bb7` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 08:01 to 09:01 UTC on 2026-12-26, with no finding. The `jpeg` target, which now scales down too, reached 9,174 features in 49,965,788 runs, against 7,025 in [#241's last hour](https://github.com/Maviray/pdf/actions/runs/51872857147) |
  | [51925571234](https://github.com/Maviray/pdf/actions/runs/51925571234) | `130e258` | Build passed, on the CI record: 5,303 of 5,303, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,246,664 bytes, report 142,143,992, table 328,826,992, catalogue 617,928,312. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51925571169](https://github.com/Maviray/pdf/actions/runs/51925571169) | `130e258` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 09:04 to 10:04 UTC on 2026-12-26, with no finding |

- **The review's minors, fixed** at the maintainer's request, after [#242](https://github.com/Maviray/pdf/pull/242) merged as `c5c03e0`, on `feature/234-review-minors`, cut from that merge. The baseline is #242's 5,277 in Release, 2 skipped on Windows: the merge's tree is that of `130e258`. No code changes, only tests, comments and docs.
  - **The two mistakes in the sizes** (minor 1, `f2be8aa`). The code was right, so mutants show what the new cases hold: each of the two mistakes is now caught, by its new case and by no other of the 64 tests of the sizes and the setting.
    - **`AScaleAroundATurnCountsForBothSides`:** 800 by 500 pixels on 144 by 90 points, with a scale of 0.5 across and 0.9 down, and a turn of 30 degrees. With the scale inside the turn the image gets 150 by 169 pixels, and with the scale around it 188 by 154. Lengths from the wrong pair of the matrix's numbers fail it.
    - **`EachAxisIsOnItsOwn`:** 240 by 150 pixels on an inch by an inch, at 1.6 times the resolution across and exactly at it down, become 150 by 150. The mean of the two ratios would keep them all.
  - **The bound in `AreaScaler`'s comment** (minor 2, `c759404`): 2^26 pixels, and a sum under 2^58, as ruling 1 says.
  - **What the measured picture is** (minor 3): the measurement above says how it was made, and what 27 others took, and the release notes call it a test picture.
  - **What the setting costs** (minor 4, `c759404`): its docs say that an image can take up to 256 MiB while it is written, that a JPEG of 12 megapixels takes a few tenths of a second, by the measurement above, and to leave the setting off where there is less memory to spare.
  - **The long line in `PdfDocumentWriter`** (minor 5, `c759404`) is wrapped.
  - **The suite:** 5,279 in Release, 5,277 passed and the same 2 skipped on Windows: the baseline's 5,277 and 2 new test cases, so 5,305 are expected on Linux. The solution builds with no warning. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs (RG-01).
- **CI** on pull request [#243](https://github.com/Maviray/pdf/pull/243), which merged as `ab67104` once both runs had passed, so it has no run on a CI record:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51939181204](https://github.com/Maviray/pdf/actions/runs/51939181204) | `dc4e6bb` | Build passed: 5,305 of 5,305, none skipped, #242's 5,303 and the 2 new test cases; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,664 bytes, report 142,195,712, table 328,827,048, catalogue 617,924,592. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51939181168](https://github.com/Maviray/pdf/actions/runs/51939181168) | `dc4e6bb` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 11:10 to 12:10 UTC on 2026-12-26, with no finding |
