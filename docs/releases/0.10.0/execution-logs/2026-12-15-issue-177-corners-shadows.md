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
