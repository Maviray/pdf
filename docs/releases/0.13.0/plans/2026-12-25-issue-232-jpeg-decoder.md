# P4.6 The JPEG decoder: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a managed decoder that turns every JPEG the library accepts into rows of 8-bit samples, in the colours a viewer draws, or says why it can't (JD-01 to JD-03, and DS-06's limit for a JPEG). Nothing in the library calls it until P4.8; the tests and the `jpeg` fuzz target do.

**Architecture:**
- **`JpegDecoder.Decode`** walks the segments of `JpegImage.Data`, checks the header against the limit before it allocates, and hands each scan to a scan decoder, which reads Huffman codes into blocks. A sequential block goes through the inverse DCT into its component's plane at once. A progressive JPEG's coefficients are kept until its last scan.
- **`JpegSamples`** holds the planes, one a component at the component's own size, and gives the image's rows one at a time, upsampled and converted. So the whole image is never held twice.
- **The tests' own encoder** writes chosen coefficients in any scan script and any sampling factors, which Pillow can't. Pillow reads its files too, so it is checked by an outside decoder before the decoder is checked with it.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; Pillow with libjpeg-turbo as the reference decoder, 13.0.0 on Windows and 12.1.1 in CI.

**Spec:** [P4 image downsampling](../specs/2026-12-24-p4-image-downsampling-design.md): JD-01 to JD-03, DS-06 and DS-07 for a JPEG, RG-01, and P4.6's row under Work items. IM-02, IM-05 and IM-09 of the [P2 images spec](../../0.4.0/specs/2026-12-03-p2-images-design.md) still hold.

Work item [#232](https://github.com/Maviray/pdf/issues/232). Branch `feature/232-jpeg-decoder`, cut from `develop` at `31dc759`, the merge of [#237](https://github.com/Maviray/pdf/pull/237). Worktree `scratchpad/w232`.

## Global Constraints

- **Nothing a document holds changes** (RG-01): the sixteen gate files and the eighteen with object streams keep their hashes, the allocation guard its ceilings, and `PublicApi.txt` its lines. Every new type is internal.
- **Integers only,** so the samples are the same on every platform.
- **Clean-room:** ITU-T T.81, JFIF 1.02, Adobe Technical Note 5116, and the DCT of Loeffler, Ligtenberg and Moschytz (1989). Other decoders are run only as outside checks.
- **The process rules hold:** one type per file, no partial types; tests first; `TreatWarningsAsErrors`; XML docs as the surrounding code has them; a test's added lines stay ASCII, checked with `git diff -- tests | grep '^+' | LC_ALL=C grep -c $'[\x80-\xff]'`.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w232` and `LOGDIR` to `scratchpad/p232`. `scratchpad/p232/cls.sh`, `gate16.sh` and `os18.sh` are #231's, pointed at `w232`.
- **The baseline** on `31dc759`, in Release, is expected to be 4,686 tests, 4,684 passed and 2 skipped on Windows, as #237's CI ran 4,712. Task 1 runs it first.
- **Each task ends with one commit,** `#232 <summary>`. The records are the last commit.
- **Mutants** are restored from a saved copy, and the file touched, before the next.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## What was measured while planning

A throwaway Python prototype of the decoder and of the test encoder (`scratchpad/p232/proto.py`, `enc.py`, `cmp.py`, `odd.py`) was compared with Pillow 13.0.0, sample by sample, as the JPEG stores them:

| Files | Largest difference | Mean, at most |
| --- | --- | --- |
| The 18 test images | 0 | 0 |
| Grey, CMYK, and RGB stored as such | 1 | 0.03 |
| YCbCr and YCCK with whole or repeated chroma | 3 | 0.06 |
| YCbCr and YCCK with chroma interpolated | 3 | 0.27 |

- Splitting the same coefficients into separate scans, restart intervals of 1 to 5 MCUs, or progressive scripts up to 13 refinements deep gave the same samples as one sequential scan, in both decoders.
- **A hostile progressive JPEG** at the memory limit can ask for 819 refinement scans of one coefficient each, in a file of about 300 KB. Reading the coefficients to find the nonzero ones takes 11.8 s for them on this machine; reading a 64-bit mask kept for each block takes 0.84 s (`scratchpad/p232/spk/spk.cs`).

## Rulings made while planning

1. **The entry point:** `internal static JpegSamples? JpegDecoder.Decode(JpegImage image, out string? problem)`. It returns the samples, or null and the reason, as `IccProfile.Check` does, and throws nothing for any `JpegImage`. P4.8 puts the reason in DS-07's diagnostic. Inside, a reason travels as an `InvalidDataException` that `Decode` catches.
2. **The colours** are `JpegImage.Colours`, a `JpegColours` of `AsStored`, `YCbCr` or `Ycck`, from the rule `JpegImage` applies today and the Adobe marker it keeps:

   | Components | Adobe marker's transform | Colours |
   | --- | --- | --- |
   | 1 | any | `AsStored` |
   | 3 | 0 | `AsStored` (RGB), with a JFIF marker or without |
   | 3 | none, and `HoldsRgb` | `AsStored` (RGB) |
   | 3 | none otherwise, or not 0 | `YCbCr` |
   | 4 | none, or 0 | `AsStored` (CMYK) |
   | 4 | not 0 | `Ycck` |

   - **Four components with a transform of 1** amend JD-02, which names only 2 as YCCK. Adobe's note gives 1 no meaning there, and libjpeg, which poppler and Chrome use, reads any transform but 0 as YCCK. Read as stored, a downsampled image would change colour. *Cost if wrong:* the colours of a file no known encoder writes.
   - **A JFIF marker and an Adobe transform of 0** are RGB, as JD-02 says and as PDF does (ISO 32000-1, Table 13: the Adobe marker decides). libjpeg lets the JFIF marker win, so Pillow isn't the reference for it.
3. **The limit** (DS-06), worked out from the frame header before anything is allocated. For each component, its blocks in whole MCUs, at 64 bytes a block for the samples; for a progressive JPEG 136 more, for 64 coefficients of 2 bytes and the block's mask of 8. Over `JpegDecoder.MemoryLimit`, 268,435,456 bytes, it isn't decoded. P4.8 adds the scaler's rows and the new image.
4. **Data too short for its blocks** is refused before anything is allocated too: every block's DC value takes at least 1 bit, so a file whose `Data` has fewer bits than the frame has blocks, counted without the MCUs' padding, can't hold them. It keeps a small file with a huge frame from costing 256 MiB.
5. **What counts as damage.** Scans and MCUs are numbered from 1. *n* below is the scan and *m* the MCU.

   | What is wrong | Reason |
   | --- | --- |
   | A sampling factor of 0 or over 4 | `component {id} has sampling factors of {h} by {v}, and they go from 1 to 4` |
   | A factor that doesn't divide the largest | `component {id}'s sampling factors, {h} by {v}, don't divide the largest, {H} by {V}` |
   | Two components with one id | `two of its components have the id {id}` |
   | Over the limit | `decoding it takes {bytes:N0} bytes, more than the 268,435,456 the library allows` |
   | Ruling 4 | `its data is too short for its {blocks:N0} blocks` |
   | A `DQT`, `DHT`, `DRI` or `SOS` whose content doesn't match its length, or with a table class, number or precision T.81 doesn't have | `its {name} segment before scan n is damaged` (`SOS`: `the header of scan n is damaged`) |
   | A Huffman table with more codes than their lengths allow, or a code of all ones | `a Huffman table before scan n isn't a valid code` |
   | A component the frame doesn't have, or named twice | `the header of scan n is damaged` |
   | A table a scan needs that isn't defined | `scan n needs a table that isn't defined` |
   | A code not in its table, or a symbol T.81 gives no meaning | `scan n has a wrong Huffman code in MCU m` |
   | Ruling 6 | `scan n has a coefficient out of range in MCU m` |
   | Bits needed past the next marker | `the data of scan n ends in MCU m of {count}` |
   | Another restart marker than the one due, before MCU *m* | `scan n has restart marker {found} before MCU m, where {due} is due` |
   | A sequential scan of a component already sent | `scan n sends component {id} again` |
   | A progressive scan that breaks G.1.1.1 (ruling 7) | `scan n breaks the rules of progressive scans` |
   | A component or coefficient missing at the end | `its scans never send component {id}` ; `its scans never send all of component {id}'s coefficient {k}` |

   Every number is written with the invariant culture.
6. **Coefficients out of range:** a DC difference of more than 11 bits; an AC coefficient of more than 10 (T.81, Tables F.1 and F.2); a DC value outside -2,048 to 2,047, which is twice what 8-bit samples give, both shifted right by the scan's Al, since a negative value sent from Al 13 starts as -1; an AC value, shifted left by its scan's Al, outside -1,023 to 1,023; and a run that passes its band's end. So nothing overflows.
7. **Progressive scans** (G.1.1.1): a DC scan has Ss and Se 0; an AC scan has 1 <= Ss <= Se <= 63, one component, and a DC scan of it before; Al is at most 13; a coefficient's first scan has Ah 0; each later one has Ah equal to the Al before, and Al one less. This is kept for each component and coefficient, so bands may be split differently in a refinement.
   - **"Never sent" includes the low bits:** a coefficient whose last scan has an Al above 0 is refused. Viewers smooth such pictures differently. *Cost if wrong:* that image is written as it is.
8. **What isn't damage,** because every coefficient is still known: bytes left over after an interval's or a scan's last MCU, up to the next marker; restart markers after a scan's last MCU; an end-of-band run longer than the blocks left; Ss, Se, Ah and Al of a sequential scan, whatever they say; an MCU of more than 10 blocks; an AC run that ends exactly at the band's end without an end-of-block code.
9. **Tables:** a scan uses the Huffman tables and the restart interval as they stand at its header. A component's quantization table is the one that stands at its first scan. Tables 0 to 3 are read in every frame, and quantizers of 8 and 16 bits.
10. **The inverse DCT** is the paper's version with 12 multiplications, where no path has two, with constants of 13 fractional bits in 64-bit integers. Both passes keep every bit, and each sample is rounded once: `(sum + (128 << 29) + (1 << 28)) >> 29`, clamped to 0 to 255. A dequantized coefficient is under 2^27, and no sum reaches 2^62, so nothing overflows, whatever the quantizers. For one pass over `x0` to `x7`:

    ```text
    z  = (x2 + x6) * 4433        t2 = z - x6 * 15137       t3 = z + x2 * 6270
    t0 = (x0 + x4) << 13         t1 = (x0 - x4) << 13
    e0 = t0 + t3    e1 = t1 + t2    e2 = t1 - t2    e3 = t0 - t3
    z5 = (x1 + x3 + x5 + x7) * 9633
    z1 = (x1 + x7) * 7373        z2 = (x3 + x5) * 20995
    z3 = z5 - (x3 + x7) * 16069  z4 = z5 - (x1 + x5) * 3196
    o0 = x7 * 2446 - z1 + z3     o1 = x5 * 16819 - z2 + z4
    o2 = x3 * 25172 - z2 + z3    o3 = x1 * 12299 - z1 + z4
    out: e0 + o3, e1 + o2, e2 + o1, e3 + o0, e3 - o0, e2 - o1, e1 - o2, e0 - o3
    ```

    With `c(n)` the cosine of n * pi / 16, times the square root of 2 and 8,192, the constants are: 4433 `c6`; 15137 `c2 + c6`; 6270 `c2 - c6`; 9633 `c3`; 7373 `c3 - c7`; 20995 `c1 + c3`; 16069 `c3 + c5`; 3196 `c3 - c5`; 2446 `-c1 + c3 + c5 - c7`; 16819 `c1 + c3 - c5 + c7`; 25172 `c1 + c3 + c5 - c7`; 12299 `c1 + c3 - c5 - c7`.
11. **Upsampling** (JD-03), each axis on its own. At half the size, a sample is 3 parts the nearest and 1 part the next nearest, whose place past an edge the edge sample takes; at other factors it is the nearest. Both axes' weights are applied before one rounding: `(sum + 8) >> 4` of sixteenths. The edge is the component's own, `ceil(size * factor / largest factor)`, not its padded blocks'. It applies to every component, luma too.
    - With one axis at half and the other at a third or a quarter, libjpeg repeats along both, so Pillow isn't the reference there, nor for chroma 2 samples wide or less.
12. **The colour conversion,** with 16 fractional bits, each sum rounded to the nearest and clamped: R = Y + 91881 (Cr - 128); G = Y - 22554 (Cb - 128) - 46802 (Cr - 128); B = Y + 116130 (Cb - 128). For YCCK the result is subtracted from 255, and K is as stored (JD-02).
13. **The tolerance against Pillow** (JD-03): the mean difference at most 0.5, and the largest at most:

    | Samples | Largest | Why |
    | --- | --- | --- |
    | As stored | 1 | two inverse DCTs, each within 1 |
    | Converted, chroma whole or repeated | 3 | 1 for luma and 1.772 for chroma, rounded |
    | Converted, chroma interpolated | 5 | chroma may differ by 2, from libjpeg's own rounding |

    The log records the largest difference of each file.
14. **The spec** gains a dated line under JD-02 for ruling 2's amendment, and its status line names it.

## Review Focus

1. **A photo whose size isn't a whole number of MCUs,** at 4:2:0: its last columns and rows show no padding and no fringe (Task 4: `TheEdgeIsTheComponentsOwn`; Task 6: the 61 by 47 textures against Pillow).
2. **A small file that is slow or large to decode:** a huge frame with little data allocates nothing (Task 3: `AHugeFrameWithLittleDataAllocatesNothing`), and 819 refinements at the limit take under 10 seconds (Task 6: `RefinementsAtTheLimitDecodeInTenSeconds`).
3. **Runs of 16 zeros or more in a refinement,** and end-of-band runs that cross rows, components and restart intervals (Task 5: `RefinementsGiveTheSameSamples`).
4. **Tables changed between scans:** the later scan uses its own Huffman tables, and a component keeps the quantizers of its first scan (Task 3: `TablesBetweenScansCount`).
5. **Component ids other than 1, 2 and 3,** which some cameras write, such as 0, 1 and 2: YCbCr all the same (Task 4: `TheColoursFollowTheMarkers`).

---

### Task 1: The tests' encoder and reference

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Imaging/TestJpegEncoder.cs`, `TestJpegEncoderTests.cs`; `tests/Maviray.Pdf.Tests/Validation/RawImage.cs`; `tests/Maviray.Pdf.Tests/Imaging/Images/texture-420.jpg`, `texture-422-restarts.jpg`, `texture-444.jpg`, `texture-progressive.jpg`, `texture-cmyk-progressive.jpg`.
- Modify: `tests/Maviray.Pdf.Tests/Validation/pillow_check.py` and `Pillow.cs`; `Imaging/Images/make_images.py`; `Imaging/TestImagesTests.cs`.

**Interfaces:**
- Produces:
  - `TestJpegEncoder(int width, int height, params (byte Id, int Horizontal, int Vertical)[] components)`, with the fluent setters `Frame(byte marker)` (default `C0`), `Prefix(byte[] segments)` (after `SOI`), `Quantizer(int component, int value, bool sixteenBits = false)` (default 3), `RestartInterval(int mcus)`, `Coefficient(int component, int block, int k, int value)`, `Segment(byte marker, params byte[] payload)` (at that point between scans), `Scan(int[] components, int first = 0, int last = 63, int high = 0, int low = 0)`, and `byte[] Build()`. Without a `Scan`, one scan sends every component.
  - Blocks are numbered row by row in the component's whole-MCU grid, and `k` is the zigzag position.
  - **Default coefficients,** quantized, from a linear congruential generator seeded for each component and block, so they never change: a DC from -80 to 80, and up to five AC values from -20 to 20 at any position. They give runs of 16 zeros and more.
  - **Fixed Huffman tables:** DC, 12 codes of 4 bits; AC, all 256 symbols, 254 codes of 8 bits and 2 of 9.
  - `RawImage(string Mode, int Width, int Height, byte[] Samples)` and `Pillow.ReadRaw(string imagePath)`: the samples as the JPEG stores them, not turned, with CMYK inverted back (`pillow_check.py raw <image> <out>`).

- [ ] **Step 0: the baseline.** `t35.sh base -c Release`, then `gate16.sh` and `os18.sh`. Expected: 4,684 of 4,686 pass, two skipped; sixteen of sixteen and eighteen of eighteen match. The count is ledgered.
- [ ] **Step 1: the failing tests,** in `TestJpegEncoderTests`, each comparing `Pillow.ReadRaw` of two files for equality. The base is 45 by 37 pixels, three components at 2 by 2, 1 by 1 and 1 by 1, in one scan.

  | Test | The other file |
  | --- | --- |
  | `PillowReadsSeparateScansAlike` | A scan for each component, in the order 3, 1, 2; and components 2 and 3 in one scan, then 1 |
  | `PillowReadsRestartIntervalsAlike` | Intervals of 1, 2 and 5; and of 3 with separate scans |
  | `PillowReadsSixteenBitQuantizersAlike` | `SOF1` with 16-bit quantizers |
  | `PillowReadsProgressiveScansAlike` | `SOF2`: spectral bands 1 to 5 and 6 to 63; three refinements; the same with an interval of 4; bands split differently in a refinement; DC sent from Al 13 |
  | `ACoefficientIsPlacedWhereItSays` | Not a comparison: a grey 16 by 8 file, all coefficients 0 but DC 40 in block 1, reads as 128 on the left and 143 on the right |

- [ ] **Step 2: run** the class. Expected: it doesn't build, for the missing types; with stubs that throw, every test fails.
- [ ] **Step 3: build** the encoder, `raw`, `ReadRaw` and `RawImage`. The progressive refinement follows T.81 G.1.2.3.
- [ ] **Step 4: the textures.** `make_images.py` gains 61 by 47 images of sines with noise from a seeded generator and a flat rectangle: `texture-420` (quality 85), `texture-422-restarts` (85, an interval of 3), `texture-444` (100, whose standard tables have codes of 16 bits), `texture-progressive` (85, 4:2:0) and `texture-cmyk-progressive` (85). Run it in a copy of the folder. Expected: the 18 files there keep their SHA-256. Copy the five new ones, and pin theirs in `TestImagesTests`.
- [ ] **Step 5: run** `TestJpegEncoderTests` and `TestImagesTests`. Expected: all pass.
- [ ] **Step 6: commit** `#232 add an encoder of chosen coefficients for the JPEG decoder's tests`.

### Task 2: The inverse DCT

**Files:** Create `src/Maviray.Pdf/Imaging/InverseDct.cs`; `tests/Maviray.Pdf.Tests/Imaging/InverseDctTests.cs`.

**Interfaces:** Produces `internal static void InverseDct.Transform(ReadOnlySpan<short> coefficients, ReadOnlySpan<ushort> quantizers, Span<byte> samples, int stride)`: 64 coefficients and 64 quantizers in zigzag order, and 8 rows of 8 samples, `stride` apart.

- [ ] **Step 1: the failing tests.**

  | Test | It checks |
  | --- | --- |
  | `ADcCoefficientFillsTheBlock` | Every sample, for a dequantized DC of 0: 128; 8: 129; 4: 129; -4: 128; 1,016: 255; -1,024: 0; 32,767: 255 |
  | `ItIsNearTheExactTransform` | 2,000 blocks from a seeded generator, of 2, 8 and 64 values up to 5, 40, 300 and 1,000: each sample at most 1 from the exact transform's nearest integer, computed in doubles from T.81 A.3.3, and at least 99.5 % equal to it |
  | `ItDoesNotOverflow` | All 64 coefficients 2,047 or -2,048, in four sign patterns, with quantizers of 65,535: each sample is the exact transform's, clamped |
  | `SamplesOutsideTheBlockAreUntouched` | With a stride of 20, the other 12 bytes of each row keep their value |

- [ ] **Step 2: run.** Expected: they fail against a stub that writes 0.
- [ ] **Step 3: build** ruling 10.
- [ ] **Step 4: run.** Expected: all pass. **Mutants:** without the rounding term, `ADcCoefficientFillsTheBlock` fails; 32-bit sums, `ItDoesNotOverflow` fails; 16819 and 25172 swapped, `ItIsNearTheExactTransform` fails.
- [ ] **Step 5: commit** `#232 add the inverse DCT in integers`.

### Task 3: Sequential JPEGs

**Files:**
- Create in `src/Maviray.Pdf/Imaging/`: `JpegDecoder.cs`, `JpegHuffmanTable.cs`, `JpegBitReader.cs`, `JpegComponent.cs`, `JpegScanDecoder.cs`, `JpegPlane.cs`, `JpegSamples.cs`, `JpegColours.cs`.
- Modify: `src/Maviray.Pdf/Imaging/JpegImage.cs` (`Colours`).
- Test: `JpegHuffmanTableTests.cs`, `JpegDecoderTests.cs`, `JpegDamageTests.cs` in `tests/Maviray.Pdf.Tests/Imaging/`.

**Interfaces:**
- Consumes: `InverseDct.Transform`; `TestJpegEncoder`.
- Produces:
  - `JpegDecoder.Decode` (ruling 1) and `JpegDecoder.MemoryLimit`;
  - `JpegPlane(byte[] Samples, int Stride, int Width, int Height, int HorizontalStep, int VerticalStep)`: a component's plane, its own size, and how many of the image's samples one of its covers along each axis;
  - `JpegSamples(int width, int height, JpegColours colours, IReadOnlyList<JpegPlane> planes)`, with `Width`, `Height`, `Channels`, `Colours` and `void CopyRow(int row, Span<byte> samples)`, whose span is `Width * Channels` long. In this task it repeats samples and converts nothing;
  - `static JpegHuffmanTable? JpegHuffmanTable.Create(ReadOnlySpan<byte> counts, ReadOnlySpan<byte> symbols)`, null for ruling 5's invalid code.

- [ ] **Step 1: the failing tests.** The expected samples are `InverseDct`'s of the encoder's coefficients, laid out by the test, so no entropy coding is trusted twice.

  | Test | It checks |
  | --- | --- |
  | `JpegHuffmanTableTests` | Codes of 1 to 16 bits decode to their symbols, from T.81 K.3.1's luminance DC table and one with a code at each length; a table with too many codes of a length, and one with a code of all ones, give null |
  | `EachKindDecodesToItsCoefficients` | 45 by 37: grey; grey with factors 2 by 2; CMYK; RGB by an Adobe marker of 0; `SOF1` with 16-bit quantizers; sizes 1 by 1, 8 by 8, 9 by 17 |
  | `ScansAndIntervalsDoNotMatter` | CMYK with separate scans, and with intervals of 1, 2, 5 and 3 with separate scans: the samples of one scan |
  | `TablesBetweenScansCount` | CMYK with a scan for each component: a second AC table 0, its symbols reversed, before scan 2, which uses it; and a `DQT` that changes component 1's table after scan 1, which changes nothing |
  | `WhatIsNotDamageDecodes` | Ruling 8's cases for a sequential JPEG: three bytes after the last MCU; a restart marker after it; bytes before a due restart marker; Se of 0; four components at 2 by 2; `FF FF 00` in the data as one byte of 255 |
  | `EachDamageHasItsReason` (`JpegDamageTests`) | Each row of ruling 5 that a sequential JPEG can have, by its exact reason |
  | `TheLimitIsWorkedOutFromTheHeader` | Grey of 16,392 by 16,384: the limit's reason, 268,566,528 bytes. Of 16,384 by 16,384: exactly the limit, so ruling 4's reason, 4,194,304 blocks |
  | `AHugeFrameWithLittleDataAllocatesNothing` | That last call allocates under 1 MiB on its thread |

- [ ] **Step 2: run.** Expected: with stubs, every test fails.
- [ ] **Step 3: build** rulings 1 to 6, 8 and 9 for sequential frames. `SOF2` returns the reason `it is progressive` until Task 5. `JpegImage` keeps the Adobe marker's transform, and what it writes doesn't change.
- [ ] **Step 4: run** the new classes, `JpegImageTests`, `JpegProfileTests` and `DamagedJpegTests`. Expected: all pass. **Mutants:** the DC prediction not reset at a restart, `ScansAndIntervalsDoNotMatter` fails; the quantizers read at each scan, `TablesBetweenScansCount` fails; the limit compared with `>=`, `TheLimitIsWorkedOutFromTheHeader` fails; ruling 4's check left out, that test and `AHugeFrameWithLittleDataAllocatesNothing` fail.
- [ ] **Step 5: commit** `#232 decode sequential JPEGs`.

### Task 4: Upsampling and colours

**Files:** Modify `src/Maviray.Pdf/Imaging/JpegSamples.cs`. Create `tests/Maviray.Pdf.Tests/Imaging/JpegSamplesTests.cs`. Modify `JpegImageTests.cs`.

- [ ] **Step 1: the failing tests,** on planes the test makes.

  | Test | It checks |
  | --- | --- |
  | `HalfTheWidthIsInterpolated` | A plane of 0, 100 at step 2: 0, 25, 75, 100; an image of 3 columns takes the first three |
  | `HalfOfBothIsInterpolatedOnce` | Rows (0, 100) and (200, 40) at step 2 by 2 give (0, 25, 75, 100), (50, 59, 76, 85), (150, 126, 79, 55) and (200, 160, 80, 40) |
  | `OtherStepsRepeat` | Steps 3 and 4 along each axis; and step 4 across with 2 down, interpolated down only |
  | `TheEdgeIsTheComponentsOwn` | A plane 3 samples wide in a stride of 8 whose other samples are 255, and 3 rows high of 8: no 255 reaches the image |
  | `YCbCrBecomesRgb` | (76, 85, 255): (254, 0, 0); (255, 0, 0): (76, 255, 28); (128, 128, 128): (128, 128, 128) |
  | `YcckBecomesCmykAsStored` | (76, 85, 255, 9): (1, 255, 255, 9) |
  | `TheColoursFollowTheMarkers` (`JpegImageTests`) | Every row of ruling 2's table, with ids 1, 2, 3; 0, 1, 2; and `R`, `G`, `B` |

- [ ] **Step 2: run.** Expected: the interpolation and conversion tests fail; `OtherStepsRepeat`'s plain steps pass, as Task 3 repeats.
- [ ] **Step 3: build** rulings 11 and 12.
- [ ] **Step 4: run** them and Task 3's classes. Expected: all pass. **Mutants:** the plane's stride for its width, `TheEdgeIsTheComponentsOwn` fails; each axis rounded on its own, `HalfOfBothIsInterpolatedOnce` fails; Cb and Cr swapped, `YCbCrBecomesRgb` fails.
- [ ] **Step 5: commit** `#232 upsample a JPEG's chroma and convert its colours`.

### Task 5: Progressive JPEGs

**Files:** Modify `JpegDecoder.cs`, `JpegScanDecoder.cs` and `JpegComponent.cs`. Create `tests/Maviray.Pdf.Tests/Imaging/ProgressiveJpegTests.cs`. Modify `JpegDamageTests.cs` and `JpegDecoderTests.cs`.

- [ ] **Step 1: the failing tests.** Each compares with the sequential file of the same coefficients.

  | Test | It checks |
  | --- | --- |
  | `SpectralBandsGiveTheSameSamples` | Grey, 4:2:0 and CMYK: bands 1 to 5 and 6 to 63; and a band for each coefficient |
  | `RefinementsGiveTheSameSamples` | One, three and thirteen refinements; the same with intervals of 1 and 4; bands split differently in a refinement |
  | `LongEndOfBandRunsGiveTheSameSamples` | Grey of 2,000 by 1,200, all AC 0 but the last block's: a run of 32,767 blocks and another |
  | `EachBrokenScriptHasItsReason` | Ruling 7: AC before DC; an AC scan of two components; Ss 0 with Se 5; Se under Ss; Ah not the Al before; Al not one less; a coefficient sent twice; Al 14; a refinement of a coefficient never sent |
  | `WhatIsNeverSentIsNamed` | A component without a scan; coefficient 63 left out; coefficient 5's last bit left out |
  | `DamageInARefinementHasItsReason` | A new coefficient of 2 bits: a wrong code. One past the band's end: out of range |
  | `TheLimitCountsTheCoefficients` | Three components at 1 by 1, progressive: 5,352 by 5,352 is over the limit, 268,536,600 bytes; 5,344 by 5,352 isn't, so its reason is ruling 4's |

- [ ] **Step 2: run.** Expected: every test fails with `it is progressive`.
- [ ] **Step 3: build** ruling 7 and T.81 G.1.2 and G.2: coefficients in zigzag order, and for each block a 64-bit mask of its nonzero ones, so an end-of-band run in a refinement reads the mask alone.
- [ ] **Step 4: run** every class of Tasks 2 to 5. Expected: all pass. **Mutants:** the end-of-band run not reset at a restart, zeros counted without skipping the nonzero ones, the mask not updated by a refinement, and ruling 6's DC range checked after the shift: `RefinementsGiveTheSameSamples` fails for each.
- [ ] **Step 5: commit** `#232 decode progressive JPEGs`.

### Task 6: Pillow, damage, time and the fuzz target

**Files:**
- Create: `JpegPillowTests.cs`, `DamagedScanTests.cs`, `JpegTimingTests.cs` in `tests/Maviray.Pdf.Tests/Imaging/`; five seeds in `tests/Maviray.Pdf.Tests/Fuzz/Corpus/jpeg/`.
- Modify: `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`; `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs` and `FuzzCorpusTests.cs`; `docs/qa/guides/fuzzing.md`.

- [ ] **Step 1: the tests.**

  | Test | It checks |
  | --- | --- |
  | `JpegPillowTests.EachTestImageMatches` | Every `.jpg` in the test images' folder, 23 of them, and the benchmarks' ten, within ruling 13, each largest difference and mean written to the test's output |
  | `JpegPillowTests.EachSamplingFactorMatches` | The encoder's files of 45 by 37 with luma at 1 by 1, 2 by 1, 2 by 2, 1 by 2, 4 by 1, 1 by 4, 3 by 1 and 1 by 3 and chroma at 1 by 1; 2 by 2 with 2 by 1 and 1 by 2; 4 by 1 with 2 by 1 and 1 by 1; YCCK at 2 by 2, 1 by 1, 1 by 1, 2 by 2; and four components with a transform of 1 |
  | `DamagedScanTests.EveryByteChangeDecodesOrHasAReason` | Four files of the encoder, 24 by 16: sequential 4:2:0 with an interval of 2; progressive 4:2:0 with two refinements; YCCK; grey progressive. Each byte set to 0x00, 0x7F, 0x80 and 0xFF: when the file reads, `Decode` gives samples, every row of which copies, or a reason, never both, and throws nothing |
  | `JpegTimingTests` (in `TimingCollection`, Release only) | `RefinementsAtTheLimitDecodeInTenSeconds`: grey progressive of 9,264 by 9,264, each AC coefficient sent alone from Al 13 with thirteen refinements, all in end-of-band runs. `ASequentialImageAtTheLimitDecodesInTenSeconds`: grey of 16,384 by 16,384 |
  | `FuzzTargetsTests.TheJpegTargetDecodesWhatItReads` | `FuzzTargets.CheckDecoded(JpegSamples? samples, string? problem)` throws `InvalidOperationException` for neither and for both, and passes one of each; and `Run` accepts a JPEG that doesn't decode |

- [ ] **Step 2: run.** Expected: `TheJpegTargetDecodesWhatItReads` doesn't build. The others may pass at once, since they check Tasks 2 to 5 from outside, so their mutants show they can fail: chroma repeated instead of interpolated fails `EachTestImageMatches`; ruling 6's DC check left out fails `EveryByteChangeDecodesOrHasAReason` or `EachDamageHasItsReason`; the mask not used fails `RefinementsAtTheLimitDecodeInTenSeconds`.
- [ ] **Step 3: the fuzz target.** After a JPEG is read and its document written, the target decodes it, checks `CheckDecoded`, and copies every row.
- [ ] **Step 4: the seeds:** the four files of `DamagedScanTests`, as `seed-scans-<kind>`, and `texture-420.jpg`. Write them with `MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true`. Expected: only five files are added.
- [ ] **Step 5: the fuzzing guide:** an image is accepted when it reads, is drawn, and, for a JPEG, decodes or has a reason why not; and the new seeds. Its status is the day of the work.
- [ ] **Step 6: run** the classes, `FuzzCorpusTests` and `FuzzTargetsTests`. Expected: all pass. Then the fuzz target for 5 minutes on Windows, as the guide says. Expected: no finding.
- [ ] **Step 7: the suite and the gates.** `t35.sh task6 -c Release`, `gate16.sh`, `os18.sh`, and the solution's Release build. Expected: the baseline and the new tests pass; every file matches; no warning.
- [ ] **Step 8: commit** `#232 compare the decoder with Pillow, and fuzz it`.

### Task 7: The records

**Files:** Create `docs/releases/0.13.0/execution-logs/<date>-issue-232-jpeg-decoder.md`. Modify `docs/releases/0.13.0/README.md`, the spec, and #231's log.

- [ ] **Step 1: the log,** in #231's form: each task's red and green runs and mutants; the largest difference from Pillow of each file; the two timings, and how long the ten benchmark JPEGs take to decode; the seeds; each ruling made while building; the suite's count and the gates.
- [ ] **Step 2: the index and the spec.** #232's row, "P4.6 The JPEG decoder", says "In review", with links to this plan and its log. #231's row says "The review's minors merged, 2026-12-25, in [#237](https://github.com/Maviray/pdf/pull/237) as `31dc759`." #231's log gains the two rows for `f3e0ab8` in `scratchpad/p237-ci-record.md`. The spec gains ruling 14's line.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: all pass. Then commit `#232 record the JPEG decoder`, with this plan.
- [ ] **Step 4: CI.** The pull request changes `src/Maviray.Pdf/Imaging`, the harness and the corpus, so Build and Fuzz both run. Expected: Build passes, the decoder within ruling 13 of CI's Pillow 12.1.1, the guard within its ceilings, and every gate file keeps its hash; Fuzz passes for fonts, PNG and JPEG.
