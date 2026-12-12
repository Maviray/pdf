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
  - **The suite:** 3,156 of 3,156 in Release, with every validator and none skipped. The ten gate files and the navigation sampler keep their hashes.
