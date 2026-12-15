# P3.18 Transformations: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** any element can be rotated, turned a quarter, scaled, flipped, moved, shrunk to fit its space, or held to an aspect ratio. Links, sections and headings inside follow it on every canvas.

**Architecture:**
- **Transforms on the canvases.** A new internal `Transform` is an affine matrix in canvas space, y down. `ICanvas` gains `PushTransform` and `PopTransform`. `PdfCanvas` writes each push as one `q` and `cm`, and its pop as `Q`, and writes nothing for an identity. Every canvas keeps the composed matrix, so link areas, destinations and headings land in page space. A link area that is no longer an upright rectangle gets `/QuadPoints`.
- **Areas carry their transform.** `AddLink` and `AddHeading` take the transform that maps their area. So what a `BoundsCanvas` holds until `Flush` keeps the transforms it was drawn in. Destinations and headings give their top edge, so the highest point after the transforms can be found.
- **Five elements:**
  - `DrawnTransform`, for `Rotate`, `Translate` and the flips, whose layout is the child's;
  - `QuarterTurn`, `ScaleElement`, `ShrinkToFit` and `AspectRatio`, which change the layout.

  Each holds one child, and joins MN-01's search.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler and PDFium for reading the documents back.

**Spec:** [P3 Transformations and layouts](../specs/2026-12-14-p3-transformations-layouts-design.md):
- NA-01's transformations, and TR-01 to TR-06;
- MN-01, for the new elements;
- RG-01.

Work item [#176](https://github.com/Maviray/pdf/issues/176). Branch `feature/176-transformations`, cut from `develop` at `255ff6f`, the merge of P3.17 in [#182](https://github.com/Maviray/pdf/pull/182). Worktree `scratchpad/w318`.

## Global Constraints

- **Nothing changes for a document without the new names** (RG-01). It is written byte for byte as on `255ff6f`, with the same passes.
  - With no transform pushed and an identity area transform, every canvas computes with today's expressions.
  - The twelve gate files keep 0.9.0's SHA-256 values. The list is `scratchpad/p090/expected.txt`.
  - The allocation guard keeps its ceilings. A canvas creates its transform stack only on its first push.
- **The element protocol (L-03) doesn't change.** `Measure` has no side effects, and no element caches a measurement.
- **The same bytes on every platform:**
  - the writer rounds to four decimals;
  - a rotation by a multiple of 90 degrees uses exact 0 and ±1;
  - nothing calls `Math.Exp`.
- **The public API** gains exactly NA-01's eleven transformation methods, on `ContainerExtensions`, each with XML docs. `PublicApi.txt` is rewritten with `MAVIRAY_PDF_WRITE_PUBLIC_API=true`, and its diff holds only those lines.
- **Arguments** are checked at the call, with `ArgumentOutOfRangeException` and ruling 10's messages.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - a test's source stays ASCII. Escapes are written by script, and the file is checked with `LC_ALL=C grep -c '[^ -~]'`;
  - clean-room.

  Each task ends with one commit, `#176 <summary>`, and the records are the last commit.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w318` and `LOGDIR` to `scratchpad/p318`. A class is picked with `--filter-class <full name>`. `scratchpad/p318/gate12.sh` compares the gate files.
- **The baseline** on `255ff6f`, in Release, passes 3,413 of 3,413, and all twelve gate files match `expected.txt`.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

1. **`Transform`** is `internal readonly record struct Transform(double A, double B, double C, double D, double E, double F)`, in `src/Maviray.Pdf/Drawing/Transform.cs`. It maps x′ = A·x + C·y + E and y′ = B·x + D·y + F, in canvas space.
   - **Members:**
     - `static Transform Identity`;
     - `bool IsIdentity`: exactly (1, 0, 0, 1, 0, 0);
     - `bool IsUpright`: B and C are 0, or A and D are 0, so it maps an upright rectangle onto one;
     - `(double X, double Y) Apply(double x, double y)`;
     - `Transform Then(Transform next)`: this one first, then `next`.
   - **Factories:**
     - `Translation(double x, double y)` and `Scaling(double x, double y)`;
     - `Rotation(double degrees)`: clockwise on the page, so (1, 0) goes to (cos, sin). The angle is first reduced into [0, 360). At 0, 90, 180 and 270 the cosine and sine are exactly 0, 1 or −1; at any other angle they are `Math.Cos` and `Math.Sin` of degrees · π / 180.
2. **The canvas protocol:**
   - **`void PushTransform(Transform transform)`:** what follows, until the matching `PopTransform()`, is drawn through `transform`. The transform is in the canvas's current coordinates, with its origin at the current offset.
   - **`void AddLink(double x, double y, double width, double height, LinkTarget target, Transform transform)`:** the area is the rectangle, mapped by `transform`. Elements pass `Transform.Identity`; only `BoundsCanvas.Flush` passes others.
   - **`void AddHeading(string title, int level, string? section, double x, double y, double width, Transform transform)`:** the heading's top edge, from (x, y) and `width` long, mapped by `transform`.
   - **`void AddDestination(string name, double x, double y, double width)`:** the section's top edge.
   - **The callers:** `SectionElement` and `HeadingElement` pass their bounds' `X`, `Y` and `Width`, or 0, 0 and 0 when the bounds are empty. `LinkElement`, `ContentsEntry` and `TextElement` pass `Transform.Identity`.
3. **`TransformStack`,** in `src/Maviray.Pdf/Drawing/TransformStack.cs`, is what each canvas keeps:
   - `Transform Current`, the composed matrix, and `int Count`;
   - `Transform Push(Transform local, double x, double y)`: its matrix about the offset (x, y) is `Translation(-x, -y).Then(local).Then(Translation(x, y))`. `Current` becomes that matrix `.Then(Current)`, and the matrix is returned;
   - `void Pop()`. With nothing pushed it throws `InvalidOperationException("No transform is pushed.")`.
4. **`PdfCanvas`:**
   - **`PushTransform`** pushes, then writes `q` and one `cm` for a transform that isn't an identity. For a pushed matrix (A, B, C, D, E, F) on a page H tall, the `cm` is `A −B −C D (C·H + E) (H − D·H − F)`. `PopTransform` writes `Q` only after a `q`.
   - **`EndPage`** throws `InvalidOperationException("{n} transforms are still pushed at the end of the page.")`.
   - **Areas:** a point goes through the area's transform, then the offset, then `Current`, and lands in PDF space as (X, H − Y).
   - **A link's `/Rect`** is the bounding box of its four corners. When the combined matrix isn't upright, the link also gets `/QuadPoints`:
     - the corners go in counter-clockwise order in PDF space, as ISO 32000 asks: the rectangle's bottom-left, bottom-right, top-right and top-left, mapped;
     - when the matrix mirrors (A·D − B·C < 0), the order is bottom-left, top-left, top-right and bottom-right instead.
   - **The writer:** `PdfPageWriter.AddLink` gains `IReadOnlyList<double>? quadPoints`. `PdfDocumentWriter` writes `/QuadPoints` right after `/Rect` when there are any.
   - **A destination's and a heading's top** is H minus the smaller canvas y of the edge's two ends (TR-01).
5. **`BoundsCanvas`** passes pushes and pops on, and keeps its own stack from where it started.
   - **The bounds:** with a transform pushed, each drawn rectangle's four corners are mapped, and their bounding box counts.
   - **Held links and headings:**
     - with no transform pushed in it, and an identity area transform, they are held as today, at its offsets;
     - otherwise each is held as its own rectangle or edge, with `transform.Then(Translation(_x, _y)).Then(Current)`, which `Flush` passes on.
6. **The other canvases:**
   - **`PlaceCanvas`** keeps the x offsets too, and a stack, so a `PlacedHeading.Top`, which a contents entry links to, equals `PdfCanvas`'s top.
   - **`NullCanvas`** does nothing.
   - **The test `RecordingCanvas`:**
     - it records a `Transform` call, with the transform, at the offset, and an `EndTransform` call;
     - its `Link` and `Heading` calls carry their transform;
     - its `Heading` and `Destination` calls carry their x and width;
     - `CanvasCall` gains `Transform? Transform = null`. Today's tests read only the `Y` of those calls.
7. **The elements,** internal, in `src/Maviray.Pdf/Elements`. Each overrides `OnlyChild` and `ShowsPageCount` with its child's, and resets its child. Below, W × H is Draw's `available`, which is the box the element is drawn in, on each page part.

   | Element | Name in a path | Measure | Draw |
   | --- | --- | --- | --- |
   | `DrawnTransform`, made by `static` `Rotate(double degrees, Element child)`, `Translate(double x, double y, Element child)`, `FlipHorizontal(Element child)` and `FlipVertical(Element child)` | `Rotate`, `Translate`, `FlipHorizontal`, `FlipVertical` | The child's: `Full` is made again as `Full(size, this)`, and the rest is passed on | The child in W × H, inside the push and pop of the transform for its box |
   | `QuarterTurn(bool left, Element child)` | `TurnLeft`, `TurnRight` | The child in H × W. `Full` gives `Full` with the sides swapped. `Partial` gives `None(this, available, reason: R1)`. `None` gives `None(this, available, needed: the child's needed size, swapped)` | The child in H × W, through (0, −1, 1, 0, 0, H) for left, or (0, 1, −1, 0, W, 0) for right |
   | `ScaleElement(double x, double y, Element child)` | `Scale` | The child in W / x × H / y. Its size times (x, y), each side at most the available's. `Full` gives `Full`, `Partial` gives `WithSize`, and `None` is passed on | The child in W / x × H / y, through `Scaling(x, y)` |
   | `ShrinkToFit(Element child)` | `ShrinkToFit` | Ruling 8's scale s, then `Full`: the child's size times s, each side at most the available's | The child in W / s × H / s, through `Scaling(s, s)` |
   | `AspectRatio(double ratio, Element child)` | `AspectRatio` | Ruling 9 | The child in ruling 9's box |

   **The transforms of a `DrawnTransform`:**
   - Rotate: `Translation(-W/2, -H/2).Then(Rotation(degrees)).Then(Translation(W/2, H/2))`;
   - FlipHorizontal: (−1, 0, 0, 1, W, 0);
   - FlipVertical: (1, 0, 0, −1, 0, H);
   - Translate: `Translation(x, y)`.
8. **ShrinkToFit's search:** the child is measured in W / s × H / s.
   - If it is `Full` at s = 1, s is 1.
   - If it isn't `Full` at s = 1/1024, the result is `None(this, available, reason: R2)`.
   - Otherwise a bisection over k in 1 to 1024: lo = 1 and hi = 1024. While hi − lo > 1, mid = (lo + hi) / 2, and lo becomes mid if the child is `Full` at mid / 1024; otherwise hi does. Then s = lo / 1024.
   - That is at most twelve measurements of the child per `Measure`. There is no cache (L-03).
9. **AspectRatio's box:**
   - **Both sides unbounded:** it throws `LayoutErrors.Error(page, this, R3, available)`.
   - **The box:** with a bounded width, w = W and h = w / ratio. Otherwise h = H and w = h · ratio.
   - **A box taller than the space:** h that doesn't fit H by `LayoutTolerance.Fits` gives `None(this, available, needed: (w, h))`.
   - **Then as `Width(w).Height(h)`:** the child is measured in w × h. `None` is passed on. The size is w × h: `Full` gives `Full`, and `Partial` gives `WithSize`.
10. **Messages:**
    - **R1:** `a turned element is kept on one page, and its content doesn't fit in the space.`
    - **R2:** `it doesn't fit in full even at the smallest scale, 1/1024.`
    - **R3:** `an aspect ratio needs a bounded width or a bounded height.`
    - **Arguments:**
      - `Rotate`: `The angle must be finite.`;
      - `Scale`: `A scale factor must be positive and finite.`;
      - `Translate`: `An offset must be finite.`;
      - `AspectRatio`: `The ratio must be positive and finite.`;
      - a unit that isn't defined, as today: `The unit isn't a defined value.`
    - **`Units.OffsetToPoints(double value, Unit unit, string paramName)`** converts a signed, finite length. `Translate` uses it, and P3.19's shadow offsets will.
11. **The fluent side:**
    - **Nodes** in `src/Maviray.Pdf/Fluent/Nodes`, as `PaddingNode` is: `DrawnTransformNode(Func<Element, Element> make)`, `QuarterTurnNode(bool left)`, `ScaleNode(double x, double y)`, `ShrinkToFitNode()` and `AspectRatioNode(double ratio)`.
    - **The methods,** on `ContainerExtensions`: `Rotate`, `TurnLeft`, `TurnRight`, `Scale(factor)`, `Scale(x, y)`, `FlipHorizontal`, `FlipVertical`, `Translate(x, y)`, `Translate(x, y, unit)`, `ShrinkToFit` and `AspectRatio`.
12. **A measured size never exceeds the space.** (W / x) · x can pass W by a rounding, so `Scale` and `ShrinkToFit` take each side at most at the available's.
13. **MN-01:** each element's task adds its wrappers to `HiddenContentDocumentTests`' `Wrappers` and `Through`. `OnlyChildTests` holds each element's override. The wrappers:
    - `Rotate`: `Rotate(10)`; `Translate`: `Translate(1, 1)`; `FlipHorizontal`: `FlipHorizontal()`;
    - `TurnLeft`: `TurnLeft()`;
    - `Scale`: `Scale(0.5)`; `ShrinkToFit`: `ShrinkToFit()`;
    - `AspectRatio`: `AspectRatio(10)`.
14. **Reading the files back:**
    - **Matrices:** documents are written with `settings.Compression(CompressionLevel.NoCompression)`, and their content is read as Latin-1. A regex on `q\n` followed by six numbers and ` cm\n` finds each matrix, as `InlineElementDocumentTests` does.
    - **Quad points:** `PdfLinkAnnotation` gains `IReadOnlyList<double>? QuadPoints`, read from its `Dictionary`.
    - **Drawn boxes:** `Pdfium.Objects`.
    - **Tolerances:** matrices within 0.001, and areas and tops within 0.5 pt (RG-02).

## Review Focus

1. **A hyperlink span in rotated text** is clickable on its rotated area. This goes through `TextElement`'s link areas, not `LinkElement` (Task 2).
2. **A rotated block that splits across pages** turns each part about its own box (Task 2).
3. **A turned inline element** takes its turned size in its line, and a rotated one keeps its upright box (Task 3).
4. **A link inside a rotated block inside an outer link** keeps its rotated quadrilateral after the outer link's `Flush`. The outer link covers the rotated bounding box (Task 6).
5. **A contents entry for a heading without a section,** inside a transform, links to the heading's turned top. This goes through `PlaceCanvas` and `PlaceTarget` (Task 6).

---

### Task 1: Transforms on every canvas

**Files:**
- Create:
  - `src/Maviray.Pdf/Drawing/Transform.cs` and `TransformStack.cs`;
  - `tests/Maviray.Pdf.Tests/Drawing/TransformTests.cs`, `BoundsCanvasTests.cs` and `PlaceCanvasTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Drawing/ICanvas.cs`, `PdfCanvas.cs`, `BoundsCanvas.cs`, `PlaceCanvas.cs` and `NullCanvas.cs`;
  - `src/Maviray.Pdf/Writer/PdfPageWriter.cs` and `PdfDocumentWriter.cs`;
  - the callers: `src/Maviray.Pdf/Elements/SectionElement.cs`, `HeadingElement.cs`, `LinkElement.cs`, `ContentsEntry.cs` and `TextElement.cs`;
  - `tests/Maviray.Pdf.Tests/Drawing/RecordingCanvas.cs`, `CanvasCall.cs` and `PdfCanvasTests.cs`;
  - `tests/Maviray.Pdf.Tests/Validation/PdfLinkAnnotation.cs`.

**Interfaces:**
- Produces: `Transform`, `TransformStack`, and the canvas protocol of rulings 1 to 3. `CanvasCall.Transform` and `PdfLinkAnnotation.QuadPoints`, for the tests.

- [ ] **Step 1: the failing tests.**
  - **`TransformTests`:**

    | Test | It checks |
    | --- | --- |
    | `ARotationByQuarterTurnsIsExact` | `Rotation(90)` is (0, 1, −1, 0, 0, 0), `Rotation(-90)` is (0, −1, 1, 0, 0, 0), `Rotation(180)` is (−1, 0, 0, −1, 0, 0), `Rotation(450)` equals `Rotation(90)`, and `Rotation(360).IsIdentity` |
    | `ARotationTurnsClockwiseOnThePage` | `Rotation(30).Apply(1, 0)` is (0.8660254037844386, 0.5), within 1e-12 |
    | `ThenAppliesTheFirstTransformFirst` | `Translation(10, 0).Then(Scaling(2, 3)).Apply(1, 1)` is (22, 3) |
    | `UprightTransformsKeepRectanglesUpright` | `Scaling(-1, 1)`, `Rotation(90)` and `Translation(5, 5)` are upright; `Rotation(30)` isn't |
  - **`PdfCanvasTests`,** on its 595 × 842 page:
    - **The box:** (0, 0, 100, 40) at offset (50, 50).
    - **The rotation:** 30 degrees about the box's centre, given as `Translation(-50, -20).Then(Rotation(30)).Then(Translation(50, 20))`.
    - **The values below were worked out by hand.** If one disagrees with the code, check it against ruling 4's formula before changing the code.

    | Test | It checks |
    | --- | --- |
    | `ATransformIsOneSaveMatrixAndRestore` | A fill of the box inside the rotation gives `q\n0.866 -0.5 0.5 0.866 -372.6025 153.4284 cm\n`, then `50 752 100 40 re\nf\n`, then `Q\n` |
    | `AnIdentityWritesNothing` | `Transform.Identity` and `Rotation(0)` around a fill: no ` cm\n`, `q\n` or `Q\n` in the content |
    | `NestedTransformsNest` | `Translation(10, 0)`, then `Scaling(2, 2)`, both at offset (0, 0), around a fill: `1 0 0 1 10 0 cm`, then `2 0 0 2 0 -842 cm`, then the fill, then `Q\nQ\n` |
    | `ALinkInARotationGetsQuadPointsAndTheirBoundingBox` | `AddLink(0, 0, 100, 40, new AddressTarget("https://example.com/"), Transform.Identity)` in the rotation writes `/Rect` 46.6987 729.6795 153.3013 814.3205, and `/QuadPoints` 46.6987 779.6795 133.3013 729.6795 153.3013 764.3205 66.6987 814.3205, in the writer's array format |
    | `ALinkInAQuarterTurnIsARectangle` | The same link turned 90 degrees about the centre: `/Rect` 80 722 120 822, and no `/QuadPoints` |
    | `AHeadingInARotationTakesTheHighestPointOfItsTopEdge` | `AddHeading("A", 1, null, 0, 0, 100, Transform.Identity)` in the rotation: the outline item's `/XYZ null 814.3205 null` |
    | `ADestinationInARotationTakesTheHighestPointOfItsTopEdge` | `AddDestination("d", 0, 0, 100)` in the rotation: `/XYZ null 814.3205 null` |
    | `ATransformStillPushedAtTheEndOfThePageThrows` | `InvalidOperationException`, "1 transforms are still pushed at the end of the page." |
    | `PoppingNoTransformThrows` | `InvalidOperationException`, "No transform is pushed." |
  - **`BoundsCanvasTests`,** over a `RecordingCanvas`:

    | Test | It checks |
    | --- | --- |
    | `TheBoundsOfATurnedFillAreItsTurnedBox` | A fill of (0, 0, 100, 40) inside `Translation(-50, -20).Then(Rotation(90)).Then(Translation(50, 20))`: `Box` is (30, −30, 40, 100) |
    | `AHeldLinkKeepsTheTransformItWasAddedIn` | Offset (5, 5), `Rotation(90)`, `AddLink(0, 0, 10, 20, target, Transform.Identity)`, pop both, `Flush`: the recorded `Link` is at (0, 0), 10 × 20, with the transform (0, 1, −1, 0, 5, 5) |
    | `AHeldLinkWithoutTransformsIsHeldAsToday` | Offset (5, 5), `AddLink(1, 2, 10, 20, target, Transform.Identity)`, pop, `Flush`: the recorded `Link` is at (6, 7), 10 × 20, with the identity |
  - **`PlaceCanvasTests`:** `AHeadingInATransformIsPlacedAtItsTurnedTop`. A 595 × 842 page, offset (50, 50), and the 30-degree rotation; `AddHeading("A", 1, null, 0, 0, 100, Transform.Identity)`. The recorder's `PlacedHeading.Top` is 814.3205, within 0.0001.

- [ ] **Step 2: run them.** `--filter-class` for each of the four classes. Expected: the build fails, because `Transform` and `PushTransform` don't exist.

- [ ] **Step 3: build rulings 1 to 6.**
  - `Transform` and `TransformStack`;
  - the canvas protocol, and the four canvases;
  - the writer's `/QuadPoints`;
  - the callers' new arguments;
  - `RecordingCanvas`, `CanvasCall`, and `PdfLinkAnnotation.QuadPoints`.

- [ ] **Step 4: run the four classes.** Expected: all pass.

- [ ] **Step 5: the suite and the gates.** `t35.sh task1 -c Release`, then `gate12.sh`. Expected: every test passes, and twelve of twelve gate files match (RG-01).

- [ ] **Step 6: commit** `#176 carry transforms through every canvas`.

### Task 2: Rotate, Translate and the flips

**Files:**
- Create:
  - `src/Maviray.Pdf/Elements/DrawnTransform.cs` and `src/Maviray.Pdf/Fluent/Nodes/DrawnTransformNode.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/DrawnTransformTests.cs` and `tests/Maviray.Pdf.Tests/Fluent/TransformDocumentTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`: `Rotate`, both `Translate` methods, `FlipHorizontal` and `FlipVertical`;
  - `src/Maviray.Pdf/Fluent/Nodes/Units.cs`: `OffsetToPoints`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Fluent/HiddenContentDocumentTests.cs`.

**Interfaces:**
- Consumes: Task 1's `Transform` and `PushTransform`.
- Produces:
  - `DrawnTransform`'s four factories;
  - `TransformDocumentTests`, with its private helpers `Save`, `Content(path)` and `Matrices(content)`, which later tasks add to. `Matrices` returns each `cm`'s six numbers.

- [ ] **Step 1: the failing tests.**
  - **`DrawnTransformTests`,** through `ElementCanvas.Draw` with a `FixedBlock` of 100 × 40 in 100 × 40:

    | Test | It checks |
    | --- | --- |
    | `ARotationTurnsAboutTheCentreOfItsBox` | `Rotate(90, …)`: the measurement is `Full`, 100 × 40. The calls are `Transform` (0, 1, −1, 0, 70, −30) at (0, 0), then the `Rectangle` (0, 0, 100, 40), then `EndTransform` |
    | `AMoveAndTheFlipsHaveTheirMatrices` | `Translate(5, -3, …)` is (1, 0, 0, 1, 5, −3). `FlipHorizontal` is (−1, 0, 0, 1, 100, 0), and `FlipVertical` is (1, 0, 0, −1, 0, 40) |
    | `ItsLayoutIsItsChilds` | `ElementContract.Check` over `Rotate(30, SplittingBlock …)`, at the sizes `PaddingTests` uses. A `Partial` is passed on with the child's size |
  - **`TransformDocumentTests`:**
    - **The page:** 600 × 800 with 50 pt margins, Noto Sans at 10 pt, deterministic, and no compression.
    - **The box:** a Column item `Width(100).Height(40)`, at (50, 50). Inside it comes the transform, then the element a test names, if any, then `Background(Color.FromHex("#CC0000")).Height(40)`. `Background` fills its space's width, and its content's height.

    | Test | It checks |
    | --- | --- |
    | `ARotationIsOneMatrixAboutTheBoxsCentre` | `Rotate(30)`: one matrix, `0.866 -0.5 0.5 0.866 -351.6025 147.8015`. The fill's path, from `Pdfium.Objects`, is (46.6987, 687.6795, 153.3013, 772.3205) |
    | `IdentitiesWriteNoMatrix` | `Rotate(0)`, `Rotate(360)` and `Translate(0, 0)` write no ` cm\n` |
    | `ALinkInARotationIsClickableWhereItIsDrawn` | `Rotate(30).Hyperlink("https://example.com/")` around the fill. Its `/Rect` is (46.6987, 687.6795, 153.3013, 772.3205), and its `QuadPoints` are 46.6987 737.6795 133.3013 687.6795 153.3013 722.3205 66.6987 772.3205 |
    | `ALinkAroundARotationCoversWhatIsDrawn` | `Hyperlink(…)` outside `Rotate(30)`: the same `/Rect`, and no `QuadPoints` |
    | `AHeadingInARotationIsBookmarkedAtItsTurnedTop` | `Rotate(30).Heading("Turned")`: the outline item's top is 772.3205 |
    | `ASectionInARotationIsPlacedAtItsTurnedTop` | `Rotate(30).Section("turned")`: the destination's top is 772.3205 |
    | `TheFlipsAndTheMoveDrawWhereTheyShould` | `FlipHorizontal`, `FlipVertical` and `Translate(10, 5)` of a `Width(20).Background(…).Height(40)` at the box's left: the fill's path is at x 130 to 150, then at x 50 to 70, then moved 10 right and 5 down |
    | `AHyperlinkSpanInRotatedTextIsClickableOnItsTurnedArea` (Review Focus 1) | `Rotate(30).Text(text => text.Span("link").Hyperlink("https://example.com/"))`: the annotation has eight `QuadPoints`, and its `/Rect` is their bounding box |
    | `ARotatedBlockThatSplitsTurnsEachPartAboutItsOwnBox` (Review Focus 2) | Column items `Height(100)`, then `Rotate(180)` around 60 items of `Height(20)`. Page 1's part is 600 tall at y 150, and its matrix is `-1 0 0 -1 600 700`. Page 2's part is 600 tall at y 50, and its matrix is `-1 0 0 -1 600 900` |
    | `TheArgumentsAreChecked` | `Rotate(double.NaN)` and `Rotate(double.PositiveInfinity)` throw with `degrees`. `Translate(double.NaN, 0)` throws with `x`, and `Translate(0, double.NegativeInfinity)` with `y`. `Translate(0, 1, (Unit)99)` throws with `unit`. `Translate(-5, 2, Unit.Millimetre)` is accepted |
  - **MN-01:** `Wrappers` gains `Rotate`, `Translate` and `FlipHorizontal`.

- [ ] **Step 2: run** `DrawnTransformTests`, `TransformDocumentTests` and `HiddenContentDocumentTests`. Expected: the build fails, because `DrawnTransform` and `Rotate` don't exist.

- [ ] **Step 3: build** `DrawnTransform` (ruling 7), its node, `Units.OffsetToPoints`, and the five methods, with their docs:
  - `Rotate`: "Turns the content clockwise by `degrees` about the centre of the space it is drawn in. Its layout is the content's, so it may draw over its neighbours. Links, sections and headings inside follow it."
  - `Translate`: "Moves the content right by `x` and down by `y` when it is drawn. Its layout is the content's."
  - `FlipHorizontal` and `FlipVertical`: "Mirrors the content left to right," or "top to bottom," "in the space it is drawn in."

  Then rewrite `PublicApi.txt`.

- [ ] **Step 4: run the three classes.** Expected: all pass. `OnlyChildTests` passes too.

- [ ] **Step 5: the suite and the gates,** as in Task 1. Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 6: commit** `#176 rotate, move and flip content as it is drawn`.

### Task 3: Quarter turns

**Files:**
- Create:
  - `src/Maviray.Pdf/Elements/QuarterTurn.cs` and `src/Maviray.Pdf/Fluent/Nodes/QuarterTurnNode.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/QuarterTurnTests.cs`.
- Modify:
  - `ContainerExtensions.cs`: `TurnLeft` and `TurnRight`;
  - `PublicApi.txt`;
  - `TransformDocumentTests.cs` and `HiddenContentDocumentTests.cs`.

**Interfaces:**
- Consumes: Task 1's canvas, and Task 2's document-test helpers.
- Produces: `QuarterTurn(bool left, Element child)`.

- [ ] **Step 1: the failing tests.**
  - **`QuarterTurnTests`:**

    | Test | It checks |
    | --- | --- |
    | `TheChildIsMeasuredWithTheSidesSwapped` | A `MeasureProbe` in 100 × 40 is measured in 40 × 100 |
    | `ItsSizeIsTheChildsTurned` | A `FixedBlock` of 30 × 80, drawn in 80 × 30. `TurnLeft`: `Full`, 80 × 30. The calls are `Transform` (0, −1, 1, 0, 0, 30), the `Rectangle` (0, 0, 30, 80), and `EndTransform`. `TurnRight`'s transform is (0, 1, −1, 0, 80, 0) |
    | `AnUnboundedWidthGivesTheChildAnUnboundedHeight` | A `MeasureProbe` in ∞ × 40 is measured in 40 × ∞ |
    | `AChildThatSplitsDoesntFit` | A `SplittingBlock` longer than the space gives `None`, with R1 as its reason |
    | `AChildThatNeverFitsNeedsItsTurnedSize` | A `FixedBlock` of 30 × 200 in 100 × 40 gives `None`, needing 200 × 30 |
  - **`TransformDocumentTests`:**

    | Test | It checks |
    | --- | --- |
    | `ATurnLeftIsAQuarterMatrix` | `TurnLeft().Text("Upward")` in a Column item: its matrix starts `0 1 -1 0 800`. `TurnRight`'s starts `0 -1 1 0` |
    | `ALinkInATurnIsStillARectangle` | `TurnLeft().Hyperlink(…).Width(60).Background(…).Height(20)`: no `QuadPoints`, and a `/Rect` 20 wide and 60 tall |
    | `ContentTooLargeForAnyTurnThrows` | `TurnLeft().Height(600)`: `LayoutException`, "Page 1 > Content > TurnLeft: it can never fit. The space is 500 × 700 pt." |
    | `ContentThatWouldSplitInATurnThrows` | `TurnLeft()` around a Column of 100 items of `Height(10)`: `LayoutException`, "Page 1 > Content > TurnLeft: " and R1 |
    | `ATurnedInlineElementTakesItsTurnedSize` (Review Focus 3) | Two texts. The first holds `Inline().TurnLeft().Width(30).Height(10)`, then the span `after`. The second holds `Inline().Rotate(90)` around the same content. poppler's box of the word `after` starts 20 pt further right in the second, within 0.5 |
  - **MN-01:** `Wrappers` gains `TurnLeft`.

- [ ] **Step 2: run** `QuarterTurnTests`, `TransformDocumentTests` and `HiddenContentDocumentTests`. Expected: the build fails, because `QuarterTurn` and `TurnLeft` don't exist.

- [ ] **Step 3: build** `QuarterTurn` (ruling 7), its node, and the two methods, with their docs: "Turns the content a quarter counter-clockwise, so its text reads upward," or "clockwise, so its text reads downward." Then: "It is laid out turned: the content gets the height as its width. It doesn't split, so content that doesn't fit in full moves to the next page." Rewrite `PublicApi.txt`.

- [ ] **Step 4: run the three classes.** Expected: all pass.

- [ ] **Step 5: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 6: commit** `#176 turn content a quarter, laid out turned`.

### Task 4: Scale and ShrinkToFit

**Files:**
- Create:
  - `src/Maviray.Pdf/Elements/ScaleElement.cs` and `ShrinkToFit.cs`;
  - `src/Maviray.Pdf/Fluent/Nodes/ScaleNode.cs` and `ShrinkToFitNode.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/ScaleElementTests.cs` and `ShrinkToFitTests.cs`.
- Modify:
  - `ContainerExtensions.cs`: both `Scale` methods, and `ShrinkToFit`;
  - `PublicApi.txt`;
  - `TransformDocumentTests.cs` and `HiddenContentDocumentTests.cs`.

**Interfaces:**
- Consumes: Task 1's canvas, and Task 2's document-test helpers.
- Produces: `ScaleElement(double x, double y, Element child)` and `ShrinkToFit(Element child)`.

- [ ] **Step 1: the failing tests.**
  - **`ScaleElementTests`,** in 100 × 40:

    | Test | It checks |
    | --- | --- |
    | `TheChildIsMeasuredInTheSpaceOverTheFactors` | With `Scale(2, 0.5)`, a `MeasureProbe` is measured in 50 × 80 |
    | `ItsSizeIsTheChildsTimesTheFactors` | A `FixedBlock` of 30 × 20 with `Scale(2, 0.5)`: `Full`, 60 × 10. The calls are `Transform` (2, 0, 0, 0.5, 0, 0), the `Rectangle` (0, 0, 30, 20), and `EndTransform` |
    | `ASizeNeverPassesTheSpace` | A `FixedBlock` of 100 / 3.0 × 40 / 3.0 with `Scale(3)`: exactly 100 × 40 |
    | `ASplittingChildSplitsScaled` | `ElementContract.Check` over a `SplittingBlock` with `Scale(0.5)`, and a `Partial` of the child's size times 0.5 |
  - **`ShrinkToFitTests`,** in 100 × 40:

    | Test | It checks |
    | --- | --- |
    | `AChildThatFitsIsDrawnAtFullSize` | A `FixedBlock` of 50 × 20: `Full`, 50 × 20, and the recorded transform is the identity |
    | `AChildTooLargeIsDrawnAtTheLargestScaleThatFits` | 200 × 50: s = 0.5. `Full`, 100 × 25, and the transform (0.5, 0, 0, 0.5, 0, 0) |
    | `TheScaleIsAMultipleOfA1024th` | 300 × 10: s = 341 / 1024. `Full`, 99.90234375 × 3.330078125 |
    | `NoScaleThatFitsIsNone` | 200,000 × 10: `None`, with R2 as its reason |
  - **`TransformDocumentTests`:**

    | Test | It checks |
    | --- | --- |
    | `AScaleIsOneMatrix` | `Scale(2, 0.5)` in a Column item at (50, 50): `2 0 0 0.5 -50 375` |
    | `AScaledTableSplitsAcrossPages` | `Scale(0.5)` around a one-column table of 100 cells of `Height(20)`, each with its number: page 1's text holds 1 to 70, and page 2's 71 to 100 |
    | `ScaleOneAndAShrinkThatFitsWriteNoMatrix` | `Scale(1)` and `ShrinkToFit()` around a `Height(10)`: no ` cm\n` |
    | `AShrinkNearThePageFootIsDrawnSmall` | Items `Height(650)`, then `ShrinkToFit().Width(100).Background(…).Height(100)`: one page, and the matrix starts `0.5 0 0 0.5` |
    | `AShrinkThatFitsNowhereOnThisPageMovesOn` | Items `Height(699.95)`, then the same shrink: two pages, and page 2 has no matrix |
    | `AShrinkThatNeverFitsThrows` | `ShrinkToFit()` around a Column of `Height(10)`, `PageBreak()` and `Height(10)`: `LayoutException`, "Page 1 > Content > ShrinkToFit: " and R2 |
    | `TheFactorsAreChecked` | `Scale(0)`, `Scale(-1)` and `Scale(double.NaN)` throw with `factor`. `Scale(1, 0)` throws with `y`, and `Scale(double.PositiveInfinity, 1)` with `x` |
  - **MN-01:** `Wrappers` gains `Scale` and `ShrinkToFit`.

- [ ] **Step 2: run** the four classes. Expected: the build fails, because the elements and methods don't exist.

- [ ] **Step 3: build** `ScaleElement` and `ShrinkToFit` (rulings 7, 8 and 12), their nodes, and the three methods, with their docs:
  - `Scale`: "Draws the content `x` times as wide and `y` times as tall. The content is laid out in the space divided by the factors, and still splits across pages."
  - `ShrinkToFit`: "Draws the content at the largest scale, at most 1, at which it fits in full in the space it is given. Near a page's foot it is drawn small, so give it a box of a known size. Content that fits at no scale moves to the next page."

  Rewrite `PublicApi.txt`.

- [ ] **Step 4: run the four classes.** Expected: all pass.

- [ ] **Step 5: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 6: commit** `#176 scale content, and shrink it to fit its space`.

### Task 5: AspectRatio

**Files:**
- Create:
  - `src/Maviray.Pdf/Elements/AspectRatio.cs` and `src/Maviray.Pdf/Fluent/Nodes/AspectRatioNode.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/AspectRatioTests.cs`.
- Modify:
  - `ContainerExtensions.cs`: `AspectRatio`;
  - `PublicApi.txt`;
  - `TransformDocumentTests.cs` and `HiddenContentDocumentTests.cs`.

**Interfaces:**
- Consumes: Task 2's document-test helpers.
- Produces: `AspectRatio(double ratio, Element child)`.

- [ ] **Step 1: the failing tests.**
  - **`AspectRatioTests`,** with `AspectRatio(2)`:

    | Test | It checks |
    | --- | --- |
    | `TheBoxTakesTheWidth` | A `SpaceProbe` in 100 × 400: `Full`, 100 × 50, and the probe is drawn in 100 × 50 |
    | `AnUnboundedWidthTakesTheHeight` | In ∞ × 40: 80 × 40 |
    | `BothUnboundedThrows` | In ∞ × ∞: `LayoutException`, "Page 1 > AspectRatio: " and R3 |
    | `AHeightThatIsntThereDoesntFit` | In 100 × 40: `None`, needing 100 × 50 |
    | `TheChildGetsTheBoxAsWidthAndHeightGiveIt` | A `FixedBlock` of 30 × 20: still 100 × 50. One of 120 × 10: `None`, passed on from the child |
  - **`TransformDocumentTests`:**

    | Test | It checks |
    | --- | --- |
    | `AnAspectBoxTakesTheColumnsWidth` | Items `AspectRatio(4)`, then `Width(10).Background(…).Height(10)`: the second item's fill starts 125 pt down, at y 625 in PDF space |
    | `AnAspectBoxInARowsAutoItemTakesItsHeight` | Auto items `Height(50).AspectRatio(2)`, then `Width(10).Background(…).Height(10)`: the second item's fill starts at x 150 |
    | `AnAspectBoxMovesToTheNextPage` | Items `Height(600)`, then `AspectRatio(2)`: it is on page 2 |
    | `AnAspectBoxTooTallForAnyPageThrows` | `AspectRatio(0.5)`: `LayoutException`, "Page 1 > Content > AspectRatio: it can never fit. The space is 500 × 700 pt, and it needs 500 × 1000 pt." |
    | `AnAspectBoxInATextLineNeedsAWidth` (TR-06's error, in a line) | `text.Inline().AspectRatio(2)`: `LayoutException`, "Page 1 > Content > Text > Inline 1 > AspectRatio: " and R3. `text.Inline().Width(20).AspectRatio(2)` saves |
    | `TheRatioIsChecked` | `AspectRatio(0)`, `(-1)`, `(double.NaN)` and `(double.PositiveInfinity)` throw with `ratio` |
  - **MN-01:** `Wrappers` gains `AspectRatio`.

- [ ] **Step 2: run** the three classes. Expected: the build fails, because `AspectRatio` doesn't exist.

- [ ] **Step 3: build** `AspectRatio` (rulings 7 and 9), its node, and the method, with its doc: "Gives the content a box `ratio` times as wide as it is tall: the width of the space, or in an unbounded width, such as a Row's auto item, the height. A box taller than the space moves to the next page." Rewrite `PublicApi.txt`.

- [ ] **Step 4: run the three classes.** Expected: all pass.

- [ ] **Step 5: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 6: commit** `#176 hold content to an aspect ratio`.

### Task 6: Links, places and bookmarks through nested transforms

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Fluent/TransformNavigationDocumentTests.cs`.
- Change source only through a ruling, if a test shows a fault.

**Interfaces:**
- Consumes: every element of Tasks 2 to 5.

- [ ] **Step 1: the tests.**
  - **The page:** as in `TransformDocumentTests`.
  - **`Nestings`,** a theory list of four:
    - `Rotate(30)`, then `Scale(2)`;
    - `Translate(10, 5)`, then `Rotate(45)`;
    - `TurnLeft()`, then `FlipHorizontal()`, then `Rotate(20)`;
    - `Scale(0.5, 2)`, then `TurnRight()`.

  | Test | It checks |
  | --- | --- |
  | `ALinkThroughNestedTransformsCoversItsDrawing` | Over `Nestings`, a `Hyperlink` around a `Width(40).Background(…).Height(20)` inside the nesting. The link's `/Rect` equals the fill's path box from `Pdfium.Objects`. When it has `QuadPoints`, their bounding box is the `/Rect` |
  | `ASectionAndAHeadingThroughNestedTransformsLeadToTheirTops` | Over `Nestings`, `Section("s").Heading("H")` around the same fill. The destination's top and the bookmark's top are the path box's top |
  | `ALinkInARotationInsideALinkKeepsItsQuad` (Review Focus 4) | `Hyperlink(outer)`, then `Width(100).Height(40).Rotate(30)`, then `Hyperlink(inner)` around the fill. The outer annotation comes first, with the rotated bounding box and no `QuadPoints`. The inner one has Task 2's `QuadPoints` |
  | `AContentsEntryLeadsToATurnedHeading` (Review Focus 5) | A contents page, a page break, then Task 2's box with `Rotate(30).Heading("Turned")`, with no section, at the top of page 2. The entry's link leads to page 2, with a `DestTop` of 772.3205, the bookmark's top |
  | `APageNumberOfASectionInATransformIsItsPage` | A section inside `Rotate(30)` on page 2, and a `PageNumberOf` span on page 1, which reads 2 |

- [ ] **Step 2: run** the class. Expected: all pass, because Tasks 1 to 5 built what they check. A failure is a fault in a canvas: find its cause, fix it with this test as the failing one, and record a ruling.

- [ ] **Step 3: show the tests catch faults.** Each mutant is restored, and its file touched, before the next:
  - `BoundsCanvas.Flush` passes the identity in place of a held transform. Expected: `ALinkInARotationInsideALinkKeepsItsQuad` fails.
  - `PlaceCanvas` ignores its stack. Expected: `AContentsEntryLeadsToATurnedHeading` fails.
  - `PdfCanvas` maps a heading's edge by its left end only. Expected: a case of `ASectionAndAHeadingThroughNestedTransformsLeadToTheirTops` fails.

- [ ] **Step 4: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 5: commit** `#176 test links, places and bookmarks through nested transforms`.

### Task 7: The records

**Files:**
- Create: `docs/releases/0.10.0/execution-logs/2026-12-15-issue-176-transformations.md`.
- Modify:
  - `docs/releases/0.10.0/README.md`;
  - `docs/releases/0.10.0/execution-logs/2026-12-15-issue-175-review-minors.md`.

- [ ] **Step 1: the log,** in the P3.17 log's form:
  - each task's red and green runs;
  - the mutants;
  - each ruling made while building;
  - the suite's count, and the gate comparison.
- [ ] **Step 2: carry #182's records.**
  - The P3.17 log's CI table gains run [49489661496](https://github.com/Maviray/pdf/actions/runs/49489661496), on `49f8d11`: Build passed, 3,439 of 3,439 and 555 of 555 without ICU, with the guard's invoice 1,225,816 bytes, report 141,841,368, table 322,535,136 and catalogue 617,851,472.
  - The index row for #175 becomes "Merged, 2026-12-15, in #182 as `255ff6f`", with the review's minors fixed in the same pull request.
  - The row for #176 becomes "In review", with links to this plan and its log.
- [ ] **Step 3: the full suite once more.** Expected: all pass. Then commit `#176 record the transformations`.
