# #233 P4.7 The JPEG encoder: execution log

Issue [#233](https://github.com/Maviray/pdf/issues/233). Plan: [2026-12-25-issue-233-jpeg-encoder.md](../plans/2026-12-25-issue-233-jpeg-encoder.md).

- **Approval:** the maintainer approved the plan on 2026-12-25 ("approved. proceed").
- **The branch:** `feature/233-jpeg-encoder`, cut from `develop` at `dbcd1f8`, the merge of [#239](https://github.com/Maviray/pdf/pull/239).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `dbcd1f8`, in Release on Windows: 4,951 tests, 4,949 passed and 2 skipped, `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs.
- **The mutants** ran in copies of the sources, not in the worktree. Every mutant below is caught.
- **Nothing calls the encoder yet:** P4.8 does, so no document changes.

## 2026-12-25

- **Task 1, the forward DCT** (`0ecd07e`):
  - **Red:** on a stub that writes 0, 8 of the 11 cases of `ForwardDctTests` failed; the other 3 expect 0.
  - **What was built:** ruling 6's transform, in 64-bit integers, rounded once with the quantization. The constants that it shares with `InverseDct`, and the zigzag order, moved to `DctConstants`.
  - **Green:** 11 of 11, and `InverseDctTests` and `JpegDecoderTests` pass unchanged but for a helper.
  - **The mutants:** 6: no half added, a half rounded down, a negative half rounded to 0, two constants swapped, no zigzag, and one quantizer for all 64 coefficients.
  - **Rulings:**
    - **`EachCoefficientHasItsOwnQuantizer` compares with the exact transform,** divided by its quantizer, within 0.51, and not with the transform's own output at quantizers of 1: that version passed on the stub. Cost if wrong: none, a test only.
    - **The exact transform and the zigzag path are a test helper, `ExactDct`,** which the tests of both transforms use. Cost if wrong: none.

- **Task 2, the quantization tables and the Huffman codes** (`56b6916`):
  - **Red:** on stubs, all 8 cases failed.
  - **What was built:** `JpegQuantizers`, by ruling 7, and `JpegHuffmanCodes`, by ruling 9.
  - **Green:** 8 of 8.
  - **The mutants:** 10. One passed at first, a tie that takes the smallest symbol, which the ruling below is about.
  - **Ruling:** the plan's hand example for ties gave the same codes whichever symbol a tie takes. It is now counts of 10 for 5, 4 for F0, 2 for 1 and 2, and 1 for 0, where the tie decides which of 1 and 2 has the shorter code, and the plan's table says so. Cost if wrong: none, a test only.

- **Task 3, the encoder** (`83847de`):
  - **Red:** on stubs, all 59 new cases failed.
  - **What was built:** `JpegEncoder.Encode`, by rulings 1 to 5, 8, 10 and 11; `JpegBitWriter`; and `JpegSamples.LumaFactors`, the sampling factors that keep a file's own chroma.
  - **Green:** `JpegEncoderTests`, `JpegSamplesTests`, `JpegDecoderTests` and `JpegImageTests`, 174 of 174. Read back by the library's decoder, smooth images in grey and CMYK are exact at quality 100, and RGB within 3.
  - **The mutants:** 20. Three passed at first, and showed three gaps in the tests, which are closed:
    - a Cb or Cr of 256, which the decoder's own limit of 255 hides;
    - zeros instead of ones to the end of the last byte, which no decoder looks at;
    - an MCU's blocks of Y taken from the wrong rows, as the test's image hardly changed from row to row.
  - **Rulings:**
    - **Two tests more than the plan's,** for the first two gaps: `ChromaIsHeldTo255` compares the files of 255 and 254, which round to the same Y, Cb and Cr, and `TheLastByteIsFilledWithOnes` pins a scan of one byte, `3F`. Cost if wrong: none.
    - **`EverySizeReadsBack` holds RGB to 3 as well,** and grey and CMYK to 1, not 2, for the third. Cost if wrong: none.

- **Task 4, other readers, and every platform** (`29ef7d7`):
  - **Red:** the five hashes, as they weren't pinned yet. The other 22 cases passed at once, since they check Tasks 1 to 3 from outside, so mutants show that they can fail.
  - **Against Pillow** 13.0.0's own encoder, with `optimize=True`, from the same samples: the quantization tables are the same, and every file is within ruling 12. *Added 2026-12-26:* the bytes include the headers, of which Pillow's 21 files have 523 more: a JFIF segment of 18 bytes in all but CMYK, and a segment for each table. Its scans are 331 bytes longer in all, of 111,192, and 237 of those are in CMYK at 99 and 100. Each cell has the library's and then Pillow's:

    | Image | Quality | Bytes | Mean error |
    | --- | --- | --- | --- |
    | Grey, 61 by 47 | 1 | 192, 214 | 14.849, 14.849 |
    | | 85 | 1,121, 1,142 | 3.846, 3.848 |
    | | 99 | 2,348, 2,368 | 0.206, 0.220 |
    | | 100 | 2,419, 2,443 | 0.080, 0.090 |
    | RGB at 4:4:4 | 1 | 380, 414 | 23.617, 23.617 |
    | | 85 | 1,863, 1,913 | 6.176, 6.185 |
    | | 99 | 5,859, 5,912 | 0.600, 0.620 |
    | | 100 | 6,453, 6,492 | 0.082, 0.095 |
    | RGB at 4:2:2 | 1 | 350, 384 | 25.725, 25.725 |
    | | 85 | 1,492, 1,530 | 7.346, 7.348 |
    | | 99 | 4,118, 4,171 | 4.764, 4.766 |
    | | 100 | 4,476, 4,511 | 4.731, 4.725 |
    | RGB at 4:2:0 | 1 | 328, 362 | 27.688, 27.688 |
    | | 85 | 1,298, 1,334 | 8.443, 8.446 |
    | | 99 | 3,210, 3,251 | 6.795, 6.792 |
    | | 100 | 3,434, 3,468 | 6.749, 6.742 |
    | CMYK | 1 | 411, 415 | 15.791, 15.791 |
    | | 85 | 3,942, 3,947 | 0.264, 0.264 |
    | | 99 | 6,669, 6,747 | 0.094, 0.102 |
    | | 100 | 7,015, 7,177 | 0.054, 0.062 |
    | `catalogue-01.jpg`, 1,200 by 900 at 4:2:0 | 85 | 58,887, 58,924 | 0.568, 0.567 |
  - **qpdf** checks a document of three of the files, holds each as it was written, and decodes each within 1 of Pillow.
  - **The hashes,** of five images of 61 by 47 pixels at quality 85, for both platforms:

    | Image | SHA-256 |
    | --- | --- |
    | Grey | `71f3d87afd7dbb3ecaea25e865052d3ff4ee252acddf74322c2fcb489d1b1a33` |
    | RGB at 4:4:4 | `080b5805017027f8a6fa5c1bc0eb6f1d52d3cd7098b9899825dbc5914fe3edcd` |
    | RGB at 4:2:2 | `e9b81c2c4f558ade31d917be5b73d8fe958bc221c8ac6a5d79792c806dbcb683` |
    | RGB at 4:2:0 | `e124773750a53a6107b9661f3d22091d94fce584b68bada5e7ff8eaa084c6919` |
    | CMYK | `3630a1d9519bcad5115bc09ec0aab0f8e39b4453887651864aaa234cc3cdebf8` |
  - **Time** (Windows, Release), the best of five runs at quality 85: the ten benchmark photos, 1,200 by 900 at 4:2:0, 16 to 22 ms each; 4,000 by 3,000 pixels, made of copies of the first, 0.18 s at 4:2:0 and 0.35 s at 4:4:4.
  - **The mutants:** 4: Annex K's two tables swapped; CMYK's samples inverted first; codes for all 256 symbols, whatever the counts; and one more than the plan's, equal counts for every symbol an image has, which gives valid files that only the bound on the bytes catches.
  - **The suite:** 5,059 in Release, 5,057 passed and the same 2 skipped: the baseline's 4,951 and 108 new test cases, so 5,085 are expected on Linux. The solution builds with no warning. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs (RG-01).

- **Task 5, the records:** this log; the release index, with a row for #233 and #232's minors merged; and #239's last CI run, in [#232's log](2026-12-25-issue-232-jpeg-decoder.md).

- **The final review,** by one fresh reviewer on the whole branch, `dbcd1f8..00af0f4`. It read the code, the tests, the plan, the spec and the rulings, and ran a copy of the sources on Windows:
  - **2,000 random images,** of up to 119 pixels a side, ten kinds of content, every kind of file and qualities of 1 to 100, through a checker of its own that shares no code with the repository: no fault in the segments, the tables, the stuffing, the filling or the sizes of the coefficients. Each of 4.72 million coefficients is within 0.554 of the exact one.
  - **Pillow 13.0.0's own encoder** on 1,701 of them: the same quantization tables, and 1,184,645 bytes against 1,191,555 without Pillow's JFIF segments. The mean errors average 10.499 and 10.494.
  - **Windows' own decoder** on 701 files: it reads them all, with the same samples as Pillow.
  - **An image of 3,552 by 3,552** whose counts need codes of more than 16 bits: it reads back exactly, in the library and in Pillow. Images of 65,535 by 1 and 1 by 65,535 read back in the library.

  Its verdict: ready to merge. It didn't run the suite, the gate files or this log's mutants, and nothing but Windows and Pillow 13.0.0; those are this log's and CI's.
  - **Critical:** none.
  - **Important:** none.
  - **Rulings on what the reviewer set aside:**
    - **Thin images with subsampled chroma are up to 20 % larger than Pillow's,** 683 bytes against 571 for 1 by 114, as libjpeg sends nearly empty blocks where a whole block is past the edge, and JE-01 repeats the last column and row. Cost if wrong: around a hundred bytes for a thin image.
    - **No JFIF segment,** as JE-01 says. Pillow, qpdf and Windows read the files without one. Cost if wrong: a reader that took them for RGB would show wrong colours, and in a PDF the filter's default is YCbCr (DS-04).
    - **A half of a chroma sample is rounded up,** as ruling 3 says, where libjpeg appears to round some down. Cost if wrong: one level in 255.
    - **CMYK's four components share their Huffman tables,** as ruling 8 says. Cost if wrong: a few percent of a CMYK file.
    - **An image whose coefficients pass .NET's largest array throws an exception the XML docs don't name.** DS-06's limit of 256 MiB keeps P4.8 well below that, and nothing else calls the encoder. Cost if wrong: an unclear message.
    - **`JpegHuffmanCodes.Create` with no symbol counted throws,** as its docs ask for at least one, and every image has one. Cost if wrong: none.
    - **Ruling 12's 0.05 isn't a property of every image:** single tiny random ones go past it both ways. It bounds the tests' own images, which don't change. Cost if wrong: none.
    - **The block's size stays in `InverseDct`,** where the decoder has it. Cost if wrong: none.
  - **Minors, for the maintainer:**
    1. **The output takes several times the file's size while it is written:** the stream grows by doubling, and its bytes are copied once more. For noise at quality 100, a file of 17.5 MB, the encoder allocates 120.7 MB, 36 MB of them coefficients. Its comment and ruling 11 name one output, and P4.8 counts by them for DS-06. For a photo at 85 the file is about 2 % of the samples.
    2. **Y at 1 by 2 has no pinned hash, and no other program reads it in the tests,** though `LumaFactors` gives it for real files, such as 4:2:2 photos turned without loss. It is right today: Pillow read the reviewer's 299.
    3. **Writing the scan before its codes are made would give an empty scan, and no error,** as the encoder then counts the symbols again.
    4. **`LumaFactors`' docs say that the chroma stays as fine as the file has it,** which isn't so for factors like `22 21 12`, where each plane becomes coarser along one axis. The code follows JE-01, whose reason has the same gap.
    5. **The table against Pillow above doesn't compare like with like:** Pillow's files have a JFIF segment of 18 bytes and more segment headers, which are most of the difference for the small textures. The scans themselves are the same size in practice: 558,324 bytes against 559,030 over the 1,081 images at 1 by 1.

- **CI** on pull request [#240](https://github.com/Maviray/pdf/pull/240), which merged as `7c1f314` once both runs had passed, so it has no run on a CI record:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51856801311](https://github.com/Maviray/pdf/actions/runs/51856801311) | `56c8b90` | Build passed, restoring veraPDF and Mustang from the cache: 5,085 of 5,085, none skipped, #239's 4,977 and the 108 new test cases, with Pillow 12.1.1 and the five hashes the same; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,085,552, table 328,565,576, catalogue 617,928,448. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51856801281](https://github.com/Maviray/pdf/actions/runs/51856801281) | `56c8b90` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 22:22 to 23:22 UTC on 2026-12-25, with no finding |

## 2026-12-26

- **The review's minors, fixed** at the maintainer's request, after [#240](https://github.com/Maviray/pdf/pull/240) merged as `7c1f314`, on `feature/233-review-minors`, cut from that merge. The baseline is #240's 5,059 in Release, 2 skipped on Windows: the merge's tree is that of `56c8b90`. The encoder's files keep their bytes: the five pinned hashes are the same.
  - **The output's memory, and the codes' own step** (minors 1 and 3, `a45d54e`). Once the symbols are counted, the encoder makes the codes, and works out from both how long the scan is, but for the zeros stuffed after bytes of `FF`. The stream starts that long and a 16th more, so it doesn't grow.
    - **What it allocates** beside the coefficients, for noise at quality 100 and 4:4:4, in files' sizes:

      | Image | File | Before | Now |
      | --- | --- | --- | --- |
      | 1,200 by 900 | 3.2 MB | 3.66 | 2.07 |
      | 2,400 by 2,400 | 16.8 MB | 4.99 | 2.06 |
      | 4,000 by 3,000 | 35.0 MB | 4.83 | 2.06 |

      The two that are left are the file as it was written and as it is returned. The two larger images take as long as before, 0.4 s and 0.8 s.
    - **This replaces ruling 11's "besides its output":** P4.8 counts the coefficients, 2 bytes each for whole MCUs, and the file twice. The plan stays as it was, as its work has shipped. The file of noise at quality 100 is 0.98 bytes a sample.
    - **Red:** `TheFileIsHeldTwice`, on noise and on an image whose scan has many bytes of `FF`, first failed on the old code, at 1,553,080 bytes for noise of 400 by 400, and the first version of the fix took 985,984. **Green** once its bound had room for the tables: 38,000 bytes, measured on an image of 8 by 8, where the first guess was 20,000.
    - **The 16th:** the first try was a 32nd, as the images tried until then had at most 1.8 % of stuffed zeros. A mutant with a 128th passed, which led to 2,304 more, of stripes, squares, noise and curves. Of the 2,110 whose files are over 20 KB, the worst has 3.5 %. The test's second image is now diagonal stripes with 3.1 %. An image with more than a 16th would cost memory, not a wrong file.
    - **The codes' own step:** before, a scan written without codes would have been empty, as the encoder counted the symbols again. Now it counts only when it has nothing to write to, and a symbol without codes throws.
    - **The mutants:** 7: no room for the stuffed zeros; a 64th for them; the values' own bits left out; the first component's tables only; a stream that starts empty; twice the room; and the AC codes not made, which now throws in 65 of the 84 tests it ran.
  - **Y at 1 by 2** (minor 2, `67c3155`). Its file has a pinned hash, and Pillow reads four, at 1, 85, 99 and 100.
    - **Against Pillow's own encoder:** Pillow writes no 4:4:0, so it gets the same image with its rows as columns, at 4:2:2. Each cell has the library's and then Pillow's, 13.0.0:

      | Image | Quality | Bytes | Mean error |
      | --- | --- | --- | --- |
      | RGB at 4:4:0, 61 by 47 | 1 | 349, 384 | 26.194, 26.189 |
      | | 85 | 1,503, 1,534 | 7.629, 7.644 |
      | | 99 | 4,120, 4,161 | 5.325, 5.316 |
      | | 100 | 4,461, 4,509 | 5.270, 5.261 |
    - **The hash,** of the same image as the other five: `8d1727f1c7e1f7f0cd105ac769cd19f63826ce1f52f2cffb0f8dc302a068264a`. It is that of the old code too.
    - **No red but the hash's:** the encoder was right, so mutants show what the new cases hold. Two that go wrong only at 1 by 2 fail all five: its two blocks taken side by side, and its chroma from the upper of two rows only.
  - **The luma factors' docs** (minor 4, `4fdad2b`). `LumaFactors` says what happens when Cb and Cr have different steps, and the spec's JE-01 has a note that says it too. The rule is the same.
  - **The table against Pillow** (minor 5). It now says how much of the difference is headers.
  - **The suite:** 5,066 in Release, 5,064 passed and the same 2 skipped on Windows: the baseline's 5,059 and 7 new test cases, so 5,092 are expected on Linux. The solution builds with no warning. The sixteen gate files keep 0.12.0's hashes, and the eighteen files with object streams theirs (RG-01).
- **CI** on pull request [#241](https://github.com/Maviray/pdf/pull/241):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51865993052](https://github.com/Maviray/pdf/actions/runs/51865993052) | `fc0de47` | Build passed, restoring veraPDF and Mustang from the cache: 5,092 of 5,092, none skipped, #240's 5,085 and the 7 new test cases, with Pillow 12.1.1 and the six hashes the same; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,054,376, table 328,851,352, catalogue 617,957,040. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51865993055](https://github.com/Maviray/pdf/actions/runs/51865993055) | `fc0de47` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 23:43 UTC on 2026-12-25 to 00:44 on 2026-12-26, with no finding |
  | [51872857116](https://github.com/Maviray/pdf/actions/runs/51872857116) | `5ee8857` | Build passed, on the CI record: 5,092 of 5,092, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 141,998,424, table 328,562,664, catalogue 617,940,744. The sixteen gate files in its `generated-pdfs` artifact keep 0.12.0's hashes, and the eighteen files with object streams theirs |
  | [51872857147](https://github.com/Maviray/pdf/actions/runs/51872857147) | `5ee8857` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 00:45 to 01:46 UTC on 2026-12-26, with no finding |
