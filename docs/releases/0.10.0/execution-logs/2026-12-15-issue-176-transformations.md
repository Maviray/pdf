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
    - **The tops are the highest point of the fill's top edge,** worked out by hand for each nesting, not the top of what is drawn. The spec puts a section's destination and a heading's bookmark there. In the TurnFlipRotate nesting, a corner off the fill's top edge stands above it: the edge's highest point is 731.6928, and PDFium puts the drawing's top at 765.9076, since the fill's background stretches to the 100 pt height of its turned space. The review replaced this ruling.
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
- **The review:** one fresh reviewer, on Opus, read the whole branch, `255ff6f..cc5fad0`.
  - **What it verified,** in worktrees of its own:
    - the suite, 3,519 of 3,519 in Release, and the twelve gate files' hashes;
    - the allocation guard on the branch and on `255ff6f`: invoice, table and catalogue within a few bytes, and report 45 KB higher, about 0.03%, inside the runs' noise. All four are well under their ceilings;
    - `PdfCanvas`'s `cm`, derived on its own, and the order of nested matrices;
    - each of the plan's five Review Focus cases, by probes as well as the tests;
    - by probes: turned table column headings; `KeepTogether` around a rotation, which moves on whole; rotated and turned headers and footers; `AspectRatio` in a row beside a taller item; `ShrinkToFit` in a table row, in a row and around a long paragraph, at a stable scale; three nested `ShrinkToFit`s, at 68 ms against 42 ms; and `Rotate(1e308)`, `Rotate(-0.0)` and `Rotate(-1e-20)`, the last two with no `cm`;
    - each mutant of the log fails exactly the test it names.
  - **Critical:** none.
  - **Important, fixed:** **under `FlipVertical`, or a turn past 90 degrees, a destination, a bookmark and a contents entry led to the bottom of what is drawn.** TR-01 took the highest point of the element's top edge, and a vertical flip or a half turn draws that edge at the bottom: `FlipVertical().Section("s")` around a fill from 710 to 750 had its destination at 710, which a viewer puts at the top of its window, with the section above it. Task 6's third ruling had followed that line of the spec. The spec's goal 2 and its anti-goals want them to lead to their section or heading, so the line was amended: they take the highest point of their element's box, after the transforms.
    - **Red:** `ASectionAndAHeadingThroughNestedTransformsLeadToTheirTops` compares the tops with each fill's box from PDFium again, as the plan first said, and gains two nestings, `Flip` and `HalfTurn`. `AContentsEntryLeadsToTheTopOfAFlippedHeading` and `AFlippedHeadingInsideALinkLeadsToItsTop` are new. Five cases failed: the flips and the half turn at 710 for 750, and TurnFlipRotate at 731.69 for 765.91.
    - **What changed:** `AddDestination` and `AddHeading` take the element's height, which the bounds already had, and `Transform.TopOfBox` takes the highest of the box's four corners in place of `TopOfEdge`. The untransformed path is unchanged, so RG-01's bytes hold.
    - **The mutants,** each restored and touched before the next:

      | Mutant | What failed |
      | --- | --- |
      | `TopOfBox` takes the top edge only | The five cases above, and `AHeadingAndADestinationUnderAFlipTakeTheTopOfTheirBox` |
      | `BoundsCanvas.Flush` passes a held heading's height as 0 | `AFlippedHeadingInsideALinkLeadsToItsTop` only |
    - **Green:** `TransformNavigationDocumentTests` 17 of 17, `PdfCanvasTests` 50 of 50, `PlaceCanvasTests`, `BoundsCanvasTests` and `TransformDocumentTests` all passed. The suite: 3,526 of 3,526 in Release. The twelve gate files keep their hashes.
  - **Rulings on what the reviewer set aside:**
    - **A rotation turns about the centre of the box it is drawn in,** the full width of a column item, not of what is visible. TR-02 says so, as CSS does.
    - **`AspectRatio` in a row's auto item without a height takes the rest of the page's height.** TR-06 says so; a `Height` bounds it.
    - **`ShrinkToFit` near the foot of a page draws small, rather than moving on.** TR-05 makes that the author's call.
    - **`TurnRight`'s text stands at the cell's right edge, reading downward.** That is TR-03's geometry.
    - **The order of `/QuadPoints`, and viewers that ignore them.** The spec leaves these to the viewer check; the `/Rect` still covers the area.
    - **How mirrored text copies out.** TR-04 says the library adds nothing.
    - **A last-bit difference between Windows' and Linux's sine or cosine,** at a rounding boundary. The spec's constraints accept it, as for arcs.
    - **A child hidden by `ShowWhen` inside a transform writes an empty `q`, `cm` and `Q`.** It is harmless, and no gate file meets it.
  - **Minors, for the maintainer:**
    - **A turn drops its child's reason** (`QuarterTurn`'s `None` passes only the size): `TurnLeft().ShrinkToFit()` around content that never fits names no R2, and a turn in a turn loses R1.
    - **Huge finite arguments fail only in `ToBytes`,** naming the writer's parameters: `Scale(1e39)`, `Translate(1e39, 0)`, and `Translate(1e307, 0, Unit.Millimetre)`, which becomes infinite. `Width` in millimetres does the same today.
    - **A factor below 0.00005 writes a singular matrix,** `0 0 0 0 e f cm`, after rounding to four places. The content is invisible either way.
    - **`AspectRatio(1e-300)`'s error prints a number of 300 digits.**
    - **`ATurnLeftIsAQuarterMatrix` pins five of the matrix's six numbers.** `QuarterTurnTests` checks the sizes.
    - **`TurnLeft` and `TurnRight`'s docs could say** that in a full-width item the content gets the item's width as its height, so a background or border stretches to it (Task 3's ruling).
    - **This log had recorded no allocation-guard run.** The reviewer's run is above, and CI records its own.
    - A minor on a test comment's spec reference, TR-06 for TR-01, no longer applies: the fix rewrote the comment.
- **The review's minors, fixed** at the maintainer's request ("fix in this pr"), the same day:
  - **A turn passes on its content's reason** (minor 1). `QuarterTurn` passes on a child's failure that knows its reason as it is, so the path names the element that knows why. `TurnLeft().ShrinkToFit()` around content that never fits now says "Page 1 > Content > TurnLeft > ShrinkToFit: it doesn't fit in full even at the smallest scale, 1/1024.", and a turn in a turn keeps R1.
  - **The arguments are bounded at the call** (minors 2 to 4), and the spec's argument rules are amended to say so. The factors of `Scale` and the `ratio` of `AspectRatio` are from 0.0001 to 10,000, and `Translate`'s offsets are at most 3.4028235E+38 points either way. `Scale(0.00009)`, `Scale(1e39)`, `AspectRatio(1e-300)`, `Translate(1e39, 0)` and `Translate(1e307, 0, Unit.Millimetre)` now throw at the call, naming their parameter. `Width` in millimetres, which the reviewer named as failing the same way today, is outside this item and unchanged.
  - **`ATurnLeftIsAQuarterMatrix` pins all six numbers of both turns** (minor 5): the left turn's last against the word's length as poppler reads it, and the right turn's by hand, `0 -1 1 0 -200 800`.
  - **`TurnLeft` and `TurnRight`'s docs** say that in a Column item a background or border inside the turn stretches to the column's width (minor 6).
  - **The allocation guard** (minor 7) is recorded with each CI run below.
  - **Red:** `AChildsReasonIsPassedOn`, `AShrinkThatNeverFitsInATurnSaysWhy`, `TheFactorsAreChecked`, `TheRatioIsChecked` and `TheArgumentsAreChecked` failed. The quarter matrix's new numbers passed at once, as a pin.
  - **The mutants,** each restored and touched before the next:

    | Mutant | What failed |
    | --- | --- |
    | `TurnLeft` moves by the box's width in place of its height | `ATurnLeftIsAQuarterMatrix` only |
    | `TurnRight` moves by the box's height in place of its width | `ATurnLeftIsAQuarterMatrix` only |
  - **Green:** `QuarterTurnTests` 6 of 6, `TransformDocumentTests` 29 of 29, and `PublicApiTests` 3 of 3, with the public API unchanged. The suite: 3,528 of 3,528 in Release. The twelve gate files keep their hashes.
- **CI** on pull request [#183](https://github.com/Maviray/pdf/pull/183). Fuzz runs only where a parser, its harness or its corpus changes, so Build is the one workflow:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49506269254](https://github.com/Maviray/pdf/actions/runs/49506269254) | `c5ca091` | Build passed, restoring veraPDF and Mustang from the cache: 3,552 of 3,552, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,225,824 bytes, report 141,814,440, table 322,361,776, catalogue 617,830,656. The twelve gate files in its `generated-pdfs` artifact keep 0.9.0's hashes, so RG-01 holds on Linux too |
  | [49507406983](https://github.com/Maviray/pdf/actions/runs/49507406983) | `a58cbb1` | Build passed, on the CI record: 3,552 of 3,552, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,225,824 bytes, report 141,743,424, table 322,466,464, catalogue 617,826,112 |
  | [49511030656](https://github.com/Maviray/pdf/actions/runs/49511030656) | `e45b7eb` | Build passed, after the fixed minors, restoring veraPDF and Mustang from the cache: 3,554 of 3,554, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,225,824 bytes, report 141,852,832, table 322,537,424, catalogue 617,819,944. The twelve gate files in its `generated-pdfs` artifact keep 0.9.0's hashes |
  | [49512187668](https://github.com/Maviray/pdf/actions/runs/49512187668) | `55560c7` | Build passed, on the CI record: 3,554 of 3,554, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,225,824 bytes, report 141,817,544, table 322,538,896, catalogue 617,827,720 |
