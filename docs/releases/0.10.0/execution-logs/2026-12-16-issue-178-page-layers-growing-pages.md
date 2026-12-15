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
