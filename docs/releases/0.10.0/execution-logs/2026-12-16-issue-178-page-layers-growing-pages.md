# #178 P3.20 Page layers and growing pages: execution log

Issue [#178](https://github.com/Maviray/pdf/issues/178). Plan: [2026-12-16-issue-178-page-layers-growing-pages.md](../plans/2026-12-16-issue-178-page-layers-growing-pages.md).

- **Approval:** the maintainer approved the plan on 2026-12-16 ("yes. proceed").
- **The branch:** `feature/178-page-layers-growing-pages`, cut from `develop` at `57cdb71`, the merge of [#185](https://github.com/Maviray/pdf/pull/185).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `57cdb71`, in Release: 3,610 of 3,610, none skipped. The twelve gate files match 0.9.0's hashes.

## 2026-12-16

- **Task 1, the page layers in the engine** (`5497a2e`):
  - **Red:** the build failed, because `PageSet` has no `backgroundLayer` or `foregroundLayer`.
  - **What was built:**
    - `PageSet`'s two layers, slots named "Background" and "Foreground", which `ShowsPageCount` and `Reset` take in;
    - `RunPage` measures the header, the footer, the content and the layers before it begins the page. Then it draws the page's colour, the background layer, the header, the content and the footer, and the foreground layer;
    - a layer is measured and drawn at the page's size, and one that doesn't fit throws as a header does, as the "background layer" or the "foreground layer".
  - **Green:** `PageLayerTests` and `LayoutEngineTests`, 38 of 38.
  - **The suite:** 3,616 of 3,616 in Release. The twelve gate files keep their hashes, with every page now begun after it is measured.
- **Task 2, pages as tall as their content, in the engine** (`65ae384`):
  - **Red:** the build failed, because `PageSet` has no `autoHeight`.
  - **What was built:**
    - `PageSet.AutoHeight`;
    - the page's height: its margins, header, content and footer, at least `MinPageSide`, 3 pt, and at most the set's height;
    - the content drawn in the height it measured, and the footer at the page's foot, so right after the content;
    - the layers measured at the page's own size.
  - **A ruling:** `FillingBlock`, the new test element that takes all the height it is given, runs `ElementContract` in `TestElementContractTests`, as every test element there does. The drawn height rests on that contract.
  - **Green:** `AutoHeightTests`, `PageLayerTests`, `LayoutEngineTests` and `TestElementContractTests`, 58 of 58.
  - **The suite:** 3,629 of 3,629 in Release. The twelve gate files keep their hashes.
- **Task 3, the page builder, and documents** (`45552be`):
  - **Red:** the build failed, because `PageBuilder` has no `AutoHeight` or `Foreground`, and its `Background` takes a colour. The two new classes also lacked `using System.IO.Compression;`, which was added before green.
  - **What was built:**
    - `PageBuilder.Background()`, `Foreground()` and `AutoHeight()`, with XML docs. The layers are built after the footer, so a set without them builds as before;
    - `Poppler.MediaBoxes`, which reads each page's media box from `pdfinfo -box`.
  - **Green:** `PageLayersDocumentTests` 8 of 8 and `AutoHeightDocumentTests` 9 of 9, veraPDF's check of PDF/A-2b with pages 290 and 200 pt high included. `PublicApiTests` passed, 3 of 3, and `PublicApi.txt` gained exactly the three members.
  - **The mutants,** each restored by a reverse edit and touched before the next, run against the 67 tests of `PageLayerTests`, `AutoHeightTests`, `LayoutEngineTests`, `PageLayersDocumentTests` and `AutoHeightDocumentTests`:

    | Mutant | Failed |
    | --- | --- |
    | `RunPage` draws the foreground layer before the header | 4: `TheLayersCoverThePageInOrder`, `TheLayersRepeatAndTakeNoSpace`, `TheLayersAreMeasuredAtThePagesOwnSize` and `TheBackgroundIsDrawnFirstAndTheForegroundLast` |
    | The height leaves out `MinPageSide` | 2: `APageIsAtLeast3PointsTall` and `ASetLowerThan3PointsKeepsItsHeight` |
    | The layers are measured at the set's height | 1: `TheLayersAreMeasuredAtThePagesOwnSize` |
    | The content is drawn in `space` on every page | 1: `AStretchingChildIsDrawnInTheContentsHeight` |
    | `ShowsPageCount` leaves out the layers | 2: `APageCountInALayerRunsThePasses` and `APageNumberInALayerCountsThePages` |
    | The footer stands at the set's height | 2: `APageIsAsTallAsWhatItHolds` and `ContentPastTheMaximumGoesOnToAShorterPage` |
  - **The suite:** 3,646 of 3,646 in Release. The twelve gate files keep their hashes.
- **Task 4, the records:** this log; the plan; #185's last CI run, in the P3.19 log; and the 0.10.0 index's rows for #177 and #178.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `57cdb71..ac2b194`.
  - **What it verified,** in a worktree of its own:
    - the suite, 3,657 of 3,657 in Release with 11 scratch tests of its own, and the twelve gate files' hashes;
    - **the drawn height,** by laying eleven content trees out with and without `AutoHeight`, over about 120 maximums from 140 to 900 pt, with and without a footer: about 26,600 pages in all. Every page broke in the same place and drew the same calls at the same places, each footer moved by exactly the height the page lost, no page was above its maximum or below 3 pt, and nothing was lost or drawn twice. The trees held `KeepTogether`, `RequireSpace`, page breaks, sections, headings, links, padding, borders, backgrounds and rows; a paragraph; widows and orphans; a table with a repeated header and footer; `ShowWhen`; a `KeepTogether` too tall for a page, which the engine relaxes; `Layers`; and `ShrinkToFit`;
    - a mutant that draws the content at its measured height without `AutoHeight` too: 6 tests fail, the composition sampler among them.
  - **Critical:** none. **Important:** none.
  - **Rulings on what the reviewer set aside:**
    - **A layer must fit each `AutoHeight` page's own height,** so a short page throws. The spec's own receipt, with a rotated "COPY" of 48 pt in the foreground and two copies split by a `PageBreak`, throws `LayoutException` with one or two lines a copy, and works with three. PG-01 and PG-02 say so ("measured at the page's own size", "fit in full"), so the code stands, and the question goes to the maintainer.
    - **The other layers of a root `Layers` element** in `AutoHeight` content must fit the content's measured height. A `Column` draws every item at its measured size already, so this is how `Layers` behaves in any column.
    - **A root `AlignBottom` or `AlignMiddle` sits at the top** under `AutoHeight`, as PG-02 draws the content in the height it measured.
    - **P3.21's `Columns`** keeps its measured result for the page and the size, and under `AutoHeight` the content is drawn in another size than it was measured in. P3.21's plan handles it.
    - **The header and footer are measured at the maximum,** as PG-02 says ("as today").
    - **The layer slot "Background"** shares its name with the `Background` element's step in a path, as the plan's ruling 1 has it. The error says "background layer".
    - **Errors in the header, footer and content now throw before `BeginPage`.** `BeginPage` writes nothing, and the reviewer found no visible change.
  - **Minors, for the maintainer:**
    1. `AutoHeight()`'s docs don't say that the content is drawn in its measured height, so a root `AlignBottom`, a stretching `Background` or `Border`, or a `Layers` element ends with the content, or that the layers must fit each page's height. "At least 3 points" isn't true for a set lower than 3 pt.
    2. A layer's error on an `AutoHeight` page doesn't say why its space is small: the page grew only to its content.
    3. Stale summaries: `Slot`'s names only the header, content and footer, `PageSet`'s says "pages of one size", and `LayoutEngine`'s names a header or footer that doesn't fit, not the layers.
    4. Untested, though sound by construction: a `Section`'s destination and a link's `/Rect` on a short page; a root `Background()` or `Border()` under `AutoHeight` in a document; and a document whose layer is too tall for a short page.
    5. No regression test keeps the reviewer's differential property: the same calls with and without `AutoHeight`, with only the heights and footers moving.
- **CI** on pull request [#186](https://github.com/Maviray/pdf/pull/186). Fuzz runs only where a parser, its harness or its corpus changes, so Build is the one workflow:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49676135527](https://github.com/Maviray/pdf/actions/runs/49676135527) | `1795a30` | Build passed, restoring veraPDF and Mustang from the cache: 3,672 of 3,672, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,776,704, table 322,464,824, catalogue 617,834,104. The twelve gate files in its `generated-pdfs` artifact keep 0.9.0's hashes |
  | [49677219077](https://github.com/Maviray/pdf/actions/runs/49677219077) | `3730144` | Build passed, on the CI record: 3,672 of 3,672, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,813,360, table 322,540,312, catalogue 617,836,128 |
  | [49679035810](https://github.com/Maviray/pdf/actions/runs/49679035810) | `b7c56be` | Build passed, for the maintainer's decision on short pages, restoring veraPDF and Mustang from the cache: 3,677 of 3,677, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,821,752, table 322,540,040, catalogue 617,860,864. The twelve gate files in its `generated-pdfs` artifact keep 0.9.0's hashes |
  | [49679900066](https://github.com/Maviray/pdf/actions/runs/49679900066) | `e9957ac` | Build passed, on the CI record: 3,677 of 3,677, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,817,584, table 322,257,560, catalogue 617,860,864 |
- **The maintainer's decision on short pages** ("go with your pick"), after the review: a page layer that doesn't fit an `AutoHeight` page grows it. PG-02 is amended to say so, with a dated note. The review's minors follow in a pull request of their own.
  - **The rule:** a layer that fits the page the rest makes leaves it as it is, even one that takes all the height it is given. One that doesn't fit grows the page to the height it takes on a page of the maximum height, and the footer stays at the page's foot. One that doesn't fit even at the maximum throws, naming the maximum's size. `PageBuilder`'s docs say so.
  - **Red:** `ALayerTallerThanTheContentGrowsThePage`, for each layer, and `AReceiptGrowsForItsWatermark` threw `LayoutException`, because the layer didn't fit the short page. `ALayerThatDoesntFitTheMaximumNamesIt` failed on the space it named, 595 x 420 pt, not 595 x 842. `ALayerThatFillsItsSpaceDoesntGrowThePage` passed at once, as a pin.
  - **Green:** `AutoHeightTests`, `AutoHeightDocumentTests`, `PageLayerTests`, `PageLayersDocumentTests` and `LayoutEngineTests`, 72 of 72. The spec's receipt, with its 48 pt watermark and a copy of one line on each of two pages, gets two pages 65.38 pt high, the watermark's height. A copy's own height would be 34.17.
  - **The mutants,** each restored and touched before the next, against the 40 tests of the four layer and height classes:
    - growing the page for every layer: 1 failed, `ALayerThatFillsItsSpaceDoesntGrowThePage`;
    - growing no page: 3 failed, `ALayerTallerThanTheContentGrowsThePage` for each layer and `AReceiptGrowsForItsWatermark`.
  - **The suite:** 3,651 of 3,651 in Release. The twelve gate files keep their hashes.
- **The review's minors, fixed** at the maintainer's request ("fix minors in follow up"), after #186 merged as `b24488e`, on `feature/178-review-minors`, cut from that merge. The baseline there: 3,651 of 3,651 in Release, and the twelve gate files keep their hashes.
  - **`AutoHeight()`'s docs** (minor 1) say that the content is drawn in the height it measured, so a `Background`, a `Border` or a `Layers` element around all of it ends with it, and `AlignBottom` or `AlignMiddle` around all of it leaves it at the top. They say too that the 3-point minimum gives way to a maximum lower than that, as the plan's ruling 3 has it. PG-02 says so, with a dated note. The minor's part on the layers was answered by the maintainer's decision above, and `PageBuilder`'s docs say so since `b7c56be`.
  - **A layer's error on a short page** (minor 2) needs no change, as a ruling. Since the maintainer's decision, a page grows for a layer that doesn't fit it, so the one layer that still throws is one too tall for the maximum, and its error names the maximum's size, as `ALayerThatDoesntFitTheMaximumNamesIt` and now `ALayerTooTallForTheMaximumNamesTheMaximum` check. If that is wrong, an error could still name a short page's size, for a layer that fits at the maximum but not at its own measured height, which L-03's contract rules out.
  - **The summaries** (minor 3): `Slot`'s names the page layers' slots, `PageSet`'s says that each page is the set's height or, with `AutoHeight`, as tall as what it holds, and `LayoutEngine`'s names a page layer among what throws when it doesn't fit in full.
  - **The untested cases** (minor 4), in `AutoHeightDocumentTests`:
    - `ASectionAndALinkOnAShortPageCountFromItsFoot`: a section at the top of a page 200 high, of a set 300 high, is a destination 190 from the page's foot, and a link 55 below that page's top covers 10 to 190 across and 100 to 145 up. The plan's Review Focus 3 named sections and links on a short page, and only a heading had a test;
    - `ABackgroundAndABorderAroundTheContentEndWithIt`: three items of 45 in a border of 1 make a page of 157, and the background is 180 x 137, 10 above the page's foot, as are the border's bottom band and its left one, with its top band at 146;
    - `ALayerTooTallForTheMaximumNamesTheMaximum`: a foreground 400 high on a receipt of at most 300 throws `LayoutException` from `Page 1 > Foreground`, and the space it names is 200 x 300 pt.
  - **The differential test** (minor 5): `AutoHeightDifferentialTests.AutoHeightMovesOnlyTheFooter` lays seven trees out with and without `AutoHeight`, at every 20 pt from 140 to 900, on pages 300 wide with margins of 20 and a header and a footer of 10: 546 layouts. The trees hold blocks with `KeepTogether` and `RequireSpace`; two paragraphs, one with widows and orphans of 3; a table of 60 rows with a header and a footer; a section, a heading, a link to the section and a web link; padded, bordered rows of flex, fixed and auto items; a `PageBreak`, a `ShowWhen` and a `KeepTogether` taller than the smaller pages; and `Layers`, `ShrinkToFit` and `Rotate`. Each pair takes as many pages, and draws the same calls at the same places, but the footer, which moves up by the height its page lost. Each `AutoHeight` page is between 3 pt and its maximum, and no rectangle of the content outside a transform reaches below its footer's top. Each tree's root is a column or a table, which draws what it measured, so the property holds for it as PG-02 states it.
  - **Red:** the new tests passed at once, as pins of what `b7c56be` and the branch before it built. Each is checked by a mutant, each restored and touched before the next, against the two classes' 20 tests:

    | Mutant | What failed |
    | --- | --- |
    | The content is drawn in all its space with `AutoHeight` too | `ABackgroundAndABorderAroundTheContentEndWithIt` only |
    | Each page begins at the set's height | `ASectionAndALinkOnAShortPageCountFromItsFoot`, `ABackgroundAndABorderAroundTheContentEndWithIt`, the seven differential cases and seven other tests of the document class |
    | A layer that doesn't fit its page is measured at that page's height, not the maximum's | `ALayerTooTallForTheMaximumNamesTheMaximum` and `AReceiptGrowsForItsWatermark` |
    | A page's height leaves out the footer | five of the seven differential cases. The paragraphs and the table draw no rectangle at their foot, so the footer covers only text there |
    | The footer stands at the set's foot | the seven differential cases |
  - **Green:** the two classes, 20 of 20. The suite: 3,661 of 3,661 in Release. The twelve gate files keep their hashes.
- **CI** on pull request [#187](https://github.com/Maviray/pdf/pull/187), for the fixed minors. Fuzz runs only where a parser, its harness or its corpus changes, so Build is the one workflow:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49699319401](https://github.com/Maviray/pdf/actions/runs/49699319401) | `39451ec` | Build passed, restoring veraPDF and Mustang from the cache: 3,687 of 3,687, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,815,640, table 322,485,336, catalogue 617,868,720. The twelve gate files in its `generated-pdfs` artifact keep 0.9.0's hashes |
  | [49700428444](https://github.com/Maviray/pdf/actions/runs/49700428444) | `526bfc4` | Build passed, on the CI record: 3,687 of 3,687, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,184 bytes, report 141,820,088, table 322,282,952, catalogue 617,836,128 |
