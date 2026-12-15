# #177 P3.19 Corners and shadows: execution log

Issue [#177](https://github.com/Maviray/pdf/issues/177). Plan: [2026-12-15-issue-177-corners-shadows.md](../plans/2026-12-15-issue-177-corners-shadows.md).

- **Approval:** the maintainer approved the plan on 2026-12-15 ("yes").
- **The branch:** `feature/177-corners-shadows`, cut from `develop` at `c1a0d32`, the merge of [#183](https://github.com/Maviray/pdf/pull/183).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `c1a0d32`, in Release: 3,528 of 3,528, none skipped. The twelve gate files match 0.9.0's hashes.

## 2026-12-15

- **Task 1, rounded paths, fills and clips on every canvas** (`40dd76f`):
  - **Red:** the build failed, because `CornerRadii` doesn't exist.
  - **What was built:**
    - `CornerRadii`, a box's four corners, with CSS's reduction for radii larger than the box and the inner radii a band leaves;
    - `RoundedBox`, which turns a box into one closed path, clockwise in `PathBuilder.Rectangle`'s order, or into the ring between two boxes under the nonzero rule. `PathBuilder.Kappa` became internal for it;
    - `ICanvas.FillPath`, `PushClip` and `PopClip`. `PdfCanvas` writes the paths absolute and a clip in `q` and `Q`, and throws when a page ends with a clip still pushed or a pop has none. `BoundsCanvas` counts a path's bounding box and lets the clips pass. `PlaceCanvas` and `NullCanvas` do nothing.
  - **Rulings:**
    - **`CornerRadii.IsZero` is true when every corner is sharp,** an X or a Y of 0, not only when every radius is 0. Ruling 1 counts both radii of such a corner as 0, so the box is a plain rectangle and draws as today.
    - **`PushClip` with an empty path clips to a box of no size.** A clip of nothing hides everything, and the `q` and `Q` stay balanced.
  - **Green:** `CornerRadiiTests`, `RoundedBoxTests`, `PdfCanvasTests` and `BoundsCanvasTests`, 66 of 66.
  - **The suite:** 3,541 of 3,541 in Release. The twelve gate files keep their hashes.
- **Task 2, `CornerRadius`** (`8f00c3f`):
  - **Red:** the build failed, because `Rounding` doesn't exist.
  - **What was built:** `Rounding`; the rounded `Background` and `Border`, which draw as today without one; the `CornerRadius` element, which clips its child when no chain is inside it; `CornerRadiusNode`, which walks the chain of `Border` and `Background` calls directly inside it and builds it from the inside out; `Units.LengthToPoints`; and the two methods. The wrappers gain `CornerRadius`.
  - **Rulings:**
    - **`ABorderThatEndsTheChainClipsItsChildToItsInnerBox` was added.** The plan's tests cover a clipping background, not a clipping border, whose clip is its inner box with the inner radii.
    - **The chain's last element clips even when its radii come out zero,** so the clip is a rectangle. DC-01 clips the first element below the chain and everything it draws, with no exception.
  - **Green:** `RoundingTests` 3 of 3, `CornerRadiusTests` 8 of 8, `CornerRadiusDocumentTests` 10 of 10, `HiddenContentDocumentTests` 98 of 98 and `OnlyChildTests` 1 of 1. `PublicApiTests` passed, 3 of 3, with the two methods added to `PublicApi.txt`.
  - **The suite:** 3,566 of 3,566 in Release. The twelve gate files keep their hashes.
- **Task 3, the shadow's mask** (`3f6c73b`):
  - **Red:** the build failed, because `ShadowMask` doesn't exist.
  - **What was built:** `ShadowMask`, ruling 9's mask: 4 pixels a point, halved past 2048 × 2048 pixels; the coverage from 4 × 4 samples a pixel; and three box blurs each way, in integers.
  - **A ruling:** **a pixel with no sample in a corner's square counts its column's samples times its row's,** and only the others are sampled one by one. That gives ruling 9's counts for a sixteenth of the work on a large mask. `EachPixelCountsItsSamplesInTheShape` was added: it checks every pixel of a rounded mask against the definition, sample by sample. A mutant that skipped the corners failed it and `ARoundedShapeIsRoundedBeforeItIsBlurred`.
  - **Green:** `ShadowMaskTests` 7 of 7, and 8 of 8 with the added test.
  - **The suite:** 3,574 of 3,574 in Release. The twelve gate files keep their hashes.
- **Task 4, shadows** (`b10cd1e`):
  - **Red:** the build failed, because `ShadowShape` doesn't exist.
  - **What was built:**
    - `ShadowShape` and `ICanvas.DrawShadow`. `PdfCanvas` fills a sharp shadow's path at its opacity, and draws a blurred one as an image through its mask. `BoundsCanvas` passes a shadow on without counting it, and `PlaceCanvas` and `NullCanvas` do nothing;
    - `ContentStreamBuilder.DrawShadow` and `ImageResources.UseShadow`, which write each mask once by its pixels' digest, and each image once for a mask and a colour;
    - the `Shadow` element, its node, which finds a `CornerRadius` through any shadows inside it, and the two methods, the one without a unit at a higher overload priority. The wrappers gain `Shadow`.
  - **Rulings:**
    - **`EqualShadowsShareOneMask` counts the mask in the file.** pdfimages lists a soft mask under its image's object number, so the first run's 80 `smask` rows showed the two images' objects, 3 and 4, while the file held one `DeviceGray` object that both images' `/SMask` named. The test now checks one grey image, named by both, besides the 80 `smask` rows and the two image objects.
    - **`ImageResources` also keeps a mask's digest by the mask,** so a second colour of the same shadow doesn't compute its pixels again.
  - **Green:** `ShadowTests` 6 of 6, `PdfCanvasTests` 56 of 56, `BoundsCanvasTests` 6 of 6, `ShadowDocumentTests` 10 of 10, `HiddenContentDocumentTests` 102 of 102 and `OnlyChildTests` 1 of 1. `PublicApiTests` passed, 3 of 3, and `PublicApi.txt` now has NA-01's four methods of this item.
  - **The suite:** 3,597 of 3,597 in Release. The twelve gate files keep their hashes.
- **Task 5, cards in PDF/A, in both renderers, with the same bytes** (`5b9a75e`):
  - **The first run:** the hash test failed on its placeholder, and the PDF/A and render tests passed. The hash was pinned from this Windows run, `9c8b2fc4…90393ee`, and the class passed, 3 of 3.
  - **The cards document's masks,** each written once, Flate-compressed:

    | Shadow | Pixels | Bytes |
    | --- | --- | --- |
    | The first card, blur 6 | 1511 × 312 | 13,335 |
    | Blur 4, spread 3 | 472 × 272 | 9,131 |
    | Blur 3, spread −2 | 420 × 220 | 3,074 |
    | The long card, page 1 | 1511 × 651 | 16,251 |
    | The long card, page 2 | 1511 × 542 | 15,754 |

    Each mask's one-bit image takes 34 to 141 bytes, and the whole file 75,043.
  - **Rulings:**
    - **`RadiiAreMadeSmallerOnTheOutermostBoxFirst` gains a case with bands above and below,** `Rounding(30, 0, 10, 0, 10).RadiiOf(100, 20)`, which is 20 across and 10 down at every corner. The plan's first mutant failed no test: in the plan's case the height binds, and a left band doesn't change it.
    - **The second mutant gives each pair a digest of its own.** As first written, it didn't build under nullable analysis.
  - **The mutants,** each restored and touched before the next:

    | Mutant | What failed |
    | --- | --- |
    | `Rounding.RadiiOf` fits the radius to its own box | `RadiiAreMadeSmallerOnTheOutermostBoxFirst` only, with the added case; none before it |
    | `ImageResources.UseShadow` writes a mask for each mask and colour | `EqualShadowsShareOneMask` only |
    | `BoundsCanvas.DrawShadow` counts the shape | `ALinkAroundAShadowedCardCoversTheCard` only |
    | `Shadow` draws its shape after its child | `TheShadowsRenderSoftInBothRenderers`, on the card's middle at (128, 128, 128), and the hash |
    | `Border` fills its four bands when rounded | `ARoundedBorderFollowsItsChildsCorner`, `ABandOfNoWidthTapersAtTheCorner` and `RadiiLargerThanTheBoxMakeAPill` |
  - **The suite:** 3,600 of 3,600 in Release. The twelve gate files keep their hashes.
- **Task 6, the records:** this log; the plan; #183's last CI run, in the P3.18 log; the 0.10.0 index's rows for #176 and #177; and NA-01's rule for `radius` and `blur`, amended in the spec.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `c1a0d32..2344ac4`.
  - **What it verified,** in a worktree of its own:
    - the suite, 3,600 of 3,600 in Release, and the twelve gate files' hashes;
    - each of the plan's five Review Focus cases, by probes as well as the tests: a shadowed, bordered card split over two pages, rounded and clipped on each part; radii larger than the box; a shadow and a rounded clip in a rotation; a link around a shadowed card; a very large shadow within the pixel cap; and equal shadows sharing one mask;
    - the public API's diff, exactly the four lines, and that `Shadow(c, 6, 0, 2)` takes the offsets;
    - `ShadowMask`'s ranges and its W3C box sizes. A mask of 1036 × 1036 pixels takes about 16 ms, and 300 cards of 150 different heights took 2.4 s and made 2.1 MB.
  - **Critical:** none.
  - **Important, fixed:** **a shadow ignored a `Background` or `Border` that doesn't stretch,** so under a short card in a taller cell it filled the whole cell. In a Row beside an item 150 pt tall, a card about 24 pt tall cast a grey block 150 pt tall. DC-02 takes the shape from the box as a border's box is (L-06), and a border that doesn't stretch frames only its child, so the line was amended to say so.
    - **Red:** `AShadowFollowsACardThatDoesntStretch` failed: the shadow under a card 40 pt tall, in an item 100 pt tall, ran down to 640, 100 pt below its top. `AShadowThatDoesntStretchIsItsChildsHeight` didn't build, as `Shadow` had no `stretch`.
    - **What changed:** `ShadowNode` looks through the shadows and a `CornerRadius` directly inside it for a `Border` or `Background`, and passes on whether it stretches. Without stretching, `Shadow` takes its child's measured height, as `Background` does, and fits its radius to it. `BorderNode` and `BackgroundNode` expose `Stretch`.
    - **Green:** `ShadowTests` 7 of 7, `ShadowDocumentTests` 11 of 11, and `CardsDocumentTests` 3 of 3, with the same hash. The suite: 3,602 of 3,602 in Release. The twelve gate files keep their hashes.
  - **Rulings on what the reviewer set aside:**
    - **A shadow with a spread around content hidden by `ShowWhen` draws a thin outline.** A border does the same, as CSS does, and MN-01 doesn't cover it.
    - **`Shadow().Width(100)` in a Column casts a shadow the column's width.** The order decides the box, as for `Background` under L-06; `Width` goes outside the shadow.
    - **A `CornerRadius` around a photo smaller than its box rounds the box,** as DC-01 says.
    - **A shadow of about 1000 × 1000 pt drops to one pixel a point,** as the density halves (ruling 9). The four by four samples keep its edge smooth.
    - **A shadow inside a `Scale` above 1 is coarser on the page,** but its blur grows with it, so the gradient stays smooth. The plan doesn't cover resolution under transforms.
    - **Every different shadow size computes a whole mask,** not nine pieces. The spec accepts one image for each different shadow, and ruling 12 chose it.
    - **`OverloadResolutionPriority` needs C# 13 or later.** The library targets .NET 10.
    - **An outer `Border` that stretches around a `Background` that doesn't** gives the two boxes different heights. The ring covers the difference, and the reviewer's render showed no defect.
    - **The cards' hash on Linux** is CI's to check: `build.yml` builds 0.0.0-dev, so the test runs there.
    - **`PushClip` with an empty path** stays as Task 1 ruled. Nothing reaches it.
  - **Minors, for the maintainer:**
    - **Some blurs and spreads accepted at the call fail only in `ToBytes`:** `Shadow(Black, 3e38)` and `Shadow(Black, 6, spread: 2e38)` write a `cm` number past 3.4028235E+38. The mask's box is about W + 2·spread + 3·blur, so any blur above about 1.13E+38 fails, though the XML docs allow up to 3.4028235E+38.
    - **No test fits a large radius in a `CornerRadius` with no chain:** with `FitTo` removed from `CornerRadius.Draw`, the suite still passed. A round avatar, `Width(64).Height(64).CornerRadius(1000).Image(...)`, is the case.
    - **Clips nested more than 28 deep break PDF/A-2b's limit on `q`** (rule 6.1.13-8) with no error. Thirty nested `CornerRadius(6).Background(..).Padding(4)` passed the library and failed veraPDF. P3.18's transforms share it.
    - **`CornerRadius(8).Shadow(...).Background(...)` clips its shadow away.** The spec gives that order; the XML docs could say to put `Shadow` outside `CornerRadius`.
    - **Task 5's mutant table says "only" of runs against one test class each,** not the suite: the `BoundsCanvas` mutant would also fail `AShadowPassesOnAndTakesNoSpace`.
    - **`BoundsCanvas.FillPath` allocates an array for each path command.**
- **CI** on pull request [#184](https://github.com/Maviray/pdf/pull/184). Fuzz runs only where a parser, its harness or its corpus changes, so Build is the one workflow:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49628899851](https://github.com/Maviray/pdf/actions/runs/49628899851) | `ae3d31c` | Build passed, restoring veraPDF and Mustang from the cache: 3,628 of 3,628, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,144 bytes, 320 more than on #183's runs, report 141,815,096, table 322,508,552, catalogue 617,835,696. The twelve gate files in its `generated-pdfs` artifact keep 0.9.0's hashes, so RG-01 holds on Linux too, and the cards document there has the pinned hash, so its bytes are the same on both platforms |
  | [49630266905](https://github.com/Maviray/pdf/actions/runs/49630266905) | `7daf972` | Build passed, on the CI record: 3,628 of 3,628, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,144 bytes, report 141,810,848, table 322,539,344, catalogue 617,835,696 |
- **The review's minors, fixed** at the maintainer's request ("fix minors in a follow up pr"), after #184 merged as `40687a8`, on `feature/177-review-minors`, cut from that merge:
  - **A shadow's blur and spread are at most 14,400 points** (minor 1), the largest page side PDF/A allows, and the spread either way. NA-01 is amended to say so. A blur of 3e38 or a spread of 2e38 now throws at the call, naming its parameter; before, they passed it, and the mask's `cm` failed in `ToBytes`. At the limits, with offsets of ±3.4028235E+38, both a blurred and a sharp shadow save.
  - **A large radius with no chain is pinned** (minor 2): `WithNoChainALargeRadiusIsMadeSmallerForItsBox` checks that `CornerRadius(1000)` around a block of 100 × 40 clips to corners of 20. With `FitTo` removed from `CornerRadius.Draw`, it is the one test of the suite's 3,610 that fails.
  - **PDF/A pages nest graphics states at most 28 deep** (minor 3). `ContentStreamBuilder` takes a nesting limit, which the document writer sets to 28 under PDF/A, and a `q` past it throws `InvalidOperationException`: "PDF/A allows graphics states (q) nested at most 28 deep, and this page nests them deeper. Nest fewer transforms, rounded corners or clips." Without a conformance, nothing changes. The spec's PDF/A constraints and `Conformance`'s docs say so. Before the fix, 29 rounded cards, one inside another, made a PDF/A-2b file whose content nests 29 deep, and veraPDF failed it on rule 6.1.13-8. 28 pass.
  - **`Shadow`'s and `CornerRadius`'s docs say to put `Shadow` outside `CornerRadius`** (minor 4): inside, the rounded clip hides it.
  - **Task 5's mutants, run against the whole suite** (minor 5). The table above ran each against one test class, so its "only" means within that class. On this branch's suite of 3,610, each restored and touched before the next:

    | Mutant | What failed |
    | --- | --- |
    | `Rounding.RadiiOf` fits the radius to its own box | `RadiiAreMadeSmallerOnTheOutermostBoxFirst` only |
    | `ImageResources.UseShadow` writes a mask for each mask and colour | `EqualShadowsShareOneMask` only |
    | `BoundsCanvas.DrawShadow` counts the shape | `ALinkAroundAShadowedCardCoversTheCard` and `AShadowPassesOnAndTakesNoSpace` |
    | `Shadow` draws its shape after its child | `AShadowIsDrawnUnderItsChild`, `AShadowThatDoesntStretchIsItsChildsHeight`, `ASharpShadowIsAVectorFillUnderTheCard`, `TheShadowsRenderSoftInBothRenderers` and the cards' hash |
    | `Border` fills its four bands when rounded | `ARoundedBorderFollowsItsChildsCorner`, `ABandOfNoWidthTapersAtTheCorner`, `RadiiLargerThanTheBoxMakeAPill`, `ARoundedBorderFillsTheRingBetweenItsOutlineAndItsChilds`, `ABorderThatEndsTheChainClipsItsChildToItsInnerBox`, `ABandOfNoWidthTapers` and the cards' hash |
  - **`BoundsCanvas.FillPath` allocates nothing** (minor 6): it indexes the path's commands and counts each point in place, with no array for each command.
  - **Red:** `ABlurOrSpreadPastTheLargestPageIsRefused`, `GraphicsStatesNestedDeeperThanPdfAAllowsThrow` for PDF/A-2b and 3b, and `APathsBoxIsCountedWithoutAllocating`, at 808 bytes, failed. `ASaveDeeperThanTheNestingLimitThrows` didn't build. `GraphicsStatesNestedAsDeepAsPdfAAllowsPass`, run at 29 first, failed veraPDF on rule 6.1.13-8. `AShadowAtItsLimitsSaves` and `WithNoChainALargeRadiusIsMadeSmallerForItsBox` passed at once, as pins; the second is checked by its mutant above.
  - **Green:** the seven classes changed, 163 of 163, with `PublicApiTests` unchanged. The suite: 3,610 of 3,610 in Release. The twelve gate files keep their hashes.
- **CI** on pull request [#185](https://github.com/Maviray/pdf/pull/185), for the fixed minors. Fuzz runs only where a parser, its harness or its corpus changes, so Build is the one workflow:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49657149078](https://github.com/Maviray/pdf/actions/runs/49657149078) | `88eee5d` | Build passed, restoring veraPDF and Mustang from the cache: 3,636 of 3,636, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,152 bytes, report 141,818,360, table 322,269,816, catalogue 617,832,104. The twelve gate files in its `generated-pdfs` artifact keep 0.9.0's hashes, and the cards document keeps its pinned hash |
  | [49658310103](https://github.com/Maviray/pdf/actions/runs/49658310103) | `8dac0da` | Build passed, on the CI record: 3,636 of 3,636, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,226,152 bytes, report 141,747,992, table 322,495,400, catalogue 617,827,280 |
