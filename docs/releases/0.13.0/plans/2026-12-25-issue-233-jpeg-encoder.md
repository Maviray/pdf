# P4.7 The JPEG encoder: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a managed encoder that writes grey, RGB and CMYK samples as a baseline JPEG of a given quality, the same bytes on every platform (JE-01, JE-02). Nothing in the library calls it until P4.8; the tests do.

**Architecture:**
- **`JpegEncoder.Encode`** takes a whole image's samples, as DS-06 has the new image in memory. It converts and averages them block by block, transforms and quantizes each block at once, and keeps only the coefficients.
- **It then walks the coefficients twice:** once to count the symbols, from which it makes the Huffman tables, and once to write them.
- **`ForwardDct`** is the transpose of `InverseDct`, with the same constants, which both now take from one place.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; Pillow with libjpeg-turbo as the reference encoder and decoder, 13.0.0 on Windows and 12.1.1 in CI; qpdf as a second decoder.

**Spec:** [P4 image downsampling](../specs/2026-12-24-p4-image-downsampling-design.md): JE-01, JE-02, RG-01, and P4.7's row under Work items. The [decoder's plan](2026-12-25-issue-232-jpeg-decoder.md) has the inverse DCT's constants (its ruling 10).

## Global Constraints

- **Nothing a document holds changes** (RG-01): the sixteen gate files and the eighteen with object streams keep their hashes, the allocation guard its ceilings, and `PublicApi.txt` its lines. Every new type is internal.
- **Integers only,** so the bytes are the same on every platform.
- **Clean-room:** ITU-T T.81 with its Annex K, JFIF 1.02, Adobe Technical Note 5116, RFC 2435's Appendix A, and the DCT of Loeffler, Ligtenberg and Moschytz (1989). Other encoders are run only as outside checks.
- **The process rules hold:** one type per file, no partial types; tests first; `TreatWarningsAsErrors`; XML docs as the surrounding code has them; a test's added lines stay ASCII.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w233` and `LOGDIR` to `scratchpad/p233`. The scripts of `scratchpad/p232` (`cl.sh`, `muts.sh`, `suite.sh`, `gate16.sh`, `os18.sh`) are pointed at `w233`. `suite.sh` runs the full suite in three parts side by side and checks that no test is left out.
- **The baseline** on `dbcd1f8`, in Release, is expected to be 4,951 tests, 4,949 passed and 2 skipped on Windows, as #239's CI ran 4,977. Task 1 runs it first.
- **Each task ends with one commit,** `#233 <summary>`. The records are the last commit.
- **Mutants** run in copies of the worktree, side by side.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## What was measured while planning

A throwaway Python prototype (`scratchpad/p233/proto.py`, `m1.py`) was compared with Pillow 13.0.0's own encoder, with `optimize=True`, at the same quality and chroma. Each file was decoded by Pillow and compared with the samples it was made from:

| Image | Quality | Bytes, against Pillow's | Mean error, and Pillow's |
| --- | --- | --- | --- |
| Textures of 61 by 47: grey, RGB at 4:4:4, 4:2:2 and 4:2:0, CMYK | 1, 50, 85, 99, 100 | 89 % to 100 % | within 0.02 of each other |
| A photo of 200 by 150, at 4:2:0 and 4:4:4 | the same | 95 % to 101.5 % | within 0.03 |
| A benchmark photo of 1,200 by 900, at 4:2:0 | 85 | 58,923 and 58,902 | 0.533 and 0.534 |

- **The quantization tables** are the same as Pillow's at all five qualities.
- **The DCT** gives the nearest integer to the exact coefficient 99.65 % of the time in 2,000 blocks, and is never more than 1 off.
- **The largest coefficients** any block of 8-bit samples gives are 1,020 for AC and -1,024 for DC, so a DC difference is at most 2,040. They fit baseline's 10 and 11 bits at every quality.
- **qpdf** decodes a file of the prototype to the same samples as Pillow.

## Rulings made while planning

1. **The entry point:** `internal static byte[] JpegEncoder.Encode(ReadOnlySpan<byte> samples, int width, int height, int channels, (int Horizontal, int Vertical) lumaFactors, int quality)`. The samples are the image's rows, each pixel's channels together, as `JpegSamples.CopyRow` gives them: grey, RGB, or CMYK inverted.
   - **What it refuses,** with the argument's name: `ArgumentOutOfRangeException` for a width or height outside 1 to 65,535, channels other than 1, 3 and 4, luma factors other than 1 and 2, and a quality outside 1 to 100; `ArgumentException` for samples of another length than `width * height * channels`, and for luma factors other than 1 by 1 without three channels.
2. **The luma factors** are `JpegSamples.LumaFactors`, for P4.8 to pass on: for `YCbCr`, along each axis, the larger of the two chroma planes' steps, at most 2; otherwise 1 by 1. A step is the frame's largest factor divided by the plane's own, which is JE-01's rule.
3. **The colour conversion,** with 16 fractional bits: Y = 19595 R + 38470 G + 7471 B; Cb = -11058 R - 21710 G + 32768 B; Cr = 32768 R - 27439 G - 5329 B, the last two plus 128. Each row adds up to 65,536 or 0, so grey stays exactly grey. Each is rounded to the nearest, a half up, and a Cb or Cr of 256, as pure blue and pure red give, becomes 255.
4. **Subsampled chroma is rounded once:** the pixels it covers are summed first, and the sum is converted, divided and rounded in one step. Converting each pixel first would round twice.
5. **Edges:** a pixel past the last column or row is the last one's, before the chroma is averaged. The padding goes to whole MCUs.
6. **The forward DCT** is `InverseDct`'s pass transposed. Both passes keep every bit in 64-bit integers, and a coefficient is divided by its quantizer and rounded once, to the nearest, a half away from zero (T.81, A.3.4): `(|v| + (q << 28)) / (q << 29)`, with the sign put back. No sum passes 2^42. For one pass over `s0` to `s7`, with the constants of the decoder's ruling 10:

    ```text
    a0..a3 = s0 + s7, s1 + s6, s2 + s5, s3 + s4      d0..d3 = s0 - s7, s1 - s6, s2 - s5, s3 - s4
    e0 = a0 + a3    e1 = a1 + a2    e2 = a1 - a2    e3 = a0 - a3
    z  = (e2 + e3) * 4433
    out0 = (e0 + e1) << 13    out4 = (e0 - e1) << 13    out2 = z + e3 * 6270    out6 = z - e2 * 15137
    z5 = (d0 + d1 + d2 + d3) * 9633    z1 = (d0 + d3) * 7373    z2 = (d1 + d2) * 20995
    z3 = z5 - (d1 + d3) * 16069        z4 = z5 - (d0 + d2) * 3196
    out1 = d0 * 12299 - z1 + z4    out3 = d1 * 25172 - z2 + z3
    out5 = d2 * 16819 - z2 + z4    out7 = d3 * 2446 - z1 + z3
    ```

7. **The quality** (RFC 2435, Appendix A, without its cap at 99): S = 5000 / Q under 50, and 200 - 2 Q from 50, in whole numbers; an entry is `(table * S + 50) / 100`, from 1 to 255.
8. **Which tables:** quantization table 0 and Huffman tables 0 are for grey, Y and all four of CMYK; tables 1 for Cb and Cr. The four components of CMYK share their Huffman tables, as they do in Pillow. *Cost if wrong:* a CMYK file a few percent larger.
9. **The Huffman codes** follow T.81's Figures K.1 to K.4 with their reserved symbol, so no code is all ones, and where counts tie, the largest symbol is taken, as K.2 says.
   - **Codes past 32 bits:** Figure K.3 starts at 32 bits, but an image's counts can give longer ones: 38 symbols with counts of 1, 2, 3, 5 and so on give 38 bits. The adjustment starts at the longest code there is.
10. **The segments,** in order: `SOI`; for CMYK, `APP14` ("Adobe", version 100, both flags 0, transform 0); one `DQT` with every table; `SOF0`; one `DHT` with every table, DC before AC; `SOS`; the data; `EOI`. The components' ids are 1 to 4. `JpegImage.Data` of the file is then the file itself.
11. **Memory:** the coefficients, 2 bytes each for whole MCUs, are the encoder's only buffer the size of the image, besides its output. P4.8 counts them for DS-06's limit, with the scaler's.
12. **The bounds against Pillow's encoder:** the mean error at most 0.05 above Pillow's, and at most 2 % more bytes, both from what was measured.

## Review Focus

1. **A photo whose size isn't a whole number of MCUs,** at 4:2:0: its right and bottom edges show no dark or coloured fringe (Task 3: `TheEdgeIsRepeated`).
2. **Strong colours:** pure red and pure blue, whose Cr and Cb round to 256, don't wrap to 0 (Task 3: `RgbBecomesYCbCr`).
3. **A large image that is mostly flat,** whose counts give codes of more than 16 bits, even more than 32 (Task 2: `NoCodePassesSixteenBits`).
4. **Noise at quality 100:** the largest coefficients, long runs and many bytes of `FF` read back (Task 3: `NoiseReadsBack`).
5. **Images 1 pixel wide or high,** which a thin line drawn as an image becomes (Task 3: `EverySizeReadsBack`).

---

### Task 1: The forward DCT

**Files:**
- Create: `src/Maviray.Pdf/Imaging/DctConstants.cs`, `ForwardDct.cs`; `tests/Maviray.Pdf.Tests/Imaging/ForwardDctTests.cs`.
- Modify: `src/Maviray.Pdf/Imaging/InverseDct.cs`, which takes its constants and the zigzag order from `DctConstants`.

**Interfaces:**
- Produces: `internal static void ForwardDct.Transform(ReadOnlySpan<short> samples, ReadOnlySpan<ushort> quantizers, Span<short> coefficients)`: 64 samples, row by row, less 128 each; 64 quantizers and 64 quantized coefficients in zigzag order.

- [ ] **Step 0: the baseline.** `suite.sh base`. Expected: 4,949 of 4,951 pass, two skipped; sixteen of sixteen and eighteen of eighteen gate files match. The count is ledgered.
- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `AFlatBlockHasOnlyADcCoefficient` | Samples of 127, -128, 1 and 0 with quantizers of 1: DC 1,016, -1,024, 8 and 0, and every AC 0 |
  | `AHalfIsRoundedAwayFromZero` | Samples of 1 and -1 with quantizers of 16: DC 1 and -1; with 17: 0 and 0 |
  | `ItIsNearTheExactTransform` | 2,000 blocks from a seeded generator, of noise, of only -128 and 127, nearly flat, and smooth, with quantizers of 1, 2, 16 and 99: each coefficient at most 1 from the nearest integer to T.81 A.3.3's, computed in doubles, and at least 99.5 % equal to it |
  | `TheLargestCoefficientsFitBaseline` | For each coefficient and sign, the block of 127 and -128 that makes it largest: no AC is past 1,023, and no DC outside -1,024 to 1,016 |
  | `EachCoefficientHasItsOwnQuantizer` | Quantizers of 1 to 64 give each coefficient of quantizers of 1 divided by its own, within 1 |

- [ ] **Step 2: run.** Expected: with a stub that writes 0, all fail but the case of 0.
- [ ] **Step 3: build** ruling 6, and move the constants.
- [ ] **Step 4: run** `ForwardDctTests`, `InverseDctTests` and `JpegDecoderTests`. Expected: all pass. **Mutants:** the half left out, `AHalfIsRoundedAwayFromZero` fails; 16819 and 25172 swapped in the forward pass, `ItIsNearTheExactTransform` fails; the zigzag order left out, the same.
- [ ] **Step 5: commit** `#233 add the forward DCT in integers`.

### Task 2: The quantization tables and the Huffman codes

**Files:** Create `src/Maviray.Pdf/Imaging/JpegQuantizers.cs`, `JpegHuffmanCodes.cs`; `tests/Maviray.Pdf.Tests/Imaging/JpegQuantizersTests.cs`, `JpegHuffmanCodesTests.cs`.

**Interfaces:**
- Produces:
  - `internal static ushort[] JpegQuantizers.Luminance(int quality)` and `Chrominance(int quality)`: 64 entries in zigzag order;
  - `internal sealed class JpegHuffmanCodes`, with `static JpegHuffmanCodes Create(ReadOnlySpan<int> counts)` for the counts of the 256 symbols, at least one of them over 0; `byte[] Counts`, the codes of 1 to 16 bits, and `byte[] Symbols`, as `DHT` holds them; and `(int Code, int Length) this[int symbol]`.

- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `FiftyIsAnnexKsTables` | Quality 50: T.81's Tables K.1 and K.2, written out row by row in the test, in zigzag order |
  | `TheQualityScalesEachEntry` | Luminance's first eight, in zigzag order: 85 gives 5, 3, 4, 4, 4, 3, 5, 4; every entry is 255 at 1, 1 or 2 at 99, and 1 at 100; at 49 the entry of 40 is 41 |
  | `OneSymbolHasACodeOfOneBit` | Only symbol 0 counted: one code of 1 bit, 0 |
  | `TiesTakeTheLargestSymbol` | Counts of 10 for 5, 4 for F0, 2 for 1 and 2, and 1 for 0: 5 is `0`, F0 `10`, 1 `110`, 2 `1110` and 0 `11110`, by hand from Figure K.1 |
  | `TheCodesAreAsShortAsHuffmansAre` | 200 sets of counts from a seeded generator whose codes stay within 16 bits: the total bits, with the reserved symbol's, equal those of a Huffman tree the test builds with a priority queue |
  | `NoCodePassesSixteenBits` | Counts of 1, 2, 3, 5 and so on for 18, 34 and 38 symbols: every symbol has a code, none is over 16 bits, `JpegHuffmanTable.Create` accepts the table, and it finds each symbol by its code |

- [ ] **Step 2: run.** Expected: they fail against stubs.
- [ ] **Step 3: build** rulings 7 and 9.
- [ ] **Step 4: run.** Expected: all pass. **Mutants:** the rounding term of ruling 7 left out, `TheQualityScalesEachEntry` fails; a tie that takes the smallest symbol, `TiesTakeTheLargestSymbol` fails; the reserved symbol left out, `OneSymbolHasACodeOfOneBit` or `NoCodePassesSixteenBits` fails; the adjustment started at 32, `NoCodePassesSixteenBits` fails with 38 symbols.
- [ ] **Step 5: commit** `#233 make a JPEG's quantization tables and Huffman codes`.

### Task 3: The encoder

**Files:**
- Create: `src/Maviray.Pdf/Imaging/JpegEncoder.cs`, `JpegBitWriter.cs`; `tests/Maviray.Pdf.Tests/Imaging/JpegEncoderTests.cs`.
- Modify: `src/Maviray.Pdf/Imaging/JpegSamples.cs` (`LumaFactors`); `tests/Maviray.Pdf.Tests/Imaging/JpegSamplesTests.cs`.

**Interfaces:**
- Consumes: `ForwardDct.Transform`, `JpegQuantizers`, `JpegHuffmanCodes`; `JpegDecoder.Decode`, to read the files back.
- Produces: `JpegEncoder.Encode` (ruling 1) and `(int Horizontal, int Vertical) JpegSamples.LumaFactors` (ruling 2).

- [ ] **Step 1: the failing tests.** "As stored" below means that the test puts an Adobe marker with transform 0 after `SOI`, so the library's decoder gives Y, Cb and Cr themselves.

  | Test | It checks |
  | --- | --- |
  | `TheSegmentsAreAsJe01Says` | Grey, RGB at 2 by 2 and CMYK: ruling 10's segments, in order, and no others; the frame's size, ids, factors and tables; CMYK's `APP14`, byte by byte |
  | `RgbBecomesYCbCr` | Flat images of 16 by 16 at quality 100, as stored: red (76, 85, 255), green (150, 44, 21), blue (29, 255, 107), white (255, 128, 128), black (0, 128, 128), and 10, 200, 90 (131, 105, 42) |
  | `SubsampledChromaIsRoundedOnce` | At 2 by 2, every 2 by 2 pixels (132, 105, 45), (206, 193, 182), (8, 227, 182), (207, 135, 11): as stored, Cb is 103 and Cr 120 everywhere, where two roundings give 102 and 119 |
  | `TheEdgeIsRepeated` | Textures of 9 by 9 in grey, and of 17 by 19 in RGB at each pair of luma factors, give the same scan data as the test's own copy of them, padded to whole MCUs with their last column and row |
  | `EverySizeReadsBack` | Widths and heights of 1, 7, 8, 9, 16 and 17, in grey, RGB at each pair of factors, and CMYK, all smooth, at quality 100: the library's decoder gives the size, the channels and the colours back, and each grey or CMYK sample within 2 |
  | `NoiseReadsBack` | 200 images of noise from a seeded generator, of random sizes to 40 by 40, kinds, factors and qualities: each decodes, and at quality 100 each grey or CMYK sample is within 2. Some have a run of 16 zeros or more, and some an `FF` in their data |
  | `ThePdfHoldsTheFileItself` | `JpegImage.Read` of the file: its `Data` is the file, and its `Colours` are `AsStored` for grey and CMYK, and `YCbCr` for RGB |
  | `WhatItRefuses` | Each case of ruling 1, by its parameter's name |
  | `LumaFactorsFollowTheChroma` (`JpegSamplesTests`) | Files of `TestJpegEncoder` with factors `11 11 11`: 1 by 1; `21 11 11`: 2 by 1; `12 11 11`: 1 by 2; `22 11 11`: 2 by 2; `41 11 11` and `31 11 11`: 2 by 1; `22 21 12`: 2 by 2; `11 22 22`: 1 by 1; grey, CMYK, YCCK at `22 11 11 22`, and `22 11 11` stored as RGB: 1 by 1 |

- [ ] **Step 2: run.** Expected: with stubs, every test fails.
- [ ] **Step 3: build** rulings 1 to 5, 8, 10 and 11, and T.81 F.1.2's entropy coding: a stuffed 0 after each `FF`, runs of over 15 zeros as `F0`, an end of block only when the last coefficient is 0, and ones to the end of the last byte.
- [ ] **Step 4: run** them, `JpegDecoderTests` and `JpegImageTests`. Expected: all pass. **Mutants:** the `APP14` marker left out, `TheSegmentsAreAsJe01Says` fails; Cb and Cr not held to 255, `RgbBecomesYCbCr` fails; chroma rounded twice, `SubsampledChromaIsRoundedOnce` fails; padding with 0, `TheEdgeIsRepeated` fails; no stuffed 0, no `F0`, or an end of block after coefficient 63, `NoiseReadsBack` fails; one DC prediction for every component, `EverySizeReadsBack` fails.
- [ ] **Step 5: commit** `#233 encode samples as a baseline JPEG`.

### Task 4: Other readers, and every platform

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Imaging/JpegEncoderReadersTests.cs`.
- Modify: `tests/Maviray.Pdf.Tests/Validation/pillow_check.py`, `Pillow.cs`, `Qpdf.cs`.

**Interfaces:**
- Produces:
  - `pillow_check.py jpeg <raw> <out.jpg> <quality> <subsampling>`: a file as `raw` writes it, encoded by Pillow with `optimize=True`; and `Pillow.WriteJpeg(RawImage image, string jpegPath, int quality, string subsampling)`, with `4:4:4`, `4:2:2` or `4:2:0`;
  - `byte[] Qpdf.DecodedData(string path, int number)`: a stream's data, decoded by every filter, `DCTDecode` too.

- [ ] **Step 1: the tests.** The images are `texture-444.jpg` and `texture-cmyk-progressive.jpg`, decoded by the library, and the first's green channel for grey.

  | Test | It checks |
  | --- | --- |
  | `PillowReadsItAsItReadsItsOwn` | Grey, RGB at 4:4:4, 4:2:2 and 4:2:0, and CMYK, at qualities 1, 85, 99 and 100, beside Pillow's file of the same samples: the same quantization tables in `DQT`, and ruling 12's bounds. Each file's bytes and mean error, and Pillow's, are written to the test's output |
  | `APhotoIsAsPillowsIs` | `catalogue-01.jpg` of the benchmarks, 1,200 by 900, at 4:2:0 and 85: the same |
  | `QpdfReadsIt` | A document with the grey, the 4:2:0 and the CMYK texture at 85: `Qpdf.Check` passes, and `Qpdf.DecodedData` of each image is at most 1 from `Pillow.ReadRaw` of its file, with CMYK as stored |
  | `TheBytesAreTheSameEverywhere` | Images the test computes in integers, 61 by 47, of each kind at 85: each file's SHA-256, pinned |

- [ ] **Step 2: run.** Expected: they don't build, for the missing helpers. Once those exist, the first three may pass at once, since they check Tasks 1 to 3 from outside, so mutants show they can fail: Annex K's two tables swapped, and the codes of an image's counts replaced by codes of 8 and 9 bits for all, each fail `PillowReadsItAsItReadsItsOwn`; and CMYK's samples inverted before they are encoded fails its CMYK rows.
- [ ] **Step 3: pin** the five hashes, from the run on Windows. CI's run on Linux checks them.
- [ ] **Step 4: the time.** Encode the ten benchmark photos and one of 4,000 by 3,000 pixels, in Release, for the log. No bound: P4.9 records the sampler's time.
- [ ] **Step 5: the suite and the gates.** `suite.sh task4`, and the solution's Release build. Expected: the baseline and the new tests pass; every gate file matches; no warning.
- [ ] **Step 6: commit** `#233 compare the encoder with Pillow's, and read it with qpdf`.

### Task 5: The records

**Files:** Create `docs/releases/0.13.0/execution-logs/<date>-issue-233-jpeg-encoder.md`. Modify `docs/releases/0.13.0/README.md` and #232's log.

- [ ] **Step 1: the log,** in #232's form: each task's red and green runs and mutants; each file's bytes and error against Pillow's; the times; the five hashes; each ruling made while building; the suite's count and the gates.
- [ ] **Step 2: the index.** #233's row, "P4.7 The JPEG encoder", says "In review", with links to this plan and its log. #232's row says "The review's minors merged, 2026-12-25, in [#239](https://github.com/Maviray/pdf/pull/239) as `dbcd1f8`." #232's log gains the row for `cd17007` in `scratchpad/p239-ci-record.md`.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: all pass. Then commit `#233 record the JPEG encoder`, with this plan.
- [ ] **Step 4: CI.** The pull request changes `src/Maviray.Pdf/Imaging`, so Build and Fuzz both run. Expected: Build passes, with the five hashes the same on Linux, the encoder within ruling 12 of CI's Pillow 12.1.1, the guard within its ceilings, and every gate file with its hash; Fuzz passes for fonts, JPEG and PNG.
