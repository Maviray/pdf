# #232 P4.6 The JPEG decoder: execution log

Issue [#232](https://github.com/Maviray/pdf/issues/232). Plan: [2026-12-25-issue-232-jpeg-decoder.md](../plans/2026-12-25-issue-232-jpeg-decoder.md).

- **Approval:** the maintainer approved the plan on 2026-12-25 ("approved. proceed"), and with it the amendment of the spec's JD-02: four components with any Adobe transform but 0 are YCCK.
- **The branch:** `feature/232-jpeg-decoder`, cut from `develop` at `31dc759`, the merge of [#237](https://github.com/Maviray/pdf/pull/237).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `31dc759`, in Release on Windows: 4,686 tests, 4,684 passed and 2 skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs.
- **The mutants** ran in copies of the sources, not in the worktree. Every mutant below was caught.

## 2026-12-25

- **Task 1, the tests' encoder and reference** (`c46569b`):
  - **Red:** with a stub for `Build`, all 14 of `TestJpegEncoderTests` failed.
  - **What was built:** `TestJpegEncoder` writes a JPEG of chosen quantized coefficients, in any sampling factors and any scans, sequential or progressive. `Pillow.ReadRaw` gives a JPEG's samples as Pillow decodes them. Five textures of 61 by 47 pixels, from `make_images.py`, join the test images: 4:2:0, 4:2:2 with restart markers, 4:4:4, progressive, and progressive CMYK, of 1,688, 1,914, 8,000, 1,524 and 4,262 bytes.
  - **Green:** `TestJpegEncoderTests`, 14 of 14, where Pillow reads the encoder's files, and `TestImagesTests`, 23 of 23. The 18 older images are byte for byte the same after `make_images.py` ran again.
  - **Rulings:**
    - **The encoder also has `Empty`, `Raw`, `ReversedAcTable` and accessors for its blocks,** which the tests of later tasks need. Cost if wrong: none, it is test code.
    - **`ReadRaw` writes to the temporary folder and deletes its file,** as CI uploads the folder of generated files, and each benchmark image takes 3 MB. Cost if wrong: none.

- **Task 2, the inverse DCT** (`fae507d`):
  - **Red:** on a stub that writes 0, 13 of `InverseDctTests`' 16 failed; the other 3 expect 0.
  - **What was built:** ruling 10's transform, in 64-bit integers, rounded once.
  - **Green:** 16 of 16.
  - **The mutants:** no rounding term, 32-bit integers between the passes, one constant for another, and one quantizer for all 64 coefficients.

- **Task 3, sequential JPEGs** (`e7491ff`):
  - **Red:** on stubs, 69 of 75 tests failed. The other 6, five Huffman tables that aren't valid and the huge frame with little data, pass on a stub that gives nothing, so mutants show they can fail.
  - **What was built:** `JpegDecoder.Decode`, which gives samples or one reason, and never throws for a file; the Huffman tables, the bit reader, the components and the scans; and `JpegImage.Colours`. What `JpegImage` writes doesn't change.
  - **Green:** 75 of 75, and `JpegImageTests`, `JpegProfileTests` and `DamagedJpegTests` pass unchanged.
  - **The mutants:** 17. Two passed at first, and showed two gaps in the tests, which are closed:
    - a DC difference of 12 bits accepted, as the test's value was out of range for another reason too;
    - a scan of one component that counts the blocks of whole MCUs, as at 45 pixels across both counts are 6.
  - **Rulings:**
    - **"Grey with factors" is 37 by 37 pixels, not 45 by 37,** for that second gap. Cost if wrong: none.
    - **The plan's mutant "the quantizers read at each scan" moved to Task 5.** A sequential component has one scan, and its blocks are transformed as they are read, so the mutant changes nothing here. Cost if wrong: none.

- **Task 4, upsampling and colours** (`330a576`):
  - **Red:** the 9 tests that interpolate or convert failed. The repeated steps and the colours passed, as Task 3 has them.
  - **What was built:** rulings 11 and 12, in `JpegSamples.CopyRow`.
  - **Green:** `JpegSamplesTests` and `JpegImageTests`, 83 of 83.
  - **The mutants:** 11, among them each axis rounded on its own, the plane's stride for its width, Cb and Cr swapped, and YCCK for a transform of 2 only.
  - **Rulings:**
    - **`HalfOfBothIsInterpolatedOnce` has rows of (0, 90) and (198, 32),** not the plan's (0, 100) and (200, 40), where rounding each axis on its own gives the same samples. Cost if wrong: none, as the samples expected are worked out in sixteenths apart from the code.
    - **Two tests more than the plan's:** `HalfTheHeightIsInterpolated` and `EachPixelIsConvertedFromItsOwnChroma`. Cost if wrong: none.

- **Task 5, progressive JPEGs** (`24be723`):
  - **Red:** all 55 tests of `ProgressiveJpegTests` failed with "it is progressive".
  - **What was built:** ruling 7, with each component's coefficients, a mask of the nonzero ones for each block, and the low bits still to come for each coefficient.
  - **Green:** 55 of 55, after two of the tests were put right: a band of 1 to 16 that a run of 16 zeros fills isn't damaged, and the test's encoder can't send a DC difference of 12 bits.
  - **The mutants:** 16, among the plan's four and Task 3's.
  - **Rulings:**
    - **A refined DC value is checked against ruling 6's range too,** not only the first scan's: -1 sent from Al 12 stands for -4,096 to -1. Cost if wrong: a file whose DC values pass twice what 8-bit samples give is written as it is.
    - **The end-of-band run that isn't reset at a restart has a test of its own,** `ARunLongerThanItsIntervalEndsWithIt`: the encoder ends its runs before a restart, so the plan's `RefinementsGiveTheSameSamples` can't catch it. Cost if wrong: none.
    - **`JpegScan`, a record of a scan's header,** is a file more than the plan's. Cost if wrong: none.
    - **Four tests more than the plan's:** `BandsMaySplitDifferentlyInARefinement`, `TheLargestValuesDecode`, `ALaterQuantizerTableChangesNothing` and `ARefinedDcValueStaysInRange`. Cost if wrong: none.

- **Task 6, Pillow, damage, time and the fuzz target** (`e02d537`):
  - **Red:** `TheJpegTargetDecodesWhatItReads` didn't build, `TheSeedsAreTheBuildersFiles` missed the first new seed, and `RefinementsAtTheLimitDecodeInTenSeconds` failed: it took 21.3 s.
  - **The slow refinements:** the file has 882 scans of 1,340,964 blocks each, nearly all in end-of-band runs, and each block went through the loop that counts MCUs, 18 ns at a time. A band's scan now passes a run at once, up to the end of its row or its interval, and in a refinement reads only the blocks' masks.
  - **Against Pillow** 13.0.0, every file is within ruling 13. The largest difference and the mean:

    | Files | Largest | Mean |
    | --- | --- | --- |
    | The 18 older test images | 0 | 0 |
    | `texture-420.jpg` and `texture-progressive.jpg` | 3 | 0.077 |
    | `texture-422-restarts.jpg` | 3 | 0.194 |
    | `texture-444.jpg` | 3 | 0.030 |
    | `texture-cmyk-progressive.jpg` | 1 | 0.020 |
    | The ten benchmark JPEGs | 3 | 0.100 to 0.104 |
    | The encoder's files, luma at 1 by 1, 2 by 2, 4 by 1, 1 by 4, 3 by 1 and 1 by 3 | 2 | 0.019 to 0.075 |
    | Luma at 2 by 1 and at 1 by 2 | 3 | 0.152 and 0.150 |
    | 2 by 2 with chroma at 2 by 1 and 1 by 2 | 3 | 0.149 |
    | 4 by 1 with chroma at 2 by 1 and 1 by 1 | 2 | 0.082 |
    | YCCK, and four components with a transform of 1 | 2 | 0.058 and 0.016 |
  - **Damage:** each byte of four files set to 0x00, 0x7F, 0x80 and 0xFF, one at a time: 10,604 changes. Of the changed files that read, 7,360 decode and 2,553 have a reason; none has both or neither, and nothing is thrown.
  - **Time** (Windows, Release), at the limit of DS-06: the refinements, a file of 276,243 bytes, 0.75 s; the sequential grey of 16,384 by 16,384, 1,048,712 bytes, 0.88 s. The ten benchmark JPEGs, 1,200 by 900 at 4:2:0, decode in 5.1 ms each on average, and their rows take 5.9 ms more.
  - **The seeds:** `seed-scans-sequential-with-restarts`, `seed-scans-progressive-refined`, `seed-scans-ycck`, `seed-scans-grey-progressive` and `seed-texture-420.jpg`, 464 to 1,688 bytes. No other corpus file changed.
  - **The fuzz run:** 5 minutes of the `jpeg` target on Windows, 3,166,483 runs, with no finding. The corpus it ended with, 674 files, reaches every reason the decoder gives.
  - **The mutants:** 16: Task 5's of the scans again, as their code changed, and among the new ones chroma repeated, which 19 comparisons with Pillow catch, and the coefficients read instead of the mask, which only the timing test does. One passed at first, a reason that names the first MCU of a run for damage in a later one; `DataThatEndsInARunNamesItsBlock` catches it now.
  - **Ruling:** "sequential with restarts" has an interval of 1 MCU, not the plan's 2: the file has 2 MCUs, so an interval of 2 has no marker. Cost if wrong: none.
  - **The suite:** 4,942 in Release, 4,940 passed and the same 2 skipped: the baseline's 4,686 and 256 new test cases. The solution builds with no warning. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs (RG-01).

- **Task 7, the records:** this log; the release index, with a row for #232 and #231's minors merged; #237's last CI run, in [#231's log](2026-12-24-issue-231-profile-tags.md); and the spec, with JD-02's amendment and its status.

- **The final review,** by one fresh reviewer on the whole branch, `31dc759..9177523`. It read all the product code, the new tests, the plan, the spec and the rulings, and ran a copy of the sources, on Windows, against Pillow 13.0.0:
  - **1,500 random files of the tests' encoder,** of 1 to 89 pixels a side, with random factors, intervals, bands and refinements: all decode. In the 1,157 where libjpeg is a fair reference, the largest difference is 4.
  - **500 files that Pillow wrote,** of quality 1 to 100: all decode, the largest difference 4, save in four files whose chroma is 2 samples wide or less, where ruling 11 says Pillow isn't the reference.
  - **455 `.jpg` files of programs installed on the machine:** 453 decode, none more than 3 off; the other two aren't JPEGs.
  - **3.16 million changed files in 50 seconds:** none threw, and none took more than 0.016 s.
  - **Small hostile files at the limit:** none took over 1 s to decode.

  Its verdict: ready to merge. It didn't run the suite, the gate files or the fuzz harness, and nothing but Windows; those are this log's and CI's.
  - **Critical:** none.
  - **Important:** none.
  - **Rulings on what the reviewer set aside:**
    - **Two components with one id are refused,** as ruling 5 says. Cost if wrong: such an image is written as it is.
    - **A progressive file that never sends every bit is refused,** as JD-01 and ruling 7 say. Cost if wrong: as above.
    - **A file without Huffman tables, as some frames of motion JPEG are, is refused:** T.81 has the file define them. Cost if wrong: as above.
    - **A damaged table after the last scan refuses the image,** and the reason names the scan after the last, as ruling 5 words it. Cost if wrong: as above, and a reason that reads oddly.
    - **An MCU of more than 10 blocks is accepted,** as ruling 8 says. Cost if wrong: none, as its samples are known.
    - **Half along one axis with a third or a quarter along the other** differs from Pillow, as ruling 11 says. Cost if wrong: chroma a little smoother or coarser than a viewer shows, in files no common encoder writes.
    - **An `OutOfMemoryException` on a machine without 256 MiB isn't caught:** DS-06 sets the limit, and a PNG has the same. Cost if wrong: such a machine can't write the document.
    - **The limit bounds samples, not pixels,** so a file of 1 MB may have 476 megapixels, 0.9 s to decode and 2.5 s for its rows: DS-06 is written so, and P4.8 counts the scaler's rows and times it. Cost if wrong: a slower image, bounded by the header's 65,535 a side.
  - **Minors, for the maintainer:**
    1. **Two things have no test, though the code is right in both:** a `DRI` between scans, which JD-01 names, and Huffman tables 2 and 3, of ruling 9. A mutant of each passes the decoder's tests.
    2. **"Bytes after the last MCU" doesn't reach the code that skips them:** its three bytes fit in the bit reader's read-ahead. A mutant that doesn't skip a leftover `FF 00` passes, and throws out of `Decode` for a file with 20 leftover bytes and an `FF 00`.
    3. **The tolerance of 1 for samples as stored is too tight for CMYK with subsampled components,** which are interpolated too: 9 of the reviewer's files differ by 2. No test image is of that kind today, so nothing fails.

- **CI** on pull request [#238](https://github.com/Maviray/pdf/pull/238). It changes `src/Maviray.Pdf/Imaging`, the fuzz harness and the corpus, so Fuzz runs with Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51800376160](https://github.com/Maviray/pdf/actions/runs/51800376160) | `5da8588` | Build passed, restoring veraPDF and Mustang from the cache: 4,968 of 4,968, none skipped, #237's 4,712 and the 256 new test cases, with Pillow 12.1.1; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,062,560, table 328,830,304, catalogue 617,937,056. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51800376181](https://github.com/Maviray/pdf/actions/runs/51800376181) | `5da8588` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 14:33 to 15:34 UTC on 2026-12-25, with no finding. `jpeg`, which now decodes, made 34,089,796 runs |
  | [51808064974](https://github.com/Maviray/pdf/actions/runs/51808064974) | `f044469` | Build passed, on the CI record: 4,968 of 4,968, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,081,456, table 328,826,816, catalogue 617,921,440. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51808064983](https://github.com/Maviray/pdf/actions/runs/51808064983) | `f044469` | On the CI record. Fuzz passed: `font`, `jpeg` and `png` each an hour, from 15:35 to 16:36 UTC on 2026-12-25, with no finding |

- **The review's minors, fixed** at the maintainer's request, on 2026-12-25, after [#238](https://github.com/Maviray/pdf/pull/238) merged as `2a4de80`, on `feature/232-review-minors`, cut from that merge. The baseline is #238's 4,942 in Release, 2 skipped on Windows: the tree of `2a4de80` is that of `f044469`, which differs from the last tree the suite ran on, `9177523`'s, only in this log and the release index. All three are gaps in the tests, and nothing under `src` changes.
  - **Restart intervals and Huffman tables** (minor 1, `cc6395a`). `TestJpegEncoder` gains `NextInterval`, a `DRI` between two scans, and `HuffmanTables`, the tables that a component uses. Tables 1 to 3 hold their symbols in another order than table 0, so reading the wrong one doesn't decode. The files it wrote before keep their bytes, as table 0 is as it was and the others are written only when used.
    - **The encoder, against Pillow:** `PillowReadsChangedIntervalsAlike` and `PillowReadsEachHuffmanTableAlike`. The file with tables 2 and 3 is an extended one, where T.81 allows them.
    - **The decoder:** `AnIntervalCountsForTheScansAfterIt` goes from no interval to 4 MCUs, to 7, and to none again. `EachComponentReadsItsOwnHuffmanTables` gives each of four components its own pair, in a baseline frame and in an extended one, as ruling 9 reads all four tables in every frame.
    - **No red:** the decoder was right, so both passed at once, and mutants show what they hold. Eight fail them: only the first interval counts; none counts after a scan; an interval of 0 is ignored; `DHT` refuses tables 2 and 3, or puts them in 0 and 1; a scan takes DC tables 2 and 3 as 0 and 1, or AC tables; and the AC table has the DC table's number. Only the last fails another test too.
  - **Bytes left after a scan** (minor 2, `8304cb9`). `WhatIsNotDamageDecodes` has a new row, "bytes past the read-ahead between two scans": 20 bytes, a stuffed `FF`, and one after a fill byte. It passed at once too. Two mutants of `NextMarker` fail it alone: one that takes a leftover `FF 00` for a marker, and one that passes only one fill byte. A third, which takes a leftover restart marker for the next segment, fails the row that was there for it.
  - **The tolerance against Pillow** (minor 3, `d73deb2`). An interpolated sample, as stored, may differ by 2, and any other by 1. This adds a row to ruling 13's table, which stays as it was, as the plan is frozen. 2 is the most there can be: the inverse DCTs are within 1 of each other, and libjpeg rounds down some of the halves that the decoder rounds up.
    - **Three new rows** of `EachSamplingFactorMatches`, all with Adobe's transform 0: CMYK of `22 11 11 22`; and CMYK of `12 11 11 12` and RGB of `12 11 11`, both with quantizers of 16.
    - **Red:** with the tolerance of 1, the two rows with quantizers of 16 fail, each with one sample that differs by 2. **Green** with 2.
    - **How the rows were found:** of 960 files of the encoder, with eight sets of factors, four sizes and quantizers of 1 to 30, 11 have a sample that differs by 2, and none more. The first rows tried had MCUs of 11 to 13 blocks, which Pillow refuses, as T.81 allows 10.
  - **The suite:** 4,951 in Release, 4,949 passed and the same 2 skipped on Windows: the baseline's 4,942 and 9 new test cases, so 4,977 are expected on Linux. The solution builds with no warning. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs (RG-01).

- **CI** on pull request [#239](https://github.com/Maviray/pdf/pull/239). It changes only tests and docs, so Fuzz doesn't run:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51827679841](https://github.com/Maviray/pdf/actions/runs/51827679841) | `adbd0dd` | Build passed, restoring veraPDF and Mustang from the cache: 4,977 of 4,977, none skipped, #238's 4,968 and the 9 new test cases, with Pillow 12.1.1; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,062,664, table 328,777,440, catalogue 617,927,496. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51828560574](https://github.com/Maviray/pdf/actions/runs/51828560574) | `cd17007` | Build passed, on the CI record: 4,977 of 4,977, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,060,552, table 328,861,080, catalogue 617,952,752. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
