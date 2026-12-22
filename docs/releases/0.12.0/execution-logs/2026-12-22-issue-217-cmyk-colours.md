# #217 P4.3 CMYK colours: execution log

Issue [#217](https://github.com/Maviray/pdf/issues/217). Plan: [2026-12-22-issue-217-cmyk-colours.md](../plans/2026-12-22-issue-217-cmyk-colours.md).

- **Approval:** the maintainer approved the plan on 2026-12-22 ("yes. proceed").
- **The branch:** `feature/217-cmyk-colours`, cut from `develop` at `db5dfcd`, the merge of [#222](https://github.com/Maviray/pdf/pull/222).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `db5dfcd`, in Release: 4,508 tests, 4,506 passed and 2 skipped on Windows, `FontCatalogTests`' `LinksToFilesAreRead` and `ANamedPipeDoesntHoldUpTheSearch`. The fourteen gate files match 0.11.0's hashes, and the sixteen files with object streams match #215's.
- **The allocation guard,** in bytes, against its ceilings:

  | Scenario | Ceiling | Baseline | Task 1 | Task 2 |
  | --- | ---: | ---: | ---: | ---: |
  | invoice | 1,339,035 | 1,226,320 | 1,245,848 | 1,246,520 |
  | report | 155,738,933 | 141,794,672 | 141,991,960 | 142,138,864 |
  | table | 349,650,779 | 322,567,096 | 328,345,392 | 328,612,672 |
  | catalogue | 679,632,360 | 617,818,360 | 617,905,600 | 617,911,160 |

  Task 1 raised the invoice by 1.6% and the table by 1.8%, over the plan's 1%. `Color` grows from 3 bytes to 16, and `Color?` from 4 to 24. `ResolvedTextStyle` holds a `Color` and three `Color?`, about 15 bytes before and 88 now, and `TextStyle` four more, for every span's style, so the scenarios with the most text rise most. Task 2 added at most 0.1% to any, for `DeviceColor`'s 32 bytes in place of `RgbColor`'s 24 in span paints and shapes.

## 2026-12-22

- **Task 1, the colour** (`01dfccd`):
  - **Red:** the build failed, because there is no `Color.FromCmyk` and no `CmykColor`.
  - **What was built:** `CmykColor`, a record class of four percentages, each a finite number from 0 to 100, with `-0` kept as `0`, and `ToString` as `cmyk(c, m, y, k)` in the invariant culture. `Color` holds its three bytes, or a `CmykColor`, which is null for an RGB colour, so `default(Color)` is RGB black. `FromCmyk` checks each value with its own message, and names the parameter. `R`, `G` and `B` of a CMYK colour throw, as do `C`, `M`, `Y` and `K` of an RGB one. Equality is by kind and values, and an RGB colour keeps its hash code. `PublicApi.txt` gains the six lines of the plan.
  - **Green:** `ColorTests`, 44 of 44, `CmykColorTests`, 23 of 23, and `PublicApiTests`, 4 of 4. The solution builds with no warning.
  - **The mutants,** each restored from a copy and touched before the next:

    | Mutant | Failed |
    | --- | --- |
    | `Equals` compares only the bytes | `ACmykColourNeverEqualsAnRgbOne` and `CmykColoursAreEqualByTheirValues` |
    | `FromCmyk`'s check is `value < 0 \|\| value > 100` | `FromCmykChecksEachValue`, for NaN in each of the four |
    | `CmykColor`'s check is `value < 0 \|\| value > 100` | `EachValueIsChecked`, for NaN in each of the four |
    | `CmykColor.ToString` uses the current culture | `ToStringGivesTheValues` |
  - **Rulings:**
    - **The allocation guard needs its project built:** the test run builds only the tests, so `dotnet build -c Release benchmarks/Maviray.Pdf.Benchmarks` runs before each guard. Cost if wrong: none.
    - **The listing's writer saves the four `PublicApi.txt` files with LF:** they are put back to CRLF, so three are unchanged and the library's differs by its six lines. Cost if wrong: none.
  - **The suite:** 4,561 in Release, 4,559 passed and 2 skipped: the baseline's and 53 new tests. The fourteen gate files keep their hashes, and the sixteen files with object streams theirs.

- **Task 2, painting in CMYK** (`4891ac1`):
  - **Red:** the build failed, because there is no `DeviceColor`, no `Color.ToDevice` and no `SetFillColor` for a `CmykColor`.
  - **What was built:** `DeviceColor`, an `RgbColor` or a `CmykColor`, takes `RgbColor`'s place wherever a document's colour travels: the canvases, span paints, vector shapes, the page set, the six elements, the content-stream builder's graphics state and the shadow images. `SetFillColor` writes `c m y k k` for a CMYK colour, and `SetStrokeColor` `c m y k K`, each value divided by 100, and an RGB colour is never taken for a CMYK one. A blurred CMYK shadow is an image whose space is `[/Indexed /DeviceCMYK 0 <cmyk>]`, each byte its value times 255 divided by 100, a half rounded away from zero, keyed apart from RGB shadows.
  - **Green:** `DeviceColorTests`, 4 of 4, `ContentStreamBuilderTests`, 48 of 48, `CmykColorDocumentTests`, 16 of 16, `ShadowDocumentTests`, 15 of 15, `ColorTests`, 45 of 45, `PdfCanvasTests`, 56 of 56, `RgbColorTests`, 5 of 5, and `CardsDocumentTests`, 3 of 3. In each of the twelve places, the CMYK document's content is the RGB one's with `0 1 1 0 k` for `1 0 0 rg` and `0 1 1 0 K` for `1 0 0 RG`. The solution builds with no warning.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | `SetStrokeColor` writes `k` | `ACmykStrokeIsWrittenWithK`, `ACmykColourAlreadySetIsSkipped`, `AnRgbAndACmykColourAreNeverTheSame`, and `EachColourIsWrittenWhereItsRgbTwinIs` for the wavy strikethrough and the canvas's stroke |
    | The builder skips a colour whose `Rgb` is the one set | `AnRgbAndACmykColourAreNeverTheSame` |
    | A shadow's bytes round with `Math.Round`'s default | `ABlurredCmykShadowIsAnIndexedCmykImage`, the file holding `<4CB200FF>` |
  - **Rulings:**
    - **The twelve places are one test helper, `ColourPlaces`,** each straight in the page's content, which `CmykColorDocumentTests` and Task 3's `CmykConformanceTests` both draw. The plan names the places, but no file for them. Cost if wrong: one test file.
    - **Of the plan's mechanical test edits, only those the compiler asked for are made:** `RecordingCanvas`, `CanvasCall`, `FixedBlock`, `FillingBlock`, `SpaceProbe` and `SplittingBlock` take `DeviceColor`; `RgbColor?` as a type argument and in a tuple type becomes `DeviceColor?`; `ToRgb()` becomes `ToDevice()`, 19 times; and three render checks read `expected.Rgb`. Casts such as `(RgbColor?)Red` in a tuple compile through the conversion, and stay. No test's values change. Cost if wrong: none.
  - **The suite:** 4,589 in Release, 4,587 passed and 2 skipped: Task 1's and 28 new tests. The gate files and the files with object streams keep their hashes.

- **Task 3, PDF/A refuses a CMYK colour** (`9d458a7`):
  - **Red:** `CmykConformanceTests`' 15 refusals failed, as no exception was thrown. `AColourThatIsntDrawnIsntRefused`, 2 of 2, and `RgbColoursPassAsBefore`, 12 of 12, passed.
  - **What was built:** `DiagnosticSink` gains `RefusesCmykColors`, which `Document` sets for a conformance, as it sets `RefusesMissingGlyphs`. `CmykRefusal` throws the `LayoutException` of the plan's ruling 7, from the render pass only. `Background`, `Border`, `HorizontalLine`, `VerticalLine` and `Shadow` ask before they draw; a canvas finds its first CMYK fill or stroke when it is built, clips' items included; a text asks for the colours its drawn lines paint: the spans' backgrounds, its glyph runs, and the underlines and strikethroughs it draws; and the layout asks for a page's colour, with the path `Page n`. `SettingsBuilder.Conformance`'s list names a CMYK colour.
  - **Green:** `CmykConformanceTests`, 29 of 29, `ConformanceTests`, 60 of 60, and `CmykColorDocumentTests`, 16 of 16. Every path is the plan's, as first written: `Page 2 > Content > Column > Item 3 > Background` for a page break's next page, and `Page 1 > Content > Columns > Background` in `Columns`. veraPDF passes the two documents whose CMYK colour isn't drawn, and the twelve places in RGB. The solution builds with no warning.
  - **The mutants:**

    | Mutant | Failed |
    | --- | --- |
    | `Border` doesn't ask | `EachPlaceACmykColourIsDrawnIsRefused`, for the border |
    | A text asks for each glyph run's underline colour too | `AColourThatIsntDrawnIsntRefused`, for the underline turned off |
    | The layout doesn't ask for the page's colour | `EachPlaceACmykColourIsDrawnIsRefused`, for the page |
  - **The suite:** 4,618 in Release, 4,616 passed and 2 skipped: Task 2's and 29 new tests. The gate files and the files with object streams keep their hashes.

- **Task 4, the records:** this log; #216's log, whose #222 CI table gains the runs on its CI record; and the release index, whose #216 row says the review's minors merged in #222, and which gains a row for #217.

- **The final review,** by one fresh reviewer on the whole branch, `db5dfcd..b303e38`. It read the diff against the spec's NA-01, CM-01 to CM-03 and RG-01 and the plan's rulings, searched every caller of the canvas's colour methods, and ran 16 probe tests and one mutant in a worktree of its own, deleted since:
  - **only eight places draw a colour,** `Background`, `Border`, `HorizontalLine`, `VerticalLine`, `Shadow`, `CanvasElement`, `TextElement` and the page's colour, and each asks before it draws;
  - **in PDF/A-2b, a CMYK colour is refused with its path** in a span only the second column draws, `Page 1 > Content > Columns > Text`; in an inline element, `Page 1 > Content > Text > Inline 1 > Background`; in a header, `Page 1 > Header > Text`, from a dotted underline; and in the foreground layer, `Page 1 > Foreground > Canvas`;
  - **a `KeepTogether` around `Columns` whose text moves to page 2** is refused on `Page 2`, and on `Page 1` when `PageContext.Quiet()` keeps the sink, the mutant.

  Its verdict: ready to merge.
  - **Critical:** none.
  - **Important:** none.
  - **Rulings on what the reviewer set aside:**
    - **The implicit conversion from a null `CmykColor` throws,** as ruling 3 has it; the type is internal.
    - **CMYK colours equal to four decimals, but not exactly, are each written,** as RGB colours are.
    - **Two CMYK shadows whose values round to the same bytes share one image,** as RGB shadows do.
    - **A page's CMYK colour is refused in the render pass,** after the page has begun, as CM-03 and L-11 have it, though it is known before the layout.
    - **`ToString` gives a tiny value as `double` does,** such as `1E-05`, as CM-01 says.
    - **A shadow's bytes come from the value times 255 divided by 100,** CM-02's formula, whose halves are exact for whole percentages.
    - **The allocation guard's rise of 1.6% and 1.9%** for documents without CMYK is within its ceilings, and explained above.
    - **A `Color` of 16 bytes can tear** under writes from two threads without a lock, as any struct of that size can; that is the caller's concern.
    - **The index names this pull request as #223,** written before it existed, as #216's row named #221.
  - **Minors, for the maintainer:**
    1. **Four CMYK colours that are never drawn are still refused in PDF/A:** a `Shadow` at an opacity of 0 or without a size, a `Border` of width 0 without rounding, and a canvas shape whose path is empty or that is inside an empty clip. Without a conformance, none of them writes a `k` or `K`.
    2. **`ACmykColourInColumnsIsRefusedWithItsPath` never makes `Columns` draw quietly,** as its child fits the first column, so it wouldn't catch a quiet draw that refuses. The reviewer's `KeepTogether` case above would.
    3. **`Color` is no longer an unmanaged type:** it holds a `CmykColor` reference, which `PublicApi.txt` can't show. It is worth a line in 0.12.0's release notes.

- **CI** on pull request [#223](https://github.com/Maviray/pdf/pull/223). It touches neither `src/Maviray.Pdf/Fonts`, `src/Maviray.Pdf/Imaging` nor the fuzz paths, so Build is its only check:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51064831760](https://github.com/Maviray/pdf/actions/runs/51064831760) | `90bc30d` | Build passed, restoring veraPDF and Mustang from the cache: 4,644 of 4,644, none skipped, #222's 4,534 and the 110 new tests; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,091,288, table 328,826,840, catalogue 617,919,200. The fourteen gate files in its `generated-pdfs` artifact keep 0.11.0's hashes, and the sixteen files with object streams #215's |

  The pull request merged, 2026-12-22, as `4c692fd`, whose tree is that of `90bc30d`, before a commit could record this run, so the minors' pull request records it.

- **The review's minors, fixed** at the maintainer's request ("lets address minors in a follow up pr", with the push of #223, and "merged. lets move on" once it merged), after [#223](https://github.com/Maviray/pdf/pull/223) merged as `4c692fd`, on `feature/217-review-minors`, cut from that merge. The baseline is #223's: the tree of `4c692fd` is that of `90bc30d`, and the suite gave 4,618 in Release on the new branch, 4,616 passed and 2 skipped, as it did on `b303e38`.
  - **Colours that aren't painted** (minor 1, `8285200`). A CMYK colour is refused only where its element writes it. `Shadow` asks when it draws its shape, which has a width, a height and an opacity above 0. `Border` asks when it fills a band, or its ring when it is rounded. `CanvasElement` skips a shape or a clip whose path is empty, as `PdfCanvas` does. Each still asks before it draws anything, so a refusal keeps its path.
    - **Red:** `AColourThatIsntDrawnIsntRefused` gains five rows: a shadow of no opacity, a shadow of no size, a border of no width, a canvas shape with an empty path, and one inside an empty clip. Every row now also saves its page without a conformance, and checks that its content writes no `k` or `K`. The five failed with the refusal, and the two rows from before passed, with the new check.
    - **The shadow of no size** first had a spread of -10, which still leaves it a size: a shadow straight in a page's content stretches to the content's 260 by 160 points, so the fix didn't pass it. With a spread of -200, it failed against `Shadow.cs` as it was, put back for the run, as the row of no opacity did, and passes with the fix.
    - **Green:** `CmykConformanceTests`, 34 of 34; and `CmykColorDocumentTests`, `CanvasElementTests`, `CornerRadiusTests`, `ShadowTests`, `CornerRadiusDocumentTests`, `ShadowDocumentTests`, `ContainersPdfTests`, `DecorationTests` and `CanvasDocumentTests`, 91 of 91.
    - **`ARoundedBorderOfNoWidthIsRefused`** pins the other side: a rounded border of no width still fills the ring between its outlines, which writes `k`, so it is refused, as `Page 1 > Content > CornerRadius > Border`. It passes with the fix.
    - **The mutant,** a rounded border that asks only when a band has an area, failed it with "No exception was thrown". The file was restored from a copy, and touched.
    - **Ruling:** a rounded border of no width stays refused, rather than drawing nothing. It writes a fill in its colour, which PDF/A doesn't allow in CMYK, and drawing nothing would change the bytes of an RGB document with such a border, which RG-01 keeps. Cost if wrong: a caller who rounds a CMYK border of no width is refused for a ring of no area.
  - **Columns that move** (minor 2, `128f810`). `ACmykColourInColumnsThatMoveIsRefusedOnTheirPage` puts text in two columns, kept together, after an item 100 points high, so it doesn't fit what is left of page 1 and moves to page 2. On each page, measuring it draws it quietly into the first column. The test expects `Page 2 > Content > Column > Item 2 > KeepTogether > Columns > Text`, and passed.
    - **The mutant,** `PageContext.Quiet()` keeping the sink, failed it with `Page 1`, while `ACmykColourInColumnsIsRefusedWithItsPath` passed under it, as the review said. The file was restored from a copy, and touched.
  - **`Color` is no longer an unmanaged type** (minor 3, `71f4002`). The release index gains a section for the release notes, with that line, for the release branch to carry into them.
  - **The suite:** 4,625 in Release, 4,623 passed and the same 2 skipped on Windows, with no warnings: the baseline's 4,618 and 7 new tests. The fourteen gate files keep 0.11.0's hashes, and the sixteen files with object streams #215's. The allocation guard is within its ceilings: invoice 1,246,520 bytes, report 142,021,592, table 328,833,072, catalogue 617,925,088.

- **CI** on pull request [#224](https://github.com/Maviray/pdf/pull/224). It touches neither the fonts, the imaging code nor the fuzz paths, so Build is its only check:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [51070752449](https://github.com/Maviray/pdf/actions/runs/51070752449) | `9825e1c` | Build passed, restoring veraPDF and Mustang from the cache: 4,651 of 4,651, none skipped, #223's 4,644 and the 7 new tests; 556 of 556 without ICU; and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,061,192, table 328,830,376, catalogue 617,932,616. The fourteen gate files in its `generated-pdfs` artifact keep 0.11.0's hashes, and the sixteen files with object streams #215's |
  | [51072345315](https://github.com/Maviray/pdf/actions/runs/51072345315) | `14d4629` | Build passed, on the CI record: 4,651 of 4,651, none skipped, 556 of 556 without ICU, and the allocation guard within its ceilings: invoice 1,246,488 bytes, report 142,057,984, table 328,792,672, catalogue 617,946,696. The fourteen gate files in its `generated-pdfs` artifact keep 0.11.0's hashes, and the sixteen files with object streams #215's |
