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
- **The measurement** (Windows, Release), the best of six runs: a one-page document of one photo, 4,000 by 3,000 pixels, drawn 8 cm wide:

  | Photo | Without | At 150 | At 300 |
  | --- | --- | --- | --- |
  | JPEG, 4:2:0 | 2,964,581 bytes, 6 ms | 18,358 bytes, 224 ms | 50,881 bytes, 245 ms |
  | JPEG, 4:4:4 | 5,306,300 bytes, 11 ms | 26,644 bytes, 285 ms | 78,036 bytes, 336 ms |
  | JPEG, progressive, 4:2:0 | 2,637,427 bytes, 5 ms | 18,358 bytes, 270 ms | 50,881 bytes, 284 ms |

  And the same with PNGs of 2,000 by 1,500. The palette image is kept as it is at 300, where it would take more scaled:

  | PNG | Without | At 150 | At 300 |
  | --- | --- | --- | --- |
  | PNG, RGB | 4,727,351 bytes, 96 ms | 440,050 bytes, 205 ms | 1,707,911 bytes, 242 ms |
  | PNG, RGB with alpha | 8,099,096 bytes, 449 ms | 475,937 bytes, 598 ms | 1,786,080 bytes, 639 ms |
  | PNG, a palette of 64 colours | 205,253 bytes, 2 ms | 134,893 bytes, 65 ms | 205,253 bytes, 49 ms |

- **Task 6, the records:** this log; the release index, with a row for #234, #233's minors merged and a line for the release notes; and #241's last CI runs, in [#233's log](2026-12-25-issue-233-jpeg-encoder.md).
