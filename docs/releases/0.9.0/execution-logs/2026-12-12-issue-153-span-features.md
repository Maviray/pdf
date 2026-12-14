# #153 P3.13 Span features: execution log

Issue [#153](https://github.com/Maviray/pdf/issues/153). Plan: [2026-12-12-issue-153-span-features.md](../plans/2026-12-12-issue-153-span-features.md).

- **Approval:** the maintainer approved the plan on 2026-12-12 ("yes. go ahead").
- **The branch:** `feature/153-span-features`, cut from `develop` at `917afdc`, the merge of [#163](https://github.com/Maviray/pdf/pull/163).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `917afdc`, in Release: 3,099 of 3,099.

## 2026-12-12

- **Task 1, superscript and subscript** (`a5b2c9f`):
  - **Red:** the build failed on `ScriptPosition` and the new members.
  - **What was built:**
    - `TrueTypeFont` reads the `OS/2` table's subscript and superscript sizes and offsets.
    - `SpanStyle` gains `GlyphSize` and `Shift`, worked out from the span's first font, or from the fallback of 0.65 em, raised 0.35 em or lowered 0.15 em.
    - The glyphs, the drawn hyphen, kerning and ligatures are at `GlyphSize`. The line's extent is the glyphs', moved by `Shift`. `PdfCanvas` draws each run of the span at `GlyphSize`, `Shift` above or below the baseline.
  - **A ruling:** `ScriptTests.AMissingCharacterOfARaisedSpanIsItsSize` was added beyond the plan.
    - **Why:** an extra mutant survived the plan's tests. It measured a cluster that no font covers, drawn from the first font, at `Size`.
    - **The effect:** the new test fails with that mutant.
  - **Green:** 162 of 162, with `ScriptTests`, `TrueTypeFontTests`, `KerningTests`, `LigatureTests`, `PdfCanvasTests` and `TextStyleTests`.
  - **The mutants,** each restored and touched before the next:

    | Mutant | Tests that failed |
    | --- | --- |
    | The shift left out of the extent | 3 |
    | The glyphs measured at `Size` | 4 |
    | The offsets' signs kept | 1 |
    | `PdfCanvas` drawing at `Size` | 2 |
    | The hyphen at `Size` | 1 |
    | Kerning at `Size` | 1 |
    | Ligatures at `Size` | 1 |
    | The canvas not shifting the run | 2 |
    | A cluster no font covers at `Size` | none, then 1 with the added test |

  - **The suite:** 3,116 of 3,116 in Release.
- **Task 2, underline and strikethrough styles** (`7725dc1`):
  - **Red:** the build failed on `TextLineStyle` and `SpanPaint`.
  - **What was built:**
    - `TextLineStyle`, with `Solid`, `Double`, `Dotted`, `Dashed` and `Wavy`.
    - `Underline(style, color)` and `Strikethrough(style, color)`, on the style and on a span.
    - Each decoration keeps its style. A double or wavy line makes room in its span's extent, by the plan's bands.
    - `DrawTextLine` takes each span's paint, its text, underline and strikethrough colours, in place of its colour. `PdfCanvas` draws each style by the plan's geometry.
  - **Three rulings:**
    - **`TextBuilderTests.ASpanIsStyledByItsBuilder` asserts the recorded paints,** as `TextElementTests` does. The plan renames `CanvasCall.SpanColors` to `Paints`, and this test, outside the plan's list of files, read it.
    - **`TextLineStyle.Double` suppresses CA1720,** as `NumberFormat.Decimal` does. NA-01 names the member `Double`, and CA1720 fails the build on it.
    - **`PreparedText` drops its using of `Maviray.Pdf.Writer`,** which only `RgbColor` needed.
  - **Green:** 127 of 127, with `DecorationTests`, `TextStyleTests`, `PdfCanvasTests`, `TextElementTests`, `TextBuilderTests` and `PublicApiTests`.
  - **The mutants,** each restored and touched before the next:

    | Mutant | Tests that failed |
    | --- | --- |
    | A solid line's band added to the extent | 2 |
    | The dotted line ending at the run's right edge | 2 |
    | The wave falling first | 2 |
    | The underline's colour taken from the text | 2 |
    | The element ignoring the underline's colour | 1 |
    | The double underline's lines `t` apart | 1 |
    | The decoration losing its style | 10 |
    | The double strikethrough's band taken as an underline's | 1 |
    | The line's style and colour not inherited | 1 |
    | An undefined style not refused | 2 |

    The first form of the first mutant, `if (false)`, didn't compile, for CS0162. It ran as `Solid` added to the styles that make room.
  - **The suite:** 3,140 of 3,140 in Release.
- **Task 3, backgrounds** (`79404d5`):
  - **Red:** the build failed on the missing members.
  - **What was built:**
    - `BackgroundColor(color)`, on the style and on a span. A null colour removes an inherited background.
    - Each line holds its backgrounds, measured as decorations are, from the span's ascent and descent at its `Size`, and cut to the line.
    - `PdfCanvas` fills them before the line's runs.
  - **A ruling:** `BackgroundTests.ABackgroundCutToNothingIsLeftOut` was added beyond the plan.
    - **Why:** the plan says that a background cut to nothing is left out, but none of its tests held it.
    - **The effect:** a superscript raised 20 pt, at a line height of 0.01, reaches it. The test fails with the mutant "an empty background kept".
  - **`TextStyleTests.ABackgroundIsInheritedAndRemoved`** also checks an element's `BackgroundColor(null)` over an inherited colour, beyond the plan's four checks.
  - **Green:** 132 of 132, with `BackgroundTests`, `TextStyleTests`, `PdfCanvasTests`, `TextElementTests`, `PublicApiTests`, `ScriptTests` and `DecorationTests`. With the added test, `BackgroundTests` passed 8 of 8.
  - **The mutants,** each restored and touched before the next:

    | Mutant | Tests that failed |
    | --- | --- |
    | Not cut to the line | 2 |
    | Drawn after the text | 1 |
    | A raised span's background moved with its shift | 2 |
    | Not inherited | 1 |
    | The element dropping the colour | 1 |
    | An empty background kept | 1 |
    | Its top at the line's top | 3 |

  - **The suite:** 3,151 of 3,151 in Release.
- **Task 4, the documents, RG-01 and the records:**
  - **The tests:** `SpanFeaturesDocumentTests`, with three tests, and `ConformanceVeraPdfTests.ADocumentWithSpanFeaturesPasses`, for PDF/A-2b and 3b. All five passed at once, as they check Tasks 1 to 3 from the file.
    - **`RaisedAndLoweredTextSitsByTheFontsValues`:** in Noto Sans at 12 pt, the runs are set at 12, 7.2, 12, 7.2 and 12 pt. The superscript's `Tm` is 4.2 pt above its run's, and the subscript's 0.9 pt below.
    - **`RaisedAndLoweredTextCopiesOut`,** for `x²` and `H₂O`:
      - pdftotext's text is `x2 and H2O`;
      - PDFium's text is `x\r\n2\r\n and H2O`. It starts a new line at the raised `2`, as ruling 9 measured, so the test checks it with its line breaks removed.
    - **`EveryStyleAndABackgroundDraw`:** qpdf accepts it, and poppler renders it with no diagnostics. Rendered at 300 dpi and looked at: the background covers both of its lines, every style is drawn as an underline and as a strikethrough, the double underline's second line is below the first, and the waves are clipped to their band.
  - **RG-01's comparison:** the Release suite ran on `917afdc` too, 3,099 of 3,099, in a throwaway worktree, and each PDF both runs write was compared.
    - 356 of the 360 are the same. 243 are byte for byte, and 113 differ only in their dates, IDs and XMP UUIDs, which change with each run.
    - The other four come from theories that save every case under one file name, so the case that runs last wins: `TheXmlIsByteForByteTheCallers`, `WebAddressesAreWrittenInAscii`, `VeraPdfRejectsAnIncompleteAttachment` and `VeraPdfAcceptsAConformingPage`.
      - `VeraPdfAcceptsAConformingPage` is a fifth theory of that kind, beside P3.12's four. Its file was the PDF/A-2b case on `917afdc` and the 3b case on the branch.
      - `EachProfileIsWritten`, one of P3.12's four, ended on the same case in both runs, so its files are the same.
    - The five new PDFs are the new tests': three from `SpanFeaturesDocumentTests`, and the 2b and 3b cases of `ADocumentWithSpanFeaturesPasses`.
  - **The records:**
    - this log, with the plan;
    - the release index's row for #153.
  - **A ruling:** #164's CI-record run is recorded here, not in the P3.12 log as the plan says.
    - **Why:** [#164](https://github.com/Maviray/pdf/pull/164), still open, adds that log's section for its fixes and rewrites the index's row for #152. Editing the same lines here would conflict with it.
    - **The run:** [49020354126](https://github.com/Maviray/pdf/actions/runs/49020354126), on `5cc16c6`, passed. Its install took 37 s, all from Ubuntu's archive: 3,125 of 3,125, 443 of 443 without ICU, and the allocation guard within its ceilings: invoice 1,224,384 bytes, report 141,893,240, table 322,730,744, catalogue 617,909,824.
    - **#164 merged** on 2026-12-12 as `d8f5d14`, whose tree is `5cc16c6`'s, while this branch was in review. The index's row for #152 and the P3.12 log stay as `develop` has them.
  - **The suite:** 3,156 of 3,156 in Release, with every validator and none skipped. The ten gate files and the navigation sampler keep their hashes.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `917afdc..1137240`.
  - **What it verified,** in a worktree of its own:
    - **RG-01:** with no shift, and the glyph size equal to the size, every sum is the same double as before, and a solid line in the text's colour is the same call.
    - **The geometry:** each style matches SP-03 and the plan's bands. The double lines are `t` apart, the last dot ends inside the run, and the wave peaks at `t`. Each stroke is inside `q` and `Q`, so no dash or cap reaches later drawing.
    - **Review Focus 1, 3, 4 and 5 hold.** For the fifth, a soft hyphen in a raised span was drawn in the raised run at 5 pt, raised with it.
    - **Review Focus 2's geometry holds,** each line with its own lines and backgrounds. Its drawing order didn't, as the second finding shows.
    - **The rulings** are sound, this log's record of #164's run among them.
    - **Its mutants:** two full Release suites with mutants applied passed, 3,156 of 3,156 both times.
  - **Critical:** none.
  - **Important,** each fixed by a test that failed first, in `fdfda3a`:
    - **A raised or lowered span's own line could fall outside its line.** A superscript's line stays on the baseline at its size (ruling 3), but only double and wavy lines made room (ruling 5). So in a line holding nothing but an underlined superscript, the underline sat 5.5 pt below the line's bottom, under whatever came next.
      - **The fix:** a raised or lowered span's extent also makes room for its solid, dotted or dashed line. A span that isn't moved changes no line, as before.
      - **The proof:** `ScriptTests.ALoneMovedSpansLineStaysInItsLine` failed for a superscript's solid, dotted and dashed underline and a subscript's strikethrough, and passes now. With every solid line making room, `ASolidDottedOrDashedLineLeavesTheLine` fails three times.
    - **A line's background covered the line above it.** Each line filled its backgrounds before its own text but after the line above it. At a line height of 1, the second line's background cut off the first line's descenders and underline.
      - **The fix:** the text fills every placed line's backgrounds before it draws any line, and the canvas no longer fills them with each line. A text without a background is drawn as before.
      - **The proof:** `TextElementTests.EveryLinesBackgroundIsFilledBeforeAnyLine` failed, and passes now. `EveryStyleAndABackgroundDraw` now checks that both of its lines' backgrounds come before the page's first text, which failed before the fix.
      - **`PdfCanvasTests.ABackgroundIsFilledBeforeTheText`** is removed, as the canvas no longer fills backgrounds. The element's test checks the fills' places and colours instead.
    - **Eight mutants in the new drawing code passed every test:**
      - a stroke that ignores the canvas's x or y offset;
      - a wave that never falls;
      - a background without its X or its top, or in the first span's paint;
      - a strikethrough's own colour dropped, by the element or by the canvas.

      Four tests now catch them:
      - `AStrokedLineFollowsTheOffset` draws a dashed line under an offset.
      - `EachLineStyleIsDrawnByItsGeometry` gives the strikethrough a colour of its own, and checks the wave's second half.
      - `ALinesStyleAndColourReachTheCanvas` gives the strikethrough a colour of its own.
      - `EveryLinesBackgroundIsFilledBeforeAnyLine` puts the background off the line's start and top, in the second span.

      Each mutant now fails one of them.
  - **A ruling on what the reviewer set aside, now a finding:** a font whose `post` table gives the underline a negative thickness.
    - **What happened:** a solid line drew, but a dotted, dashed or wavy one threw `ArgumentOutOfRangeException`, so the whole document failed.
    - **Why it's a finding:** a font is the caller's input, and a style shouldn't turn a font that draws into one that throws.
    - **The fix:** those styles draw, and make room, from the same rectangle the solid line fills, with a positive thickness. The solid line is drawn as before.
    - **The proof:** `PdfCanvasTests.ANegativeThicknessIsStrokedAlongItsRectangle` threw, and `DecorationTests.ALineOfANegativeThicknessMakesRoomByItsRectangle` found the line 10 pt high, not 10.5. Both pass now.
  - **Rulings on what the reviewer set aside:**
    - **Seams between two spans' backgrounds** are the viewer's anti-aliasing. SP-02 gives each run one rectangle.
    - **A font's script sizes and offsets are used as they are,** however large. SP-01 takes the font's values, and the line makes room for what they give.
    - **The X sizes of a font's scripts are ignored,** so a script is scaled evenly, as word processors scale it. SP-01 names the sizes and offsets.
    - **PDFium copies `x²` out as `x\r\n2`.** Ruling 9 leaves it to P3.16.
    - **A pattern starts again where two spans with the same style meet.** SP-03 starts each run's pattern at its left edge.
    - **Glyphs reach past their line at a line height below 1,** as before this branch. Only its clash with backgrounds was new, and that is fixed.
    - **A dash array rounds to `[0 0]` below a thickness of about 0.0005 pt.** That needs a font size under about 0.01 pt, which draws nothing visible.
    - **Contents entries inherit span styles** as any text does, and the caller chooses their style.
  - **Minors, for the maintainer:**
    - **Adjacent backgrounds with letter spacing leave a gap** of the spacing, as decorations are measured (SP-02).
    - **Allocations grow for documents that use none of the features,** within the ceilings. On Windows, from `917afdc` to the fixed branch:

      | Scenario | `917afdc` | Branch | Change |
      | --- | --- | --- | --- |
      | invoice | 1,224,416 | 1,258,928 | +2.8% |
      | report | 142,003,216 | 142,553,016 | +0.4% |
      | table | 322,735,568 | 334,515,960 | +3.6% |
      | catalogue | 617,920,288 | 618,183,032 | +0.04% |

      The table uses 95.7% of its ceiling. The larger styles and the paints are the likely cause; keeping only the paints a span needs would win some of it back.
    - **The docs:** `TextStyle`'s summary and `ResolvedTextStyle.BuiltIn` don't mention scripts or backgrounds. And "though an outer style gives the underline another", in `Underline(style, color)` and `Strikethrough(style, color)`, reads ambiguously.
- **After the fix:** 3,163 of 3,163 in Release, with every validator and none skipped. The ten gate files and the navigation sampler keep their hashes. RG-01's comparison, run again against `917afdc`, gives the same counts: 243 PDFs byte for byte, 113 that differ only in their dates, IDs and UUIDs, the same four theories, and the five new PDFs.
- **`develop` merged in:** pull request [#165](https://github.com/Maviray/pdf/pull/165) couldn't merge, so CI didn't run.
  - **Why:** #164 rewrote the release index's row for #152, next to this branch's row for #153, and git takes changes on adjacent lines as a conflict.
  - **The fix:** with the maintainer's approval, `develop` was merged in, as `90561d1`, keeping both rows.
  - **#164's records,** now that its section is on this branch: its CI-record run is in the P3.12 log beside its other run, and #152's row names #164.
  - **On the merged tree:** 3,163 of 3,163 in Release, with every validator and none skipped.
- **CI** on pull request [#165](https://github.com/Maviray/pdf/pull/165):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49032633734](https://github.com/Maviray/pdf/actions/runs/49032633734) | `7cdc2dc` | Build passed, its install taking 22 s from Ubuntu's archive: 3,189 of 3,189, 476 of 476 without ICU, and the allocation guard within its ceilings: invoice 1,258,896 bytes, report 142,438,144, table 334,257,112, catalogue 618,186,368. The table uses 95.6% of its ceiling |
  | [49038723707](https://github.com/Maviray/pdf/actions/runs/49038723707) | `a01844b` | Build passed, on the CI record, its install taking 12 s from Ubuntu's archive: 3,189 of 3,189, 476 of 476 without ICU, and the allocation guard within its ceilings: invoice 1,258,896 bytes, report 142,555,632, table 334,517,904, catalogue 618,198,464. Merged on 2026-12-13 as `ac54f01`, whose tree is `a01844b`'s |

## 2026-12-13, the minors

- **The request:** after merging #165, the maintainer asked for two of the review's three minors, the allocations and the docs, to be fixed in a follow-up pull request. The gap that letter spacing leaves between adjacent backgrounds stays. The branch is `fix/153-review-minors`, cut from `develop` at `ac54f01`.
- **The allocations** (`85c5cd4`): a sampling profiler counted the table scenario's allocations by type, on `917afdc` and on `ac54f01`. `TextStyle` grew by 6.1 MB a run and `SpanPaint[]` by 3.2 MB. `ResolvedTextStyle`, `SpanStyle`, `TextLine` and the arrays of background extents grew by 1 to 1.5 MB each.
  - **A paint** keeps its text's colour, and the others only where a line's colour differs or the span has a background: 32 bytes a span, not 104.
  - **A paragraph** makes its array of background extents only when a span has a background.
  - **A style that sets nothing,** laid over another or with another laid over it, keeps that other style rather than copying it. Each copy carries the new values, about 40 bytes, and resolving a span made two copies, even where the span and its element set nothing.
    - **`AStyleThatSetsNothingKeepsTheOther`** failed on the old `Over`, at its first `Assert.Same`, and passes on the new one.
  - **The mutants:** a paint that keeps no colour but its text's fails 5 tests, one whose underline ignores its own colour fails 2, and a paragraph that never makes its array of background extents fails 10.
  - **The guard** on Windows, all in one session:

    | Scenario | `917afdc` | `ac54f01` | Fixed | Fixed against `917afdc` |
    | --- | --- | --- | --- | --- |
    | invoice | 1,224,416 | 1,258,928 | 1,225,432 | +0.08% |
    | report | 141,964,904 | 142,482,208 | 142,033,352 | +0.05% |
    | table | 322,758,784 | 334,269,856 | 322,360,632 | -0.12% |
    | catalogue | 617,917,056 | 618,178,320 | 617,819,336 | -0.02% |

    The table uses 92.2% of its ceiling, against 95.6% before.
  - **A ruling:** the five new values stay on `TextStyle`, rather than moving to an object that only a style using them makes.
    - **Why:** keeping the other style where one sets nothing saves more than that would, with less code, as every span and element without a style of its own skips the copies.
    - **What it costs if wrong:** a document of many styled spans still pays the 40 bytes on each copy.
- **The docs** (`ca0f096`):
  - `TextStyle`'s summary names every value a style sets, and the built-in default's values for them.
  - `ResolvedTextStyle.BuiltIn`'s summary names its script, background and line style.
  - `Underline(style, color)` and `Strikethrough(style, color)` say that a line without a colour takes the text's even where an outer style gives it one.
- **The suite:** 3,164 of 3,164 in Release, with every validator and none skipped.
- **The records:** this section, #165's CI-record run in the table above, and the release index's row for #153.
- **CI** on pull request [#166](https://github.com/Maviray/pdf/pull/166). Fuzz runs only where a parser, its harness or its corpus changes, so Build is the one workflow:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49085079055](https://github.com/Maviray/pdf/actions/runs/49085079055) | `b5a7403` | Build passed, its install taking 19 s from Ubuntu's archive: 3,190 of 3,190, 476 of 476 without ICU, and the allocation guard within its ceilings: invoice 1,225,400 bytes, report 141,962,472, table 322,360,840, catalogue 617,850,632. The table uses 92.2% of its ceiling |
  | [49095875734](https://github.com/Maviray/pdf/actions/runs/49095875734) | `5ee2394` | On the CI record. Its first attempt failed before any test, at "Install veraPDF and Mustang": Maven Central answered HTTP 429, too many requests, to the first try and its three retries. Rerun at the maintainer's request, it passed, its install taking 25 s from Ubuntu's archive: 3,190 of 3,190, 476 of 476 without ICU, and the allocation guard within its ceilings: invoice 1,225,400 bytes, report 141,994,720, table 322,356,376, catalogue 617,822,864. Merged on 2026-12-13 as `8d1d418`, whose tree is `5ee2394`'s |
