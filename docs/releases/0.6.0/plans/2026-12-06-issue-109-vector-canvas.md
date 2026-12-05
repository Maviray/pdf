# P2.21 Vector canvas: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a `Canvas` element of a fixed size that draws lines, rectangles with rounded corners, ellipses, arcs and paths, filled and stroked, with dashes, caps, joins, opacity and clipping.

**Architecture:**
- **Recording builders.** `CanvasBuilder`, `PathBuilder` and `CanvasShape` record a drawing at the call, in the canvas's own unit, as an internal `VectorDrawing`: shapes and clips over paths made only of moves, lines, cubic curves and closes. Arcs, ellipses and rounded corners become curves at the call.
- **The `Canvas` element** has the drawing's size, never splits, and pages like an image. It hands the drawing to the internal canvas through one new method, `ICanvas.DrawVector`.
- **The PDF canvas** writes the drawing in its own `q` and `Q`:
  - a `cm` maps the canvas's unit and top-left origin to the page;
  - a clip keeps the drawing inside its box;
  - each shape is drawn in a `q`/`Q` of its own.

  The content stream builder gains the path, clip, dash, cap, join and `gs` operators. Each page lists the ExtGStates it used, and gets an RGB transparency group when it paints with opacity.

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler and veraPDF in the document tests.

**Spec:** [P2 Text, canvas and rendering checks](../specs/2026-12-05-p2-text-canvas-rendering-design.md), decisions VG-01 to VG-04, and GT-01. Work item [#109](https://github.com/Maviray/pdf/issues/109). Branch `feature/109-vector-canvas`, cut from `develop` at `6dadb0e`, the merge of P2.20 (#113).

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, no partial classes, tests first, only the fluent API public, XML docs on every public member, clean-room.
- **The public API grows by exactly** VG-01's names:
  - `ContainerExtensions.Canvas(this IContainer, double width, double height, Action<CanvasBuilder> draw)` and the overload with a `Unit unit` before `draw`, both returning nothing;
  - `CanvasBuilder` with `Width`, `Height`, `Line`, `Rectangle`, `Ellipse`, `Path` and `Clip`;
  - `PathBuilder` with `MoveTo`, `LineTo`, `CurveTo`, `Arc`, `Rectangle`, `Ellipse` and `Close`;
  - `CanvasShape` with `Fill`, `Stroke`, `Dash`, `Cap` and `Join`;
  - `enum LineCap { Butt, Round, Square }` and `enum LineJoin { Miter, Round, Bevel }`.

  `PublicApi.txt` lists them.
- **GT-01:** a document without a canvas is written as in 0.5.0, byte for byte. The log compares the seven gate files with the [0.5.0 index](../../0.5.0/README.md).
- **Each task ends with one commit,** subject `#109 <summary>`. The records are the last commit, and carry P2.20's late CI record.
- **Worktree names** have at most 4 characters.

## Rulings made while planning

1. **The internal model,** in `Maviray.Pdf.Drawing`, one type per file:
   - `PathCommand(PathCommandKind Kind, double X1, double Y1, double X2, double Y2, double X3, double Y3)`, where `PathCommandKind` is `MoveTo`, `LineTo`, `CurveTo` or `Close`;
   - `VectorPath(IReadOnlyList<PathCommand> Commands)`;
   - the abstract record `VectorItem`, with `VectorShape(VectorPath Path, RgbColor? Fill, double FillOpacity, RgbColor? Stroke, double StrokeWidth, double StrokeOpacity, IReadOnlyList<double> Dash, LineCap Cap, LineJoin Join)` and `VectorClip(VectorPath Path, IReadOnlyList<VectorItem> Items)`;
   - `VectorDrawing(double Width, double Height, double Scale, IReadOnlyList<VectorItem> Items)`. `Width` and `Height` are in the canvas's unit, and `Scale` is points per unit.
2. **Geometry (VG-02),** in canvas units, y downward:
   - `Rectangle(x, y, w, h)`: M(x, y), L(x+w, y), L(x+w, y+h), L(x, y+h), Z.
   - With a corner radius, r = min(radius, w ÷ 2, h ÷ 2). The path is clockwise from M(x+r, y). Each corner is one cubic curve with handle length k·r, where k = 0.5522847498 = 4/3·(√2 − 1). A radius of 0 gives the plain rectangle.
   - `Ellipse(x, y, w, h)`: M(x+w, y+h/2), then four quarter curves clockwise, through (x+w/2, y+h), (x, y+h/2), (x+w/2, y) and back to the start, with handle lengths k·w/2 and k·h/2, then Z.
   - `Arc(cx, cy, rx, ry, start, sweep)`:
     - angles are in degrees, and the point at θ is (cx + rx·cos θ, cy + ry·sin θ), so a positive sweep runs clockwise on the page;
     - the sweep is clamped to ±360;
     - it is split into n = ⌈|sweep| ÷ 90⌉ equal segments, each one curve with handle factor 4/3·tan(segment ÷ 4);
     - it starts with L to its first point when a current point exists, and M otherwise;
     - a sweep of 0 adds only that L or M.
3. **Builder state:**
   - **`PathBuilder`** tracks the current point. `LineTo`, `CurveTo` and `Close` before any `MoveTo` throw `InvalidOperationException`. `Close` leaves the subpath's start as the current point.
   - **`CanvasBuilder`** keeps its items in call order. `Clip` runs its callback at once, on a new `CanvasBuilder` of the same size and unit.
   - **After the outer callback,** every shape, clips' shapes included, must be filled or stroked. Otherwise the call throws `ArgumentException`: `Shape 2 of the canvas is neither filled nor stroked.` It counts from 1, in call order, depth first.
4. **`CanvasShape`:**
   - **`Fill`** sets the colour and opacity, and **`Stroke`** the colour, width and opacity. A second call replaces the first.
   - **`Dash`** copies its pattern, and an empty pattern is refused (VG-01). `Cap` and `Join` refuse undefined values with `ArgumentOutOfRangeException`.
   - The defaults are no fill, no stroke, no dash, `Butt` and `Miter`.
5. **New `ContentStreamBuilder` operators,** each checking finiteness as `Rectangle` does:
   - `MoveTo` (`m`), `LineTo` (`l`), `CurveTo` (`c`) and `ClosePath` (`h`), which keep the path open;
   - `ClipAndEndPath()` (`W n`);
   - `SetDash(ReadOnlySpan<double> pattern)` (`[…] 0 d`), `SetLineCap(LineCap)` (`J`) and `SetLineJoin(LineJoin)` (`j`);
   - `SetOpacity(double fill, double stroke)`, which writes `/GSn gs`.
     - It names each distinct (fill, stroke) pair of a page `GS1`, `GS2` and so on, in order of first use, and lists it in `ExtGStatesUsed`.
     - Each is a direct dictionary: `/Type /ExtGState`, with `/ca` when the fill opacity is below 1, and `/CA` when the stroke's is.
     - Setting 1 and 1 writes nothing.

   `DrewSoftMask` becomes `NeedsTransparencyGroup`, true after a soft mask or an opacity below 1. `PdfDocumentWriter` gives such a page its group (VG-03, IM-07), and lists the page's ExtGStates under `/ExtGState`.
6. **`ICanvas.DrawVector(VectorDrawing drawing, double x, double y)`** draws with the drawing's top-left corner at (x, y). `NullCanvas` ignores it, and `RecordingCanvas` records a `Vector` call with the drawing and its size in points. `PdfCanvas` writes:
   1. `q`, then `s 0 0 -s X Y cm`, where s is the scale and (X, Y) the box's top-left corner in PDF space;
   2. `0 0 W H re W n`, the box as a clip;
   3. each item in order:
      - **a shape:** `q`, its opacity, its fill colour, its stroke colour, width, dash, cap and join where they differ from the defaults, its path, then `f`, `S` or `B`, then `Q`;
      - **a clip:** `q`, its path, `W n`, its items, `Q`;
   4. `Q`.

   Because the `cm` scales, stroke widths and dash lengths are in the canvas's unit with no conversion (VG-02).
7. **The element:** `CanvasElement(VectorDrawing drawing)`, named `Canvas` in paths.
   - **`Measure`:** `Full` at its size, Width·Scale × Height·Scale, when both fit (`LayoutTolerance.Fits`). Otherwise `None`, with that size as the size needed, so L-04's error names it on an empty page (VG-04).
   - **`Draw`:** draws at (0, 0) of its space and returns true.
   - **`Reset`:** does nothing.
8. **Fluent:**
   - **`Canvas(width, height[, unit], draw)`** checks its arguments: a width or height that isn't positive and finite throws `ArgumentOutOfRangeException`, through `Units.ToPoints` for the unit overload, and a null `draw` throws `ArgumentNullException`.
   - **It runs `draw` once, at the call** (VG-04). It then sets a `CanvasNode` holding the finished `VectorDrawing`, which builds a `CanvasElement`.
   - **The checks of VG-01 run in the builders,** at each call, with the parameter's name.

## Review Focus

1. **A canvas wider than a Row cell or a table column:** it moves on, then throws `LayoutException` with its path on a page where nothing was drawn, and never loops (Task 3).
2. **Nested clips, and opacity inside a clip:**
   - every `q` has its `Q`;
   - a shape after a clip isn't clipped;
   - a shape after an opaque shape draws with full opacity (Task 2, Task 3).
3. **A page with both a canvas using opacity and a PNG with alpha:** one transparency group, and resources that list both (Task 3).
4. **Shapes with nothing to draw:**
   - a rectangle of width 0, an ellipse of size 0, an arc of sweep 0, a path of one `MoveTo`, a line filled but not stroked;
   - each is accepted, and the file passes `qpdf --check` (Task 1, Task 3).
5. **A canvas in a header, using opacity, over three pages:** each page lists its own `GS1`, and the bytes are the same from run to run (Task 3).

---

### Task 1: The drawing model and its builders

**Files:**
- Create:
  - `src/Maviray.Pdf/Drawing/PathCommand.cs`, `PathCommandKind.cs`, `VectorPath.cs`, `VectorItem.cs`, `VectorShape.cs`, `VectorClip.cs` and `VectorDrawing.cs`;
  - `src/Maviray.Pdf/Fluent/CanvasBuilder.cs`, `PathBuilder.cs`, `CanvasShape.cs`, `LineCap.cs` and `LineJoin.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/PathBuilderTests.cs` and `tests/Maviray.Pdf.Tests/Fluent/CanvasBuilderTests.cs`.
- Modify: `src/Maviray.Pdf/PublicApi.txt`

**Interfaces, produced:**
- rulings 1 to 4;
- `internal CanvasBuilder(double width, double height, double scale)`;
- `internal VectorDrawing CanvasBuilder.Finish()`, which runs ruling 3's check.

- [ ] **Step 1: the failing tests.** Commands are compared as (kind, points) to within 1e-9.
  - **In `PathBuilderTests`:**
    - `ARectangleIsAClosedSubpath`: (2, 3, 10, 5) gives M(2,3) L(12,3) L(12,8) L(2,8) Z.
    - `ARoundedRectangleCurvesEachCorner`: (0, 0, 20, 10, radius 2) starts M(2,0) L(18,0) C(19.1045695,0, 20,0.8954305, 20,2), and has four C and one Z.
    - `TheRadiusIsClampedByTheShorterSide`: (0, 0, 10, 4, radius 5) makes its corners of radius 2. Its first command is M(2,0).
    - `AnEllipseIsFourQuarterCurves`: (0, 0, 20, 10) gives M(20,5), then C to (10,10), (0,5), (10,0) and (20,5), then Z. The first curve's handles are (20,7.7614237) and (15.5228475,10).
    - `AnArcOfNinetyDegreesIsOneCurve`: (0, 0, 10, 10, 0, 90) gives M(10,0) C(10,5.5228475, 5.5228475,10, 0,10).
    - `ANegativeSweepRunsCounterClockwise`: (0, 0, 10, 10, 0, −90) ends at (0,−10).
    - `ASweepBeyondAFullTurnIsClamped`: a sweep of 450 gives four curves, ending at the start.
    - `AnArcAfterAPointStartsWithALine`: `MoveTo(0,0).Arc(…)` gives M then L to the arc's start.
    - `DrawingBeforeAMoveThrows`: `LineTo`, `CurveTo` and `Close` on a new builder each throw `InvalidOperationException`.
    - `TheChecksAtTheCall`: a coordinate that is NaN or infinite, and a negative radius, width or height, each throw `ArgumentOutOfRangeException`.
  - **In `CanvasBuilderTests`,** with a builder of 100 × 50 at scale 1:
    - `ShapesAreRecordedInCallOrder`, with each shape's fill, stroke, width, opacities, dash, cap and join;
    - `ACallRepeatedReplacesTheFirst`: `Fill` twice keeps the second colour;
    - `AClipHoldsItsShapes`, and a shape after the clip lies outside it;
    - `AShapeNeitherFilledNorStrokedThrows`: the second shape unpainted throws ruling 3's message with `Shape 2`;
    - `TheChecksAtTheCall`:
      - an opacity of −0.1 or 1.1, and a stroke width of 0, throw `ArgumentOutOfRangeException`;
      - a dash that is empty, all zeros, or holds −1 throws `ArgumentException`;
      - `Cap((LineCap)7)` throws `ArgumentOutOfRangeException`;
      - null callbacks throw `ArgumentNullException`;
    - `WidthAndHeightAreInTheCanvasUnit`.
  - **Expected:** a build failure on the new types.
- [ ] **Step 2: implement rulings 1 to 4.** Add the public types to `PublicApi.txt`: run with `MAVIRAY_PDF_WRITE_PUBLIC_API=true`, and review the diff.
- [ ] **Step 3: the tests pass,** and so does the whole suite.
- [ ] **Step 4: mutants,** each failing a test:
  - k of 0.55 in place of 0.5522847498;
  - the radius not clamped;
  - the sweep not clamped;
  - an arc after a point starting with M;
  - the unpainted check skipped inside clips.
- [ ] **Step 5:** commit `#109 record vector drawings`.

### Task 2: Paths, clips, dashes and opacity in the content stream

**Files:**
- Modify: `src/Maviray.Pdf/Writer/ContentStreamBuilder.cs` and `src/Maviray.Pdf/Writer/PdfDocumentWriter.cs`
- Test: `tests/Maviray.Pdf.Tests/Writer/ContentStreamBuilderTests.cs` and `tests/Maviray.Pdf.Tests/Writer/PdfDocumentWriterTests.cs`, adding to each

**Interfaces, produced:** ruling 5's operators, `ExtGStatesUsed` and `NeedsTransparencyGroup`.

- [ ] **Step 1: the failing tests.**
  - **Operators:** each writes its exact bytes:
    - `1 2 m`, `3 4 l`, `1 2 3 4 5 6 c`, `h`, `W n`;
    - `[3 2] 0 d`, `1 J`, `2 j`.
  - **Order:** `LineTo` with no open path throws `InvalidOperationException`, and so does `ClipAndEndPath()`. A path left open at `RestoreState` throws as now.
  - **Opacity:**
    - `SetOpacity(0.5, 1)` writes `/GS1 gs`. `SetOpacity(1, 0.25)` writes `/GS2 gs`, and `SetOpacity(0.5, 1)` again writes `/GS1 gs`.
    - `ExtGStatesUsed` holds GS1 with `/ca 0.5` and GS2 with `/CA 0.25`, in that order.
    - `SetOpacity(1, 1)` writes nothing and registers nothing.
    - `NeedsTransparencyGroup` is false before and true after.
  - **In `PdfDocumentWriterTests`:**
    - a page that set opacity has `/ExtGState << /GS1 << /Type /ExtGState /ca 0.5 >> >>` in its resources, and `/Group` with `/S /Transparency /CS /DeviceRGB`;
    - a second page restarts at GS1;
    - a page without opacity has neither, so GT-01's bytes hold.
  - **Expected:** a build failure, then failures on the bytes.
- [ ] **Step 2: implement ruling 5.**
- [ ] **Step 3: the tests pass,** and so does the whole suite, the soft mask tests of IM-07 among them.
- [ ] **Step 4: mutants,** each failing a test:
  - every opacity pair named anew;
  - `/CA` written for the fill;
  - the group not set after opacity;
  - `h` not keeping the path open.
- [ ] **Step 5:** commit `#109 write paths, clips, dashes and opacity`.

### Task 3: The `Canvas` element

**Files:**
- Create:
  - `src/Maviray.Pdf/Elements/CanvasElement.cs` and `src/Maviray.Pdf/Fluent/Nodes/CanvasNode.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/CanvasElementTests.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/CanvasDocumentTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Drawing/ICanvas.cs`, `NullCanvas.cs` and `PdfCanvas.cs`;
  - `src/Maviray.Pdf/Fluent/ContainerExtensions.cs` and `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Drawing/RecordingCanvas.cs` and `CanvasCall.cs`.

**Interfaces, consumed:**
- Task 1's `CanvasBuilder` and `VectorDrawing`;
- Task 2's operators.

- [ ] **Step 1: the failing tests.**
  - **In `CanvasElementTests`,** on pages of 595 × 842 with margins of 50:
    - `ItMeasuresItsSize`: a drawing of 100 × 50 at scale 2 is `Full` at 200 × 100.
    - `ATallCanvasMovesToTheNextPage`: under a 700 pt block, a 100 pt canvas draws on page 2.
    - `ACanvasThatCanNeverFitThrowsWithItsPath`:
      - a 900 pt tall canvas throws `LayoutException`, with its path ending `Canvas`;
      - so does a 600 pt wide one in a 300 pt Row cell, and it doesn't loop.
    - `ItDrawsAtTheTopLeftOfItsSpace`: under `AlignRight`, the `Vector` call is at x = 545 − width.
    - `ItSatisfiesTheElementContract`.
  - **In `CanvasDocumentTests`:** A4, a 200 × 100 canvas at the content's top left, 56.69 pt in, rendered by `Poppler.RenderPage` at 72 dpi. Each test passes `qpdf --check`.
    - **`FillsStrokesAndDashesDraw`:**
      - inside a red fill, the pixel is (255, 0, 0);
      - on a 4 pt black stroke dashed `[10, 10]`, a pixel in a dash is black, and one in a gap is white.
    - **`TheCanvasClipsToItsBox`:** a rectangle that crosses the box's right edge leaves white 5 pt beyond it.
    - **`OpacityBlends`:**
      - blue at 0.5 over red gives (128, 0, 128), to within 2 levels;
      - red at 0.5 over white gives (255, 128, 128), to within 2;
      - the shape after them draws with full opacity.
    - **`ClipsNest`:** a square clipped by a circle inside a clip by a smaller rectangle draws only in their intersection.
    - **`AMillimetreCanvas`:** `Canvas(60, 20, Unit.Millimetre, …)` fills 170.08 × 56.69 pt.
    - **`ShapesWithNothingToDrawAreAccepted`:** Review Focus 4's shapes.
    - **`APdfADocumentWithOpacityPassesVeraPdf`:** as PDF/A-2b, with a canvas using opacity and a PNG with alpha on one page. `VeraPdf.Check` passes, and the page has one `/Group`.
    - **`AHeaderCanvasWithOpacityListsItsStateOnEveryPage`:** over three pages, two runs give the same bytes.
  - **The checks at the call** through `Canvas(…)`: a width of 0, a NaN height and a null callback each throw.
  - **Expected:** a build failure on `Canvas`.
- [ ] **Step 2: implement rulings 6 to 8.**
  - XML docs on every new public member, with VG-01's checks.
  - `Canvas`'s summary names the fixed size, the clipping, the unit and the paging.
  - Add the overloads to `PublicApi.txt`.
- [ ] **Step 3: the tests pass, and so does the whole suite,** in Release with every validator required. Compute the SHA-256 of the seven gate files, and compare them with the 0.5.0 index (GT-01).
- [ ] **Step 4: mutants,** each failing a test:
  - no box clip;
  - the `cm` without the y flip;
  - a shape drawn without its own `q`/`Q`;
  - `Measure` ignoring the width;
  - `Scale` ignored.
- [ ] **Step 5:** commit `#109 add the Canvas element`.

### Task 4: Records

**Files:**
- Create: `docs/releases/0.6.0/execution-logs/<date>-issue-109-vector-canvas.md`
- Modify: `docs/releases/0.6.0/README.md` and `docs/releases/0.6.0/execution-logs/2026-12-05-issue-108-font-fallback.md`

- [ ] **P2.20's late CI record:** apply `scratchpad/p220-ci-record.patch`. It adds run 47578741528 to the P2.20 log and #113 to its index row.
- [ ] **The index:**
  - #108 merged, 2026-12-05, in [#113](https://github.com/Maviray/pdf/pull/113);
  - #109 in review, with its plan and log.
- [ ] **The log** records:
  - the commits, every ruling with its cost, and the mutants;
  - the gate hashes against the 0.5.0 index;
  - the review.
- [ ] **Commit** `#109 record P2.21`, with the plan. Open the pull request into `develop`, record its CI run in a commit, and push that commit before the merge.
