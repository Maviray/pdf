# P5.1 The dark line around transparent PNGs: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a transparent PNG no longer gets a faint dark or coloured line at its edge in viewers. Each fully transparent pixel takes the colour of the visible pixel nearest to it, as in the images package since 0.14.0.

**Architecture:**
- **One rule, one piece of code:** `HiddenColours` moves from `Maviray.Pdf.Images` into the core, which the package already sees, and both use it.
- **One place in the core:** `PngImage.Decode()`, which every PNG with transparency goes through, as it is or scaled down.
- **Seven documents of the gate lists change.** Their 50 changed renders are approved from a CI run's artifact, through a draft pull request, as [#255](https://github.com/Maviray/pdf/issues/255)'s were.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler, PDFium through pypdfium2, Pillow and veraPDF, through the existing validators.

**Spec:** [P5 accessible PDF](../specs/2026-12-30-p5-accessible-pdf-design.md): IM-13, the last line of RG-02's "Also", and P5.1's row under Work items.

Work item [#264](https://github.com/Maviray/pdf/issues/264). Branch `feature/264-png-hidden-colours`, cut from `develop` at `a6762a3`, the merge of [#267](https://github.com/Maviray/pdf/pull/267). Worktree `scratchpad/w264`.

## Global Constraints

- **No visible pixel and no alpha changes,** in any document.
- **Every gate file that ruling 5 doesn't name keeps its hash,** with and without object streams, and so does every approved render that it doesn't name. The hashes are in `scratchpad/p0140/expected.txt` (20 files) and `expected-os.txt` (22).
- **The allocation guard keeps its ceilings.**
- **There is no setting and no new public API.**
- **The process rules hold:**
  - one type per file, no partial types; a small private type may stay nested;
  - tests first, and each check proved by a mutant that turns it red;
  - `TreatWarningsAsErrors`;
  - a test's added lines stay ASCII.
- **Each task ends with one commit,** `#264 <summary>`. The records are the last commit.
- **Tests run** through the scratchpad's `t35.sh`, by the scripts of `scratchpad/p264` (`cl.sh`, `muts.sh`, `suite.sh`, `gate16.sh`, `os18.sh`). `suite.sh` runs the full suite in four parts side by side, and checks that no test is left out. Mutants run in copies of the worktree.
- **The baseline** on `a6762a3`, in Release, is 6,875 tests on Windows, 6,873 passed and 2 skipped, 6,901 on Linux, and 558 without ICU.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

A throwaway draft of the whole change was built on `a6762a3` and run in full. The figures below are its own.

1. **The code moves into the core.** `HiddenColours.cs` goes from `src/Maviray.Pdf.Images` to `src/Maviray.Pdf/Imaging` by `git mv`. Its namespace, `Maviray.Pdf.Imaging`, stays, and it stays internal.
   - It gains `Spread(byte[] alphas, byte[] colours, SampleLayout layout)`, for samples and a mask as `DecodedImage.Layout` describes them, down to 1 bit a pixel. From 8 bits on, a pixel's bytes are copied. Below, its bits are, and the unused bits at a row's end stay 0.
   - `TiffPixels` uses it in place of its own `CopyPixel`, which goes. No TIFF changes by a byte.
   - *The other way:* a copy in the core. The two would drift apart.
2. **The place is `PngImage.Decode()`.** `PngDecoder.Decode` still gives the file's own samples, which the tests compare with.
   - A palette PNG's hidden pixel takes the index of a visible one, so it never points past the palette. The palette is written whole, as before (IM-13).
   - A pixel with any alpha over 0 is visible: 1 of 255, or 1 of 65,535. It keeps its colour.
3. **An image that hides nothing is passed over** before anything is allocated. Most PNGs with an alpha channel are opaque. This holds for the package's formats too.
4. **The cost,** measured here, on one thread:

   | PNG | Decoding | The rule adds |
   | --- | --- | --- |
   | 4.3 megapixels, RGBA, with transparent parts | 35 to 55 ms | 42 to 86 ms |
   | 4.3 megapixels, 1-bit grey with `tRNS` | 17 to 26 ms | 48 to 66 ms |
   | 4.3 megapixels, RGBA, opaque | 39 to 60 ms | under 1 ms |
   | the largest there can be: 238 megapixels, 1-bit grey with `tRNS`, from 29 KB | 1.2 s | up to 4.9 s |

   - **It happens once for each image** in a document, when it is written, and twice where `DownsampleImages` scales it, since the image is then decoded again to compare the two sizes (DS-02). For a logo of 0.1 megapixels that comes to 1 to 2 ms.
   - **The largest** is bounded by the 256 MiB limit. A new timing test pins that it is written within 30 seconds, as the largest lossy WebP's does.
   - **A row-by-row rewrite was tried.** It gave the same bytes, and where pixels are hidden it was at most a fifth faster. It isn't worth its length.
   - **Memory:** a byte a pixel more, while a PNG with a hidden pixel is decoded. DS-06's limit doesn't count it, by the note that P4.15 made there, since large PNGs that are read today would then be refused. The largest RGBA PNG takes 320 MiB to decode, and the largest 1-bit one with `tRNS` 483 MiB.
5. **Seven documents change, not up to eight.** The spec names the colour sampler as the eighth, but its PNGs have no transparency. IM-13's sentence is corrected, with a dated note.

   | Document | Bytes, before and after | Its pages that look different | Pixels over 8 levels off a page, poppler / PDFium, and the furthest |
   | --- | --- | --- | --- |
   | invoice | 57,005, 56,927 | all 10 | 793 / 784, 62 |
   | e-invoice | 69,843, 69,765 | all 10 | 793 / 784, 62 |
   | image sampler | 29,802, 30,172 | 4 and 5 | 1,007 / 989, 63; 524 / 512, 36 |
   | navigation sampler | 50,808, 50,730 | 6 | 2 / 815, 63 |
   | paragraph sampler | 33,573, 33,495 | 3 | 281 / 550, 63 |
   | downsampling sampler | 485,490, 489,968 | 1 | 14 / 564, 38 |
   | its PDF/A-2b version | 488,256, 492,734 | not compared by render | |

   - At 144 dpi, every pixel that differs lies in a transparent picture's box. The logo of the invoice loses a faint purple edge, since its hidden pixels are magenta. The ellipses of the downsampling sampler lose their dark edge, and the image sampler its thin lines.
   - Of the 20 files without object streams 7 change, and of the 22 with them 8, since the image sampler has a PDF/A-2b copy only there. The log records their new hashes.
   - The allocation guard stays within its ceilings: invoice 1,246,776, report 142,152,112, table 328,862,256 and catalogue 618,028,544 bytes.
6. **23 older cases fail,** each because it pins a file's hidden colours, or the memory. No expectation about a visible pixel or an alpha changes.

   | Class | Cases | How they change |
   | --- | --- | --- |
   | `PngSamplesTests` | 12 of `EachKindExpands` | the expected samples by a new helper, `DecodedPixels.WithHiddenColours(ushort[][] pixels, IEnumerable<ushort> alphas, int width, int channels)` |
   | `PngXObjectTests` | 3 of `DecodingSplitsColourAndMask` | the same helper |
   | `DownsampledPngTests` | 5 of `WhatIsAllocatedIsCounted` | a byte a pixel more is allowed for an image with a mask |
   | `DownsamplingSamplerTests` | the sampler | colours under an alpha of 0 aren't compared, as in `ImageFormatsSamplerTests` |
   | `DownsampleImagesTests` | `WithoutItNothingChanges` | its hash becomes `bbb0284f6913e630a6f7049cce27e093414cb8fcc5f16f608f982600af72abd6`, and its comment names IM-13 |
   | `ShapingOffTests` | `ShapingOffKeepsTheInvoiceGate` | its hash becomes `3e73c08412b25dcbf3f0f903d273c14f61666c94e953cbf0a8cddc39b7aad739`, and its comment names IM-13 |

   The helper uses `HiddenColours.Spread` on unpacked samples. `HiddenColoursTests` checks that method without it, and `PngHiddenColoursTests` finds each nearest pixel by trying them all.
7. **The new tests,** 66 cases:
   - `PngHiddenColoursTests`, a new class, over every kind of PNG that can hide a pixel: grey at 1, 2, 4, 8 and 16 bits, RGB at 8 and 16, and palettes at 1, 2, 4 and 8, all with `tRNS`; grey with alpha and RGBA at 8 and 16; each interlaced and not. 30 kinds, 19 by 13 pixels.
     - `EachHiddenPixelTakesTheNearestColour`, 30 cases: each hidden pixel has the colour of one of the visible pixels nearest to it, each visible one has its own, the mask is the file's, and the unused bits are 0.
     - `OtherwiseTheSamplesAreTheFiles`, 30 cases: a PNG that is hidden throughout, one whose pixels all have the least alpha over 0, and an opaque one keep the file's samples.
     - `WithoutAHiddenPixelNoMemoryIsTaken`, 2 cases, at 8 and 16 bits.
   - `HiddenColoursTests.NoFormatLeavesAFringe("png")`, 1 case.
   - `DownsampledPngTests.AScaledLogoHasNoFringe`, 2 cases, RGBA and a palette: a logo of one colour, scaled down, holds that colour in every pixel.
   - `PngTimingTests.TheLargestTransparentImageIsWritten`, 1 case.
8. **The mutants,** each in a copy of the worktree, and the tests that turn red:

   | Mutant | Red |
   | --- | --- |
   | no rule for PNG | `EachHiddenPixelTakesTheNearestColour` in all 30 cases, `NoFormatLeavesAFringe("png")`, both cases of `AScaledLogoHasNoFringe`, and the older cases of ruling 6's first two rows |
   | an image that hides nothing isn't passed over | `WithoutAHiddenPixelNoMemoryIsTaken`, both cases |
   | under 8 bits: the byte's other pixels lost; the target not cleared first; the first pixel in the low bits; rows without their unused bits | `EachHiddenPixelTakesTheNearestColour` in 8 to 12 cases, and `TiffImageTests.TransparentPixelsTakeTheNearestColour` in 6 to 9 |
   | from 8 bits: one byte copied | `EachHiddenPixelTakesTheNearestColour` in 12 cases, `NoFormatLeavesAFringe` in 2, `AScaledLogoHasNoFringe` in 1 |
   | a 16-bit alpha read as two of 8 bits | both theories of `PngHiddenColoursTests`, in 4 cases each |
   | an alpha of 1 counted as hidden | `EachHiddenPixelTakesTheNearestColour` in 8 cases, and `HiddenColoursTests` |

9. **The fuzz workflow runs on this pull request,** an hour for each target, as the change is in the parsers' folders. The harness doesn't change. Its PNGs stay under 4,096 bytes, as the seeds do, which inflate to 34 megapixels at most. That takes the rule 0.7 s here, and a file may take 10.
10. **The renders are approved from CI,** by the [rendering checks' guide](../../../qa/guides/rendering-checks.md), through a draft pull request. 50 fail first: 20 of the invoice, 20 of the e-invoice, 4 of the image sampler, and 2 each of the navigation, paragraph and downsampling samplers. Any other that fails is a finding.
11. **The documents:**
    - **the viewer check** (`docs/qa/checklists/viewer-check.md`), check 11: "a dark edge, round either of the two ellipses" stays, and the two sentences after it go, since neither file has the line any more. The status date becomes the day of the change;
    - **the P4 downsampling spec,** DS-06: a dated note that a PNG with a hidden pixel now holds another byte a pixel too, with ruling 4's two sizes;
    - **the P5 spec,** IM-13: ruling 5's correction;
    - **the images spec and the design document** have had their lines since #267.
    - The 0.14.0 index lists the line under "Known". That is a record of 0.14.0, and stays.
12. **The records:** #267's CI run goes into the 0.15.0 index, from `scratchpad/p267-ci-record.md`: the spec's row says "Approved and merged, 2026-12-30, in [#267](https://github.com/Maviray/pdf/pull/267) as `a6762a3`", with the run [52851087341](https://github.com/Maviray/pdf/actions/runs/52851087341). A row for #264, "P5.1 The dark line around transparent PNGs", says "In review", with links to this plan and its log.

## Review Focus

1. **Nearly transparent pixels are visible.** An alpha of 1 of 255, or of 1 of 65,535, whose high byte is 0, must keep its pixel's colour (Task 2: `EachHiddenPixelTakesTheNearestColour` and `OtherwiseTheSamplesAreTheFiles`).
2. **A picture that is hidden throughout** must be written, and not fail (Task 2: `OtherwiseTheSamplesAreTheFiles`).
3. **Widths that don't fill a byte,** at 1, 2 and 4 bits: a row must not run into the next, and its unused bits stay 0 (Task 2: `EachHiddenPixelTakesTheNearestColour`, 19 pixels wide).
4. **A palette with a half transparent colour:** a hidden pixel may take that colour's index, but must stay hidden (Task 2: both theories, whose palettes have one).
5. **A small file with a huge picture** must not take minutes or gigabytes (Task 2: `TheLargestTransparentImageIsWritten`).

---

### Task 1: One piece of code for both

**Files:**
- Move: `src/Maviray.Pdf.Images/HiddenColours.cs` to `src/Maviray.Pdf/Imaging/HiddenColours.cs`.
- Modify: that file, and `src/Maviray.Pdf.Images/TiffPixels.cs`.

**Interfaces:**
- Consumes: `SampleLayout`, with `Channels`, `BitDepth`, `Width`, `RowBytes` and `MaskBits`.
- Produces: `HiddenColours.Spread(byte[] alphas, byte[] colours, SampleLayout layout)`, `internal static void`.

- [ ] **Step 1: the baseline.** Reset the worktree to `a6762a3`, and run `suite.sh`. Expected: the baseline of the Global Constraints, 20 of 20 and 22 of 22.
- [ ] **Step 2: the move and the overload,** by ruling 1. It is a refactoring, and the TIFF tests are its check: `TiffImageTests.TransparentPixelsTakeTheNearestColour` has palettes and greys of 1, 2, 4, 8 and 16 bits. Expected: `TiffImageTests`, `HiddenColoursTests` and `ImageFormatsSamplerTests` pass, and the sampler's six files keep their hashes.
- [ ] **Step 3:** commit `#264 move the rule for hidden colours into the core`.

### Task 2: The rule for PNGs

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Imaging/PngHiddenColoursTests.cs`.
- Modify: `src/Maviray.Pdf/Imaging/PngImage.cs` and `HiddenColours.cs`.
- Test: `HiddenColoursTests.cs`, `DownsampledPngTests.cs`, `PngTimingTests.cs`, `PngSamplesTests.cs` and `DecodedPixels.cs` in `tests/Maviray.Pdf.Tests/Imaging`, `Writer/PngXObjectTests.cs`, `Fluent/DownsamplingSamplerTests.cs`, `Fluent/DownsampleImagesTests.cs` and `Invoice/ShapingOffTests.cs`.

**Interfaces:**
- Consumes: Task 1's overload.
- Produces: `PngImage.Decode()`, unchanged in its signature; in the tests, `DecodedPixels.WithHiddenColours(ushort[][] pixels, IEnumerable<ushort> alphas, int width, int channels)`, `ushort[][]`.

- [ ] **Step 1: the failing tests,** by ruling 7. Expected: 33 cases fail: the 30 of `EachHiddenPixelTakesTheNearestColour`, `NoFormatLeavesAFringe("png")`, and the 2 of `AScaledLogoHasNoFringe`. The other 33 pass from the start, since they pin what must not change. The mutants prove the ones that can break.
- [ ] **Step 2: the rule,** by rulings 2 and 3. Expected: the 66 cases pass, and the 23 of ruling 6 fail.
- [ ] **Step 3: those 23 say what is written now,** by ruling 6. Expected: they pass. The classes that use Pillow pass with 13.0.0 and with 12.1.1, which CI has.
- [ ] **Step 4: the mutants** of ruling 8. Expected: as its table has them.
- [ ] **Step 5: the suite and the gates,** by `suite.sh`. Expected: 6,941 tests, 6,939 passed and 2 skipped. 13 of 20 and 14 of 22 files keep their hashes, and the others are ruling 5's. The allocation guard passes.
- [ ] **Step 6:** commit `#264 give a PNG's hidden pixels a visible neighbour's colour`.

### Task 3: The documents

**Files:**
- Modify: `docs/qa/checklists/viewer-check.md`, `docs/releases/0.13.0/specs/2026-12-24-p4-image-downsampling-design.md` and `docs/releases/0.15.0/specs/2026-12-30-p5-accessible-pdf-design.md`.

- [ ] **Step 1: ruling 11's three changes.** Expected: `git diff --stat` shows these files only, each still with CRLF line endings.
- [ ] **Step 2:** commit `#264 say that transparent PNGs have no dark line`.

### Task 4: Approve the renders

- [ ] **Step 1: ask the maintainer,** then open a draft pull request. Build the solution in Release, push the branch, and open a draft into `develop`. Expected: Build fails only on ruling 10's 50 renders. A check that fails only in CI is a finding: stop, rule on it by what the artifact shows, and record it.
- [ ] **Step 2: approve them.** `gh run download <run> -n generated-pdfs`, look at each beside the approved one, and copy the 50 PNGs into `tests/Maviray.Pdf.Tests/Renders/<renderer>/`. Expected: what differs lies at the edges of transparent pictures.
- [ ] **Step 3: the hashes in CI.** Expected: the files that ruling 5 doesn't name keep their hashes, the changed ones have the local build's, and the allocation guard is within its ceilings.
- [ ] **Step 4:** commit `#264 approve the renders of transparent PNGs`, and push. Expected: Build passes with every render matching, 6,967 tests and 558 without ICU, and Fuzz passes.

### The final review

One fresh reviewer, on the most capable model, reads the whole branch, with this plan, the spec and the rulings. Critical and important findings enter one fix pass. Each fix is tested first, with the suite after, and new renders are approved as in Task 4. Minors go to the maintainer, with a question. Then the pull request leaves draft.

### Task 5: The records

**Files:**
- Create: `docs/releases/0.15.0/execution-logs/<date>-issue-264-png-hidden-colours.md`, dated the day the work is done.
- Modify: `docs/releases/0.15.0/README.md`.

- [ ] **Step 1: the log:** each task's red and green runs, the mutants, the cost, the new sizes and hashes, the renders approved and why, the gate files locally and in CI, the fuzz runs, the review, every ruling, and the deferred minors.
- [ ] **Step 2: the index,** by ruling 12.
- [ ] **Step 3: the full suite once more,** and the gates. Expected: as in Task 2. Then commit `#264 record the change to transparent PNGs`, with this plan.
- [ ] **Step 4: CI.** Expected: Build and Fuzz pass. The CI record follows the pull request's runs. After the merge, a comment on #264 lists the files that changed, and says that the colour sampler didn't.
