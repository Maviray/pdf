# #176 P3.18 Transformations: execution log

Issue [#176](https://github.com/Maviray/pdf/issues/176). Plan: [2026-12-15-issue-176-transformations.md](../plans/2026-12-15-issue-176-transformations.md).

- **Approval:** the maintainer approved the plan on 2026-12-15 ("yes. proceed").
- **The branch:** `feature/176-transformations`, cut from `develop` at `255ff6f`, the merge of [#182](https://github.com/Maviray/pdf/pull/182).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `255ff6f`, in Release: 3,413 of 3,413, none skipped. The twelve gate files match 0.9.0's hashes.

## 2026-12-15

- **Task 1, transforms through every canvas** (`384d554`):
  - **Red:** the build failed, because `Transform` doesn't exist.
  - **What was built:**
    - `Transform`, a map in canvas space, y down, whose turns of 0, 90, 180 and 270 degrees are exact, and `TransformStack`, which a canvas makes on its first push;
    - `ICanvas.PushTransform` and `PopTransform`. `AddLink` and `AddHeading` take the transform their area was taken in, and `AddDestination` takes the width of the top edge;
    - `PdfCanvas` writes `q` and the `cm` of each push that isn't the identity, and `Q` at its pop. A link through a transform gets the bounding box of its corners as its `/Rect`, and the corners as its `/QuadPoints` unless it is still upright. A section's or heading's top is the higher end of its top edge;
    - `BoundsCanvas` counts an area by its corners through its stack, and holds links and headings with the transform they were taken in, which `Flush` passes on. `PlaceCanvas` places headings by `PdfCanvas`'s expressions, and `NullCanvas` ignores the pushes;
    - the writer puts `/QuadPoints` right after `/Rect`.
  - **Rulings:**
    - **`TransformStack.Pop` returns the matrix it pops,** so `PdfCanvas` writes `Q` only after a `q`, without a second stack.
    - **The fast paths test that the current matrix is the identity,** not that nothing is pushed. An identity push, such as `Rotate(0)`, then writes the same links and tops, byte for byte.
    - **`Transform.TopOfEdge` and `TransformStack.Through` were added.** The three canvases work out tops and maps by one expression, so a contents entry's top equals the bookmark's.
    - **`RecordingCanvas` throws** on a pop with nothing pushed, and on transforms still pushed at the end of a page, as it does for offsets. `PdfPageWriter.AddLink`'s `quadPoints` defaults to null.
    - **`ALinkInAMirroredRotationListsItsCornersTheOtherWayRound` was added.** Ruling 4's order for a mirrored map had no test.
  - **A correction before any push:** the first commit, `5eb9d0d`, made each canvas's stack along with the canvas, against the plan's constraint. It was amended to `384d554`, where a canvas makes its stack on its first push.
  - **Green:** `TransformTests` 4 of 4, `PdfCanvasTests` 49 of 49, `BoundsCanvasTests` 3 of 3 and `PlaceCanvasTests` 1 of 1.
  - **The mutant:** with the mirror check dropped from `PdfCanvas.AddLink`, only `ALinkInAMirroredRotationListsItsCornersTheOtherWayRound` failed.
  - **The suite:** 3,431 of 3,431 in Release. The twelve gate files keep their hashes.
- **Task 2, rotate, move and flip** (`5eef5d3`):
  - **Red:** the build failed, because `DrawnTransform`, `Rotate`, `Translate`, `FlipHorizontal` and `FlipVertical` don't exist.
  - **What was built:** `DrawnTransform`, which pushes its matrix for the space it is drawn in, draws its child there and pops; its node; `Units.OffsetToPoints`, for a move in any unit, negative too; and the five methods. `HiddenContentDocumentTests`' wrappers gain `Rotate`, `Translate` and `FlipHorizontal`.
  - **Green:** `DrawnTransformTests` 3 of 3, `TransformDocumentTests` 10 of 10, `HiddenContentDocumentTests` 78 of 78 and `OnlyChildTests` 1 of 1. `PublicApiTests` passed, 3 of 3, with the five methods added to `PublicApi.txt`.
  - **The suite:** 3,456 of 3,456 in Release. The twelve gate files keep their hashes.
- **Task 3, quarter turns** (`10230af`):
  - **Red:** the build failed, because `QuarterTurn`, `TurnLeft` and `TurnRight` don't exist.
  - **What was built:** `QuarterTurn`, which measures and draws its child in its space with the sides swapped, and takes the turned size; its node; and the two methods. Content that would split, or never fits, gives `None` with its reason. The wrappers gain `TurnLeft`.
  - **A ruling:** **`ALinkInATurnIsStillARectangle` puts the link around `Width(60).Height(20).Background(…)`,** not `Width(60).Background(…).Height(20)`. A background fills the space it is drawn in, and a turn draws its child in the item's box turned, 60 × 500 here, so the plan's order filled the whole item. The test still shows a turned link that stays a rectangle, 20 × 60.
  - **Green:** `QuarterTurnTests` 5 of 5, and `TransformDocumentTests` 15 of 15 after the ruling; the plan's order had failed it with a `/Rect` 500 wide. `HiddenContentDocumentTests` 82 of 82, `OnlyChildTests` 1 of 1 and `PublicApiTests` 3 of 3.
  - **The suite:** 3,470 of 3,470 in Release. The twelve gate files keep their hashes.
- **Task 4, scale and shrink to fit** (`400eb9c`):
  - **Red:** the build failed, because `ScaleElement`, `ShrinkToFit`, `Scale` and `ShrinkToFit()` don't exist.
  - **What was built:** `ScaleElement`, which measures its child in its space over the factors and never takes more than its space; `ShrinkToFit`, which keeps a child that fits at full size and otherwise finds the largest scale that fits by halving; their nodes; and `Scale(factor)`, `Scale(x, y)` and `ShrinkToFit()`. The wrappers gain `Scale` and `ShrinkToFit`.
  - **Green:** `ScaleElementTests` 4 of 4, `ShrinkToFitTests` 4 of 4, `TransformDocumentTests` 22 of 22, `HiddenContentDocumentTests` 90 of 90, `OnlyChildTests` 1 of 1 and `PublicApiTests` 3 of 3.
  - **The suite:** 3,493 of 3,493 in Release. The twelve gate files keep their hashes.
- **Task 5, aspect ratio** (`f7652e8`):
  - **Red:** the build failed, because `AspectRatio` doesn't exist.
  - **What was built:** `AspectRatio`, which takes its space's width, or its height when the width is unbounded, and draws its child in that box; its node; and the method. With neither bounded it throws, with its reason. The wrappers gain `AspectRatio`, and `PublicApi.txt` now has NA-01's eleven methods.
  - **Green:** `AspectRatioTests` 5 of 5, `TransformDocumentTests` 28 of 28, `HiddenContentDocumentTests` 94 of 94, `OnlyChildTests` 1 of 1 and `PublicApiTests` 3 of 3.
  - **The suite:** 3,508 of 3,508 in Release. The twelve gate files keep their hashes.
- **Task 6, links, places and bookmarks through nested transforms** (`8c7c0ea`):
  - **The first run:** 6 of 11 failed. Two nesting cases couldn't be laid out, and four couldn't be read on Windows.
  - **Rulings:**
    - **The ScaleTurn nesting is `Scale(2, 0.5)`,** not `Scale(0.5, 2)`. The plan's scale leaves the turn a space 20 wide, and the 40 pt fill can never fit. The new one keeps an unequal scale outside a quarter turn, in a space of 80 × 50.
    - **Each theory case names its file short,** as `Link-ScaleTurn.pdf` or `Top-ScaleTurn.pdf`. At the full test name, the paths in this worktree were 260 to 272 characters long, and PDFium couldn't open them.
    - **The section and the heading get a box each,** the heading's 40 pt lower. Chained with the section, the heading's bookmark leads to the section's named destination (TC-01), so it has no top of its own; the second run read 0 for it in every case.
    - **The tops are the highest point of the fill's top edge,** worked out by hand for each nesting, not the top of what is drawn. The spec puts a section's destination and a heading's bookmark there. In the TurnFlipRotate nesting, the fill's lower left corner stands 6.8 pt above its top edge: the top is 731.6928, and the drawing's 738.5332.
    - **The TranslateRotate nesting turns by -45,** not 45. In all four of the plan's nestings the top edge's left end is its highest, so the plan's third mutant, which takes the left end only, failed no case. At -45 the right end is the higher, 732.0711 against 703.7868.
  - **Green:** 11 of 11 on the third run, without a change to the library.
  - **The mutants,** each restored and touched before the next:

    | Mutant | What failed |
    | --- | --- |
    | `BoundsCanvas.Flush` passes the identity in place of a held link's transform | `ALinkInARotationInsideALinkKeepsItsQuad` only |
    | `PlaceCanvas` ignores its stack when it places a heading | `AContentsEntryLeadsToATurnedHeading` only |
    | `PdfCanvas` takes a top from the top edge's left end only | The TranslateRotate case of `ASectionAndAHeadingThroughNestedTransformsLeadToTheirTops` only |
  - **The suite:** 3,519 of 3,519 in Release. The twelve gate files keep their hashes.
- **Task 7, the records:** this log; the plan; #182's last CI run, in the P3.17 log; and the 0.10.0 index's rows for #175 and #176.
