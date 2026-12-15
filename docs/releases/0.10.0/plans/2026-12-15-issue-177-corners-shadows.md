# P3.19 Corners and shadows: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** borders and backgrounds get rounded corners, which clip the content inside them, and any element can cast a soft shadow.

**Architecture:**
- **Rounded paths on the canvases.** `ICanvas` gains `FillPath`, `PushClip` and `PopClip`, and in Task 4 `DrawShadow`. A new internal `CornerRadii` holds a box's four corners, and `RoundedBox` turns a box and its radii into a path, or into the ring between two boxes.
- **`CornerRadius` works at build time.** Its node walks the chain of `Border` and `Background` nodes directly inside it, and builds each with a `Rounding`: the radius, the bands outside it, and whether it is the chain's last, which clips its child. A `CornerRadius` element stays in the tree, and clips its child itself when there is no chain.
- **`Shadow`** draws its shape before its child, through `DrawShadow`:
  - a blur of 0 is a vector fill;
  - a blur above 0 is an image of the shadow's colour, drawn through a greyscale soft mask, which `ShadowMask` computes in integers.

  The writer writes each mask once, by its pixels' digest.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler, PDFium and veraPDF for reading the documents back.

**Spec:** [P3 Transformations and layouts](../specs/2026-12-14-p3-transformations-layouts-design.md):
- NA-01's `CornerRadius` and `Shadow`, and DC-01 and DC-02;
- MN-01, for the new elements;
- RG-01.

Work item [#177](https://github.com/Maviray/pdf/issues/177). Branch `feature/177-corners-shadows`, cut from `develop` at `c1a0d32`, the merge of P3.18 in [#183](https://github.com/Maviray/pdf/pull/183). Worktree `scratchpad/w319`.

## Global Constraints

- **Nothing changes for a document without the new names** (RG-01). It is written byte for byte as on `c1a0d32`, with the same passes.
  - A `Border` or `Background` built without a `Rounding` draws as today, and only the new elements call the new canvas methods.
  - The twelve gate files keep 0.9.0's SHA-256 values. The list is `scratchpad/p090/expected.txt`.
  - The allocation guard keeps its ceilings.
- **The element protocol (L-03) doesn't change.** `Measure` has no side effects, and no element caches a measurement.
- **The same bytes on every platform:**
  - the writer rounds to four decimals;
  - a mask's pixels come from double additions, subtractions, multiplications and comparisons, which IEEE 754 rounds alike everywhere, and then from integers only. Nothing in it calls `Math.Exp`, `Math.Pow` or a trigonometric function.
- **The public API** gains exactly NA-01's four methods, on `ContainerExtensions`, each with XML docs:
  - `CornerRadius(radius)` and `CornerRadius(radius, unit)`;
  - `Shadow(color, blur, offsetX, offsetY, spread, opacity)`, and the same with `unit` after `blur`.

  `PublicApi.txt` is rewritten with `MAVIRAY_PDF_WRITE_PUBLIC_API=true`, and its diff holds only those lines.
- **Arguments** are checked at the call, with `ArgumentOutOfRangeException` and ruling 10's messages.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs as the surrounding code has them;
  - a test's source stays ASCII. Escapes are written by script, and the file is checked with `LC_ALL=C grep -c '[^ -~]'`;
  - clean-room. The box blur's sizes come from the W3C's Filter Effects text for `feGaussianBlur`.

  Each task ends with one commit, `#177 <summary>`, and the records are the last commit.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to `scratchpad/w319` and `LOGDIR` to `scratchpad/p319`. A class is picked with `--filter-class <full name>`. `scratchpad/p319/gate12.sh` compares the gate files.
- **The baseline** on `c1a0d32`, in Release, is expected to pass 3,528 of 3,528, as P3.18's last local run did on the same code, with all twelve gate files matching `expected.txt`. Task 1 runs it first.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.

## Rulings made while planning

1. **`CornerRadii`** is `internal readonly record struct CornerRadii((double X, double Y) TopLeft, (double X, double Y) TopRight, (double X, double Y) BottomRight, (double X, double Y) BottomLeft)`, in `src/Maviray.Pdf/Drawing/CornerRadii.cs`. Each corner has its horizontal radius X and its vertical radius Y.
   - `static CornerRadii Uniform(double radius)`, and `bool IsZero`, which is true when every radius is 0.
   - `CornerRadii FitTo(double width, double height)` is CSS's reduction. The factor f is the smallest of 1, the width over the top corners' X, the width over the bottom corners' X, the height over the left corners' Y, and the height over the right corners' Y. A sum of 0 is left out, and every radius is multiplied by f.
   - `CornerRadii Inset(double left, double top, double right, double bottom)`: each X less its side's band, the left band for the left corners and the right band for the right ones, and each Y less the top or bottom band, each at least 0.
   - **A corner whose X or Y is 0 is sharp.** Where it is drawn, both count as 0, as in CSS.
2. **`RoundedBox`,** a static class in `src/Maviray.Pdf/Drawing/RoundedBox.cs`. Coordinates are in points, y downward, and k is `PathBuilder.Kappa`, which becomes `internal`.
   - **`static VectorPath Path(double x, double y, double width, double height, CornerRadii radii)`** is one closed subpath, clockwise on the page, in `PathBuilder.Rectangle`'s order. With w and h for the width and height, and TL, TR, BR and BL for the corners:
     1. `MoveTo(x + TL.X, y)`, then `LineTo(x + w − TR.X, y)`.
     2. For a round TR: `CurveTo(x + w − TR.X + k·TR.X, y, x + w, y + TR.Y − k·TR.Y, x + w, y + TR.Y)`.
     3. `LineTo(x + w, y + h − BR.Y)`, then the BR curve to `(x + w − BR.X, y + h)`.
     4. `LineTo(x + BL.X, y + h)`, then the BL curve to `(x, y + h − BL.Y)`.
     5. `LineTo(x, y + TL.Y)`, then the TL curve to `(x + TL.X, y)`, and `Close`.

     Each curve's handles lie k·X and k·Y from its ends. A sharp corner adds no curve.
   - **`static VectorPath Ring(double x, double y, double width, double height, CornerRadii radii, double innerX, double innerY, double innerWidth, double innerHeight, CornerRadii innerRadii)`** is `Path`'s subpath, then the inner box's, through the same points in reverse order. So under the nonzero rule the inner box stays empty. An inner box of no width or no height adds nothing.
3. **The canvas protocol.** Each method's path is in points, from the current offset.
   - **`void FillPath(VectorPath path, RgbColor color)`** fills the path by the nonzero rule.
   - **`void PushClip(VectorPath path)`** clips what follows, until the matching `PopClip()`, to the path. Link areas, destinations and headings aren't clipped (DC-01).
   - **`void PopClip()`** undoes the last `PushClip`.
   - **`void DrawShadow(ShadowShape shape, RgbColor color, double opacity)`** comes in Task 4. `ShadowShape` is `internal readonly record struct ShadowShape(double X, double Y, double Width, double Height, double Radius, double Blur)`, in `src/Maviray.Pdf/Drawing/ShadowShape.cs`.
4. **The canvases:**
   - **`PdfCanvas`:**
     - **`FillPath`** writes the colour, then each point absolute, (`_x` + x, H − (`_y` + y)), with `m`, `l`, `c` and `h`, then `f`.
     - **`PushClip`** writes `q`, the path and `W n`, and `PopClip` writes `Q`.
     - **The clip count:** it counts its clips, and `EndPage` throws `InvalidOperationException("{n} clips are still pushed at the end of the page.")`. A pop with none throws `InvalidOperationException("No clip is pushed.")`.
   - **`BoundsCanvas`:**
     - `FillPath` counts the bounding box of the path's points, through the transforms, as `Add` counts a rectangle's corners;
     - the clips pass on, and leave the bounds alone;
     - `DrawShadow` passes on, and leaves them alone too. A shadow takes no space (DC-02), so a link around a shadowed card covers the card, not its blur.
   - **`PlaceCanvas` and `NullCanvas`** do nothing.
   - **The test `RecordingCanvas`** records:
     - a `Path` call at the offset, with its path and colour;
     - a `Clip` call at the offset, with its path, and an `EndClip` call;
     - a `Shadow` call at the offset, with its shape, colour and opacity.

     `CanvasCall` gains `VectorPath? Path = null`, `ShadowShape? Shadow = null` and `double Opacity = 1`. `VectorPath` compares its list by reference, so tests compare `Path.Commands` with `Assert.Equal` on the sequences.
5. **`Rounding`** is `internal sealed record Rounding(double Radius, double Left, double Top, double Right, double Bottom, bool Clips)`, in `src/Maviray.Pdf/Elements/Rounding.cs`.
   - **Its fields:** the radius; the widths of the chain's bands outside the element, on each side; and whether the element is the chain's last.
   - **`CornerRadii RadiiOf(double width, double height)`** is `CornerRadii.Uniform(Radius).FitTo(width + Left + Right, height + Top + Bottom).Inset(Left, Top, Right, Bottom)`. So the outermost box takes the radius, made smaller in proportion for its own size, and each box inside takes that less the bands outside it, as CSS's inner radii do (DC-01). In a chain that stretches, the box this rebuilds is the outermost one.
6. **`Background` and `Border`** gain a last constructor parameter, `Rounding? rounding = null`. Without one, each draws as today.
   - **`Background`:**
     - its radii are `RadiiOf(width, height)` of the box it fills today;
     - zero radii fill the rectangle as today, and others call `FillPath(RoundedBox.Path(…))`;
     - when `Clips`, its child is drawn between `PushClip` and `PopClip` of the same path.
   - **`Border`:**
     - its radii are `RadiiOf` of the box it frames today;
     - its inner box is (left, top, width − left − right, height − top − bottom), at least 0 wide and tall, with `radii.Inset(left, top, right, bottom)`;
     - when `Clips`, its child is drawn clipped to the inner box's path;
     - then zero radii fill the four bands as today, and others call `FillPath(RoundedBox.Ring(…))` from the box to its inner box. So a band of width 0 tapers to nothing at the corner (DC-01).
7. **`CornerRadius`:**
   - **The element** is `CornerRadius(double radius, bool clips, Element child)`, in `src/Maviray.Pdf/Elements/CornerRadius.cs`, and its name in a path is `CornerRadius`.
     - **`Measure`** is its child's, with `Full` made again as `Full(size, this)`.
     - **`Draw`:** when `clips`, it draws its child between `PushClip` and `PopClip` of `RoundedBox.Path(0, 0, W, H, CornerRadii.Uniform(radius).FitTo(W, H))`, where W × H is the box it is drawn in. Otherwise it draws only its child.
     - `OnlyChild`, `ShowsPageCount` and `Reset` are its child's.
   - **The node** is `CornerRadiusNode(double radius)`, with `double Radius` and a `Slot`.
     - **A radius of 0** builds only its slot, so it changes nothing and writes nothing (DC-01).
     - **Otherwise it walks the chain:** from `Slot.Child`, while the node is a `BorderNode` or a `BackgroundNode`, each in the slot of the one before.
     - **The content** is the last chain node's slot, built, or its own slot when the chain is empty.
     - **The chain is built from the inside out.** Each node's `Rounding` has as `Left`, `Top`, `Right` and `Bottom` the sums of the widths of the `BorderNode`s before it, and `Clips` is true for the last.
     - **The result** is `new CornerRadius(radius, clips: chain is empty, the built chain)`.
   - **The chain's nodes:** `BorderNode` and `BackgroundNode` gain `Element Build(Element child, Rounding? rounding)`, which their `Build(context)` calls with null, and `BorderNode` exposes its four widths.
8. **`Shadow`:**
   - **The element** is `Shadow(RgbColor color, double blur, double offsetX, double offsetY, double spread, double opacity, double radius, Element child)`, in `src/Maviray.Pdf/Elements/Shadow.cs`, and its name in a path is `Shadow`.
     - **`Measure`** is its child's, with `Full` made again.
     - **`OnlyChild`, `ShowsPageCount` and `Reset`** are its child's.
   - **`Draw`,** in W × H, the box it is drawn in on each page part:
     - **The radius:** r is `CornerRadii.Uniform(radius).FitTo(W, H).TopLeft.X` when `radius` is above 0, and 0 otherwise.
     - **The shape** is `ShadowShape(offsetX − spread, offsetY − spread, W + 2·spread, H + 2·spread, r > 0 ? Math.Max(0, r + spread) : 0, blur)`.
     - **It calls `DrawShadow(shape, color, opacity)`** when the shape is wider and taller than 0 and `opacity` is above 0. Then it draws its child.
     - **A sharp box stays sharp when spread,** as CSS keeps it, so "its radius growing alike" applies to a radius above 0 (DC-02).
   - **The node** is `ShadowNode(Color color, double blur, double offsetX, double offsetY, double spread, double opacity)`, with a `Slot`. Its radius is the `Radius` of the `CornerRadiusNode` reached from `Slot.Child` through any `ShadowNode`s, or 0. So two nested shadows, NA-01's way to cast two, are both rounded.
9. **`ShadowMask`** is `internal sealed record ShadowMask(double Width, double Height, double Radius, double Blur)`, in `src/Maviray.Pdf/Drawing/ShadowMask.cs`. It equals another by these four. Its constructor works out:
   - **The margin:** `Sigma` is `Blur / 2`, and `Margin`, in points, is `3 · Sigma`.
   - **The pixels per point:** `Density` is 4, halved while ⌈(Width + 2·Margin) · Density⌉ · ⌈(Height + 2·Margin) · Density⌉ is above 4,194,304 (2048 × 2048). Those two numbers are `PixelWidth` and `PixelHeight`.
     - Four pixels per point is 288 dpi. That is twice the approved renders' 144 dpi, and 1.3 screen pixels a pixel at 400% on a 96 dpi screen.
     - The cap keeps a large shadow's memory bounded: such a shadow gets fewer pixels per point, rather than failing.
   - **`static int BoxSize(double sigma)`** is ⌊sigma · 3·√(2π) / 4 + 0.5⌋, the W3C's rule, with 3·√(2π) / 4 written as the constant 1.8799712059732503.
   - **`byte[] Pixels()`** gives the rows, top first, `PixelWidth` bytes each:
     - **The shape** is at (Margin · Density, Margin · Density), Width · Density × Height · Density, with circular corners of Radius · Density.
     - **Coverage:** each pixel (i, j) has 4 × 4 samples, at (i + (2a + 1)/8, j + (2b + 1)/8) for a and b from 0 to 3. A sample counts when it is in the box and, in a corner's square, within the radius of the corner's centre: dx² + dy² ≤ r². The value is the count times 4,096, from 0 to 65,536, as an `int`.
     - **The blur:** three box blurs along the rows, then three along the columns, with d = `BoxSize(Sigma · Density)`:
       - for an odd d, three windows of d, centred;
       - for an even d, a window of d from i − d/2 to i + d/2 − 1, then one from i − d/2 + 1 to i + d/2, then one of d + 1 from i − d/2 to i + d/2;
       - for a d of 0 or 1, none.

       Each output is (sum + n/2) / n in integers, where n is the window's size, and pixels outside the mask count as 0.
     - **Each byte** is (v · 255 + 32,768) / 65,536.
10. **Messages and argument checks:**
    - **`radius` and `blur`** go through a new `Units.LengthToPoints(double value, Unit unit, string paramName)`: zero or more, finite, and in points at most 3.4028235E+38, with "A length must be zero or more, and at most 3.4028235E+38 points." The bound keeps every sum the shape and its mask make finite, as P3.18 bounded `Translate`'s offsets. Task 6 amends NA-01's argument line to match.
    - **`offsetX`, `offsetY` and `spread`** go through `Units.OffsetToPoints`, with its message.
    - **`opacity`** must be from 0 to 1, with "An opacity runs from 0 to 1.", as a canvas's shapes have it.
    - **A unit that isn't defined** throws as today.
11. **The overloads.** `Shadow(color, 6, 0, 2)` doesn't compile with NA-01's two overloads: a literal 0 also converts to `Unit`, so the call is ambiguous (CS0121, checked on .NET 10). The overload without a unit gets `[OverloadResolutionPriority(1)]`, so such a call takes the offsets, and `Unit` values still take the other. The signatures stay NA-01's.
12. **Writing a shadow:**
    - **`ContentStreamBuilder.DrawShadow(ShadowMask mask, RgbColor color)`** writes `Do` for `ImageResources.UseShadow(mask, color)`, lists it in `ImagesUsed`, and sets `NeedsTransparencyGroup`.
    - **`ImageResources.UseShadow(ShadowMask mask, RgbColor color)`:**
      - **A pair seen before:** (mask, color) gives its entry again, so equal shadows aren't computed again.
      - **The mask:** the pixels are computed, and the digest is the SHA-256 of `PixelWidth` and `PixelHeight`, four bytes each, big-endian, then the pixels, in lowercase hex. The mask XObject for that digest is written once: `/Subtype /Image`, its width and height, `/ColorSpace /DeviceGray` and `/BitsPerComponent 8`, with the pixels as its data.
      - **The image** for (digest, colour) is kept among the images as `shadow {digest} {rrggbb}`, so it takes the next `/Im` name. It has the mask's width and height, `/ColorSpace [/Indexed /DeviceRGB 0 <rrggbb>]`, `/BitsPerComponent 1` and `/SMask`, and its data is ⌈width / 8⌉ zero bytes a row.
      - **Neither has `/Interpolate`.** The file writer compresses both, as every stream.
      - **One image, not nine pieces.** A mask cut so its middle is a plain fill would meet its pieces at seams, which viewers can show as hairlines. The middle compresses to almost nothing anyway.
    - **`PdfCanvas.DrawShadow`:**
      - **A blur of 0:** `q`, `SetOpacity(opacity, 1)`, the colour, `RoundedBox.Path` of the shape with `Uniform(Radius)` written absolute, `f`, and `Q`.
      - **A blur above 0:** the image's box is the shape's, less `Margin` on the left and top, `PixelWidth / Density` × `PixelHeight / Density`. The canvas writes `q`, `SetOpacity(opacity, 1)`, one `cm` from the unit square onto that box in PDF space, `DrawShadow`, and `Q`.
      - **Transparency:** an opacity below 1 is an `/ExtGState` with `/ca`, so a page with a shadow gets its transparency group in RGB (VG-03). A sharp, opaque shadow is a plain fill, and its page gets no group, as nothing on it is transparent.
13. **MN-01:** each element's task adds its wrapper to `HiddenContentDocumentTests`' `Wrappers` and `Through`, and `OnlyChildTests` holds each override. The wrappers are `CornerRadius(4)` and `Shadow(Color.FromHex("#000000"), 2)`.
14. **Reading the files back:**
    - **Content:** documents are written with `CompressionLevel.NoCompression`, and their content and page dictionaries are read as Latin-1.
    - **Images:** `Poppler.ListImages` gives each image and soft mask's size, colour, bits and object number, and `Pdfium.Objects` gives the image and path boxes.
    - **Renders:** `Pdfium.RenderPage` and `Poppler.RenderPage` render at 144 dpi, so a point (x, y) on the page is pixel (2x, 2y). White is each channel at 250 or more, and a colour is each channel within 10 of its value. Every sampled point is at least 1.5 pt from an edge.
    - **Tolerances:** boxes and rects within 0.5 pt (RG-02).

## Review Focus

1. **A rounded box that splits across pages** is rounded at all four corners on every part, and clips its content on each (Task 2).
2. **Radii larger than the box** are made smaller on the outermost box first, and the inner radii follow from the smaller ones. A box of any size with a large radius becomes a pill (Task 2).
3. **A shadow inside a transform** turns with it, and a link around a shadowed card covers the card, not the blur (Task 4).
4. **A very large blur or spread** stays within the mask's cap of pixels, and the document saves (Tasks 3 and 4).
5. **One shadow on many pages** writes one mask and one image, however many cards and pages draw it (Task 4).

---

### Task 1: Rounded paths, fills and clips on every canvas

**Files:**
- Create:
  - `src/Maviray.Pdf/Drawing/CornerRadii.cs` and `RoundedBox.cs`;
  - `tests/Maviray.Pdf.Tests/Drawing/CornerRadiiTests.cs` and `RoundedBoxTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Drawing/ICanvas.cs`, `PdfCanvas.cs`, `BoundsCanvas.cs`, `PlaceCanvas.cs` and `NullCanvas.cs`;
  - `src/Maviray.Pdf/Fluent/PathBuilder.cs`: `Kappa` becomes `internal`;
  - `tests/Maviray.Pdf.Tests/Drawing/RecordingCanvas.cs`, `CanvasCall.cs`, `PdfCanvasTests.cs` and `BoundsCanvasTests.cs`.

**Interfaces:**
- Produces:
  - `CornerRadii`, `RoundedBox.Path` and `RoundedBox.Ring` (rulings 1 and 2);
  - `FillPath`, `PushClip` and `PopClip` on every canvas (rulings 3 and 4);
  - `CanvasCall.Path`.

- [ ] **Step 0: the baseline.** `t35.sh base -c Release`, then `gate12.sh`. Expected: 3,528 of 3,528, and twelve of twelve. Another count is ledgered as found, and becomes the count later tasks compare with.

- [ ] **Step 1: the failing tests.**
  - **`CornerRadiiTests`:**

    | Test | It checks |
    | --- | --- |
    | `UniformRadiiAreEqualAtEveryCorner` | `Uniform(8)` has (8, 8) at each corner and isn't zero. `Uniform(0).IsZero` |
    | `RadiiThatAddUpToMoreThanASideAreMadeSmallerInProportion` | `Uniform(30).FitTo(100, 40)` is `Uniform(20)`. `Uniform(10).FitTo(100, 40)` is unchanged. ((60, 20), (60, 20), (0, 0), (0, 0)) fitted to 100 × 40 is ((50, 16.6667), (50, 16.6667), (0, 0), (0, 0)), within 0.0001 |
    | `InnerRadiiAreTheOuterLessTheBandsOutsideThem` | `Uniform(8).Inset(2, 3, 10, 0)` is ((6, 5), (0, 5), (0, 8), (6, 8)) |
  - **`RoundedBoxTests`,** within 1e-9, where k · 8 is 4.418277998646349:

    | Test | It checks |
    | --- | --- |
    | `ARoundedBoxRunsClockwiseFromItsTopLeftCorner` | `Path(10, 20, 100, 40, Uniform(8))` is `MoveTo(18, 20)`, `LineTo(102, 20)`, `CurveTo(106.4183, 20, 110, 23.5817, 110, 28)`, `LineTo(110, 52)`, `CurveTo(110, 56.4183, 106.4183, 60, 102, 60)`, `LineTo(18, 60)`, `CurveTo(13.5817, 60, 10, 56.4183, 10, 52)`, `LineTo(10, 28)`, `CurveTo(10, 23.5817, 13.5817, 20, 18, 20)` and `Close`. The four-decimal values here stand for 102 + k · 8, 28 − k · 8, and so on |
    | `ASharpCornerIsAPoint` | `Path(0, 0, 100, 40, ((0, 5), (8, 8), (8, 8), (8, 8)))` starts with `MoveTo(0, 0)`, and ends with `LineTo(0, 0)` and `Close` |
    | `ARingsHoleRunsTheOtherWay` | `Ring(0, 0, 100, 40, Uniform(8), 2, 2, 96, 36, Uniform(6))` has two `MoveTo`s. The second is `MoveTo(8, 2)`, and the command after it is the curve that ends at (2, 8) |
    | `ARingWithAnEmptyHoleIsItsOutline` | `Ring` with an inner box 0 wide has `Path`'s commands |
  - **`PdfCanvasTests`,** on its 595 × 842 page, at offset (50, 50). These values were worked out by hand. If one disagrees with the code, check it against ruling 4 before changing the code.

    | Test | It checks |
    | --- | --- |
    | `AFilledPathIsWrittenAbsolute` | `FillPath(RoundedBox.Path(0, 0, 100, 40, Uniform(8)), new RgbColor(1, 0, 0))`: the content holds `1 0 0 rg\n58 792 m\n142 792 l\n146.4183 792 150 788.4183 150 784 c\n`, and the path ends `h\nf\n` |
    | `AClipIsSavedAndRestored` | `PushClip` of that path, `FillRectangle(0, 0, 100, 40, …)` and `PopClip`: in order, `q\n58 792 m\n`, then `h\nW n\n`, then `50 752 100 40 re\nf\n`, then `Q\n` |
    | `AClipStillPushedAtTheEndOfThePageThrows` | `InvalidOperationException`, "1 clips are still pushed at the end of the page." |
    | `PoppingNoClipThrows` | `InvalidOperationException`, "No clip is pushed." |
  - **`BoundsCanvasTests`,** over a `RecordingCanvas`:

    | Test | It checks |
    | --- | --- |
    | `APathCountsItsBoundingBox` | Offset (5, 5), then `FillPath(RoundedBox.Path(0, 0, 100, 40, Uniform(8)), …)`: `Box` is (5, 5, 100, 40), and the recorder has a `Path` call at (5, 5) |
    | `AClipPassesOnAndLeavesTheBoundsAlone` | `PushClip(RoundedBox.Path(0, 0, 10, 10, Uniform(2)))`, `FillRectangle(0, 0, 100, 40, …)`, `PopClip`: `Box` is (0, 0, 100, 40), and the recorder has `Clip`, `Rectangle` and `EndClip` |

- [ ] **Step 2: run** the four classes. Expected: the build fails, because `CornerRadii` and `FillPath` don't exist.

- [ ] **Step 3: build** rulings 1 to 4, without `DrawShadow`.

- [ ] **Step 4: run the four classes.** Expected: all pass.

- [ ] **Step 5: the suite and the gates.** `t35.sh task1 -c Release`, then `gate12.sh`. Expected: every test passes, and twelve of twelve gate files match (RG-01).

- [ ] **Step 6: commit** `#177 fill rounded paths and clip to them on every canvas`.

### Task 2: CornerRadius

**Files:**
- Create:
  - `src/Maviray.Pdf/Elements/Rounding.cs` and `CornerRadius.cs`, and `src/Maviray.Pdf/Fluent/Nodes/CornerRadiusNode.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/RoundingTests.cs` and `CornerRadiusTests.cs`, and `tests/Maviray.Pdf.Tests/Fluent/CornerRadiusDocumentTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Elements/Background.cs` and `Border.cs`;
  - `src/Maviray.Pdf/Fluent/Nodes/BackgroundNode.cs`, `BorderNode.cs` and `Units.cs`;
  - `src/Maviray.Pdf/Fluent/ContainerExtensions.cs`: both `CornerRadius` methods;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Fluent/HiddenContentDocumentTests.cs`.

**Interfaces:**
- Consumes: Task 1's `CornerRadii`, `RoundedBox` and the canvas's paths and clips.
- Produces:
  - `Rounding`, and the `rounding` parameters of `Background` and `Border`;
  - `CornerRadius(double radius, bool clips, Element child)`, and `CornerRadiusNode.Radius`, which Task 4 reads;
  - `Units.LengthToPoints`.

- [ ] **Step 1: the failing tests.**
  - **`RoundingTests`:**

    | Test | It checks |
    | --- | --- |
    | `TheOutermostBoxTakesTheRadius` | `Rounding(8, 0, 0, 0, 0, false).RadiiOf(100, 40)` is `Uniform(8)` |
    | `AnInnerBoxTakesTheRadiusLessTheBandsOutsideIt` | `Rounding(8, 3, 3, 3, 3, true).RadiiOf(94, 34)` is `Uniform(5)`. `Rounding(8, 10, 10, 10, 10, true).RadiiOf(80, 20)` is zero |
    | `RadiiAreMadeSmallerOnTheOutermostBoxFirst` (Review Focus 2) | `Rounding(30, 20, 0, 0, 0, false).RadiiOf(80, 40)`: the outermost box is 100 × 40, so the radius is 20, and the radii are ((0, 20), (20, 20), (20, 20), (0, 20)) |
  - **`CornerRadiusTests`,** through `ElementCanvas.Draw` in 100 × 40. The child is a blue `FixedBlock` the size of the space it gets: 100 × 40, or inside a border, that less the bands:

    | Test | It checks |
    | --- | --- |
    | `ARoundedBackgroundFillsItsRoundedBox` | A red `Background` with `Rounding(8, 0, 0, 0, 0, false)`: a `Path` call at (0, 0) with `RoundedBox.Path(0, 0, 100, 40, Uniform(8))`'s commands, in red, then the block's `Rectangle` |
    | `TheChainsLastElementClipsItsChild` | The same with `Clips`: `Path`, then `Clip` with the same commands, the `Rectangle`, and `EndClip` |
    | `ARoundedBorderFillsTheRingBetweenItsOutlineAndItsChilds` | A `Border` of 2 on every side with `Rounding(8, 0, 0, 0, 0, false)`: the block's `Rectangle`, then a `Path` with `Ring(0, 0, 100, 40, Uniform(8), 2, 2, 96, 36, Uniform(6))`'s commands |
    | `ABandOfNoWidthTapers` | A `Border` of 4 on the left only, same rounding: the ring's inner box is (4, 0, 96, 40), with radii ((4, 8), (8, 8), (8, 8), (4, 8)) |
    | `ZeroRadiiDrawAsToday` | In 80 × 20, a `Background` with `Rounding(8, 10, 10, 10, 10, false)` makes a `Rectangle` call and no `Path`. A `Border` of 10 with the same rounding draws its four bands as `Rectangle` calls, after its child's |
    | `WithNoChainItClipsItsChildToItsRoundedBox` | `CornerRadius(8, clips: true, block)`: `Full`, 100 × 40, named `CornerRadius`. The calls are `Clip` with `RoundedBox.Path(0, 0, 100, 40, Uniform(8))`'s commands, the `Rectangle`, and `EndClip`. With `clips: false`, only the `Rectangle` |
    | `ItsLayoutIsItsChilds` | `ElementContract.Check` over `CornerRadius(8, true, …)`, as `DrawnTransformTests` checks `Rotate` |
  - **`CornerRadiusDocumentTests`:**
    - **The page:** 600 × 800 with 50 pt margins, and no compression.
    - **The card:** a Column item `Width(200).Height(100)`, at (50, 50), unless a test says otherwise.
    - **The colours:** Red is `#CC0000` and Blue `#0000CC`.
    - **Pixels:** the samples are checked in PDFium's render and poppler's, as ruling 14 says.

    | Test | It checks |
    | --- | --- |
    | `ARoundedBackgroundLeavesItsCornersEmpty` | `CornerRadius(20).Background(Red)`: (51, 51) is white; (150, 52) and (150, 100) are red |
    | `ARadiusOf0WritesNothing` | `CornerRadius(0).Background(Red)` writes the bytes of `Background(Red)` |
    | `ARoundedBorderFollowsItsChildsCorner` | `CornerRadius(20).Border(10, Blue).Background(Red)`: (52, 52) is white; (61, 61) and (55, 100) are blue; (68, 68) is red |
    | `ABandOfNoWidthTapersAtTheCorner` | `CornerRadius(20).BorderLeft(10, Blue).Background(Red)`: (55, 100) and (60, 55) are blue; (100, 52) is red |
    | `TheChainsEndClipsItsContent` | `CornerRadius(20).Background(Color.White).Padding(0).Background(Red)`: (51, 51) is white; (150, 100) is red |
    | `WithNoChainTheContentIsClipped` | `CornerRadius(20).Padding(0).Background(Red)`: (51, 51) is white; (150, 100) is red |
    | `ALinkInAClippedCornerStaysClickable` | `CornerRadius(20).Background(Color.White).Hyperlink("https://example.com/").Background(Red)`: the link's `/Rect` is (50, 650, 250, 750) |
    | `ARoundedBoxThatSplitsIsRoundedOnEveryPart` (Review Focus 1) | A Column item `CornerRadius(20).Background(Red)` around 40 items of `Height(20)`. Page 1: (51, 51) and (51, 749) are white, and (100, 700) is red. Page 2: (51, 51) and (51, 149) are white, and (100, 100) is red |
    | `RadiiLargerThanTheBoxMakeAPill` (Review Focus 2) | A Column item `Width(200).Height(40).CornerRadius(1000).Border(4, Blue).Background(Red)`: (52, 52) is white, (52, 70) is blue, and (56, 70) is red |
    | `TheRadiusIsChecked` | `CornerRadius(-1)`, `(double.NaN)`, `(double.PositiveInfinity)` and `(3.5E+38)` throw with `radius`. `CornerRadius(8, (Unit)99)` throws with `unit`. `CornerRadius(2, Unit.Millimetre)` is accepted |
  - **MN-01:** `Wrappers` gains `CornerRadius`.

- [ ] **Step 2: run** `RoundingTests`, `CornerRadiusTests`, `CornerRadiusDocumentTests` and `HiddenContentDocumentTests`. Expected: the build fails, because `Rounding` and `CornerRadius` don't exist.

- [ ] **Step 3: build** rulings 5 to 7, and 10's `LengthToPoints`, with the methods' doc: "Rounds the corners of the borders and backgrounds directly inside by `radius` points, and of a shadow directly around. The content inside them is clipped to the rounded box, and without a border or background, to its own box, rounded. A radius larger than the box is made smaller in proportion. A radius of 0 changes nothing." Rewrite `PublicApi.txt`.

- [ ] **Step 4: run the four classes.** Expected: all pass. `OnlyChildTests` passes too.

- [ ] **Step 5: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 6: commit** `#177 round borders and backgrounds, and clip their content`.

### Task 3: The shadow's mask

**Files:**
- Create: `src/Maviray.Pdf/Drawing/ShadowMask.cs` and `tests/Maviray.Pdf.Tests/Drawing/ShadowMaskTests.cs`.

**Interfaces:**
- Produces: `ShadowMask(double Width, double Height, double Radius, double Blur)`, with `Sigma`, `Margin`, `Density`, `PixelWidth`, `PixelHeight`, `static BoxSize` and `Pixels()` (ruling 9).

- [ ] **Step 1: the failing tests.** `ShadowMaskTests`:

  | Test | It checks |
  | --- | --- |
  | `TheMaskCoversThreeStandardDeviationsAroundTheShape` | `(100, 40, 0, 6)`: `Density` 4, `Margin` 9, and 472 × 232 pixels |
  | `TheBoxesFollowTheW3CRule` | `BoxSize(12)` is 23, `BoxSize(2)` is 4, and `BoxSize(0.2)` is 0 |
  | `ItsMiddleIsFullAndItsRimEmpty` | `(100, 40, 0, 6).Pixels()` has 472 · 232 bytes. Pixel (236, 116) is 255, and the first row and the first column are 0 |
  | `AStraightEdgeFallsAsAGaussian` | `(200, 200, 0, 6)`: along the middle row, each pixel i from 0 to 80 is within 0.03 of Φ((i + 0.5 − 36) / 12), as a fraction of 255. The test computes Φ with Abramowitz and Stegun's 7.1.26 approximation of erf |
  | `ARoundedShapeIsRoundedBeforeItIsBlurred` | `(100, 60, 20, 0.5)` and `(100, 60, 0, 0.5)`, whose margin is 3 pixels: pixel (3, 3) is 0 in the rounded mask and above 50 in the sharp one |
  | `ATinyBlurKeepsTheEdgesCoverage` | `(10, 10, 0, 0.1)` is 42 pixels wide, with no box blur, and pixel (0, 20) is 128 |
  | `ALargeMaskHasFewerPixelsPerPoint` (Review Focus 4) | `(2000, 2000, 0, 10)`: `Density` 1, and 2030 × 2030 pixels. `(100, 40, 0, 1E+06)`: `Density` 0.00048828125, 1465 × 1465 pixels, and `Pixels()` gives that many bytes |

- [ ] **Step 2: run** the class. Expected: the build fails, because `ShadowMask` doesn't exist.

- [ ] **Step 3: build** ruling 9.

- [ ] **Step 4: run the class.** Expected: all pass.

- [ ] **Step 5: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 6: commit** `#177 compute a shadow's blurred mask in integers`.

### Task 4: Shadows

**Files:**
- Create:
  - `src/Maviray.Pdf/Drawing/ShadowShape.cs`, `src/Maviray.Pdf/Elements/Shadow.cs` and `src/Maviray.Pdf/Fluent/Nodes/ShadowNode.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/ShadowTests.cs` and `tests/Maviray.Pdf.Tests/Fluent/ShadowDocumentTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Drawing/ICanvas.cs`, `PdfCanvas.cs`, `BoundsCanvas.cs`, `PlaceCanvas.cs` and `NullCanvas.cs`, for `DrawShadow`;
  - `src/Maviray.Pdf/Writer/ContentStreamBuilder.cs` and `ImageResources.cs`;
  - `ContainerExtensions.cs`: both `Shadow` methods;
  - `PublicApi.txt`;
  - `RecordingCanvas.cs`, `CanvasCall.cs`, `PdfCanvasTests.cs`, `BoundsCanvasTests.cs` and `HiddenContentDocumentTests.cs`.

**Interfaces:**
- Consumes:
  - Task 1's `RoundedBox` and `CornerRadii`;
  - Task 2's `CornerRadiusNode.Radius` and `Units.LengthToPoints`;
  - Task 3's `ShadowMask`.
- Produces: `DrawShadow` on every canvas, `ShadowShape`, `Shadow`, and `ImageResources.UseShadow`.

- [ ] **Step 1: the failing tests.**
  - **`ShadowTests`,** through `ElementCanvas.Draw` in 100 × 40, with the blue block as the child. The arguments are in the element's order: colour, blur, offsets, spread, opacity, radius.

    | Test | It checks |
    | --- | --- |
    | `AShadowIsDrawnUnderItsChild` | `Shadow(black, 6, 2, 3, 0, 0.5, 0, block)`: `Full`, 100 × 40, named `Shadow`. The calls are `Shadow` at (0, 0) with `ShadowShape(2, 3, 100, 40, 0, 6)`, black, at 0.5, then the `Rectangle` |
    | `SpreadGrowsTheShapeAndItsRadius` | Spread 4 and radius 8: (−4, −4, 108, 48, 12). Spread 2 and radius 30, which the box makes 20: (−2, −2, 104, 44, 22) |
    | `ASharpShapeStaysSharpWhenSpread` | Spread 5 and radius 0: the radius is 0 |
    | `AShapeShrunkToNothingIsntDrawn` | Spread −20: no `Shadow` call. Spread −2 and radius 1: the radius is 0 |
    | `NoOpacityDrawsNothing` | Opacity 0: no `Shadow` call |
    | `ItsLayoutIsItsChilds` | `ElementContract.Check` over a `Shadow` |
  - **`PdfCanvasTests`,** at offset (50, 50), on the 842 pt page. Hand-worked, as in Task 1:

    | Test | It checks |
    | --- | --- |
    | `ASharpShadowIsAFillAtItsOpacity` | `DrawShadow(new(5, 5, 100, 40, 0, 0), black, 0.5)`: `q\n/GS1 gs\n0 0 0 rg\n55 787 m\n155 787 l\n155 747 l\n55 747 l\n55 787 l\nh\nf\nQ\n` |
    | `ABlurredShadowIsAMaskedImage` | `DrawShadow(new(0, 2, 100, 40, 0, 6), black, 0.3)`: `q\n/GS1 gs\n118 0 0 58 41 741 cm\n/Im1 Do\nQ\n`, and the page needs a transparency group |
  - **`BoundsCanvasTests`:** `AShadowPassesOnAndTakesNoSpace`. `DrawShadow(new(−10, −10, 120, 60, 0, 6), …)`, then `FillRectangle(0, 0, 100, 40, …)`: `Box` is (0, 0, 100, 40), and the recorder has the `Shadow` call.
  - **`ShadowDocumentTests`:**
    - **The page:** as in `CornerRadiusDocumentTests`.
    - **The card:** a Column item `Width(100).Height(40)` at (50, 50), with the shadow, then `Background(Red).Height(40)`, unless a test says otherwise.

    | Test | It checks |
    | --- | --- |
    | `ASharpShadowIsAVectorFillUnderTheCard` | `Shadow(Black, 0, 5, 5, opacity: 0.5)`: the content holds `55 745 m\n155 745 l\n155 705 l\n55 705 l\n55 745 l\nh\nf\n` before the card's `50 710 100 40 re`. The page has `/Group`, and `ListImages` is empty |
    | `ABlurredShadowIsAnImageThroughAGreyscaleMask` | `Shadow(Black, 6, offsetY: 2, opacity: 0.3)`: `ListImages` has an `image` of 472 × 232, `index`, 1 bit, and an `smask` of 472 × 232, `gray`, 8 bits. PDFium's image object is (41, 699, 159, 757). The page has `/Group`, and an `/ExtGState` with `/ca 0.3` |
    | `AShadowFollowsItsCornerRadiusAndSpread` | A card of 200 × 100. `Shadow(Black, 0, 10, 10).CornerRadius(20).Background(Red)`: the shadow's path starts `80 740 m`. With `spread: 5`, it starts `80 745 m` |
    | `AShadowFindsTheCornerRadiusThroughAnotherShadow` | A card of 200 × 100, `Shadow(Black, 0, 10, 10).Shadow(Blue, 0, -10, -10).CornerRadius(20).Background(Red)`: the paths start `80 740 m` and `60 760 m` |
    | `ALiteralZeroOffsetIsAnOffset` (ruling 11) | `Shadow(Black, 0, 0, 2)` compiles, and its path starts `50 748 m` |
    | `EqualShadowsShareOneMask` (Review Focus 5) | Twenty pages, each with three cards of `Shadow(Black, 6, offsetY: 2)` and one of `Shadow(Blue, 6, offsetY: 2)`. `ListImages` gives 80 `smask` rows, all of one object, and 80 `image` rows of two objects |
    | `AShadowInARotationTurnsWithIt` (Review Focus 3) | `Rotate(30).Shadow(Black, 6, offsetY: 2)`: PDFium's image object is (33.4045, 673.6532, 164.5955, 782.8827), the image's box turned 30 degrees about the card's centre |
    | `ALinkAroundAShadowedCardCoversTheCard` (Review Focus 3) | `Hyperlink("https://example.com/").Shadow(Black, 6, offsetY: 2)`: the link's `/Rect` is (50, 710, 150, 750) |
    | `AVeryLargeShadowSaves` (Review Focus 4) | `Shadow(Black, 3000, spread: 5000)`: the document saves, and its `smask` is at most 2048 on a side and at most 4,194,304 pixels |
    | `TheArgumentsAreChecked` | `blur` of −1, NaN or 3.5E+38 throws with `blur`. `offsetX` of ∞ throws with `offsetX`, `offsetY` of NaN with `offsetY`, and `spread` of −∞ with `spread`. `opacity` of −0.1, 1.1 or NaN throws with `opacity`, and `(Unit)99` with `unit`. `Shadow(Black, 2, Unit.Millimetre, 1, 1, 0.5, 0.5)` is accepted |
  - **MN-01:** `Wrappers` gains `Shadow`.

- [ ] **Step 2: run** the five classes. Expected: the build fails, because `Shadow` and `DrawShadow` don't exist.

- [ ] **Step 3: build** rulings 3, 4, 8, 10, 11 and 12 for shadows, with the methods' doc: "Casts a shadow of `color` under the content: its box, rounded as a `CornerRadius` directly inside rounds it, moved right by `offsetX` and down by `offsetY`, and grown by `spread` on every side. `blur` is CSS's: the edge is blurred with a standard deviation of half of it, and 0 gives a sharp edge. The shadow takes no space, and may reach past the box." Rewrite `PublicApi.txt`.

- [ ] **Step 4: run the five classes.** Expected: all pass.

- [ ] **Step 5: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 6: commit** `#177 cast soft shadows through a greyscale mask`.

### Task 5: Cards in PDF/A, in both renderers, with the same bytes

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Fluent/CardsDocumentTests.cs`.
- Change source only through a ruling, if a test shows a fault.

**Interfaces:**
- Consumes: everything of Tasks 1 to 4.

- [ ] **Step 1: the tests.** The cards document is PDF/A-2b, on A5 with 30 pt margins, deterministic and compressed as by default. Its content is a Column with a spacing of 30 pt. Grey is `#D0D0D0` and Pale `#E8F0FE`, besides Task 2's colours. Its items:
  1. a card `Height(60).Shadow(Black, 6, offsetY: 4, opacity: 0.5).CornerRadius(8).Background(Color.White)`;
  2. a card `CornerRadius(12).BorderLeft(6, Blue).Border(1, Grey).Background(Pale).Padding(10)` with text;
  3. a photo clipped by `CornerRadius(16)`: `TestImages.Bytes("rgb.jpg")`;
  4. shadows of blur 0 with offsets, of blur 4 with `spread: 3` at 0.5, and of blur 3 with `spread: -2`;
  5. a rounded, shadowed card that runs over the page break.

  | Test | It checks |
  | --- | --- |
  | `TheCardsPassPdfA2b` | veraPDF passes it for PDF/A-2b, qpdf's check passes, and it raises no diagnostics |
  | `TheShadowsRenderSoftInBothRenderers` | In PDFium's render and poppler's, at 144 dpi, around the first card's bottom edge, at the middle: 2 pt below the card the pixel is grey, each channel from 130 to 190; 16 pt below, it is white; and the card's middle is white, so the shadow is under it |
  | `TheCardsHaveTheSameBytesEverywhere` | The SHA-256, pinned after `DevelopmentBuild.SkipUnless()`. Its value is recorded from the first run on Windows, and CI's run on Linux checks it |

- [ ] **Step 2: run** the class. Expected: the hash test fails on its placeholder, and the rest pass. Pin the hash, and run again. Expected: all pass. Any other failure is a fault: find its cause, fix it with this test as the failing one, and record a ruling.

- [ ] **Step 3: show the tests catch faults.** Each mutant is restored by a reverse edit, and its file touched, before the next:
  - `Rounding.RadiiOf` fits the radius to its own box, not the outermost. Expected: `RadiiAreMadeSmallerOnTheOutermostBoxFirst` fails.
  - `ImageResources.UseShadow` writes a mask for each (mask, colour). Expected: `EqualShadowsShareOneMask` fails.
  - `BoundsCanvas.DrawShadow` counts the shape. Expected: `ALinkAroundAShadowedCardCoversTheCard` fails.
  - `Shadow` draws its shape after its child. Expected: `TheShadowsRenderSoftInBothRenderers` fails on the card's middle.
  - `Border` fills its four bands when rounded. Expected: `ARoundedBorderFollowsItsChildsCorner` fails.

- [ ] **Step 4: the suite and the gates.** Expected: all pass, and twelve of twelve gate files match.

- [ ] **Step 5: commit** `#177 check rounded and shadowed cards in PDF/A, renders and bytes`.

### Task 6: The records

**Files:**
- Create: `docs/releases/0.10.0/execution-logs/<date>-issue-177-corners-shadows.md`, dated the day the work is done.
- Modify:
  - `docs/releases/0.10.0/README.md`;
  - `docs/releases/0.10.0/execution-logs/2026-12-15-issue-176-transformations.md`;
  - `docs/releases/0.10.0/specs/2026-12-14-p3-transformations-layouts-design.md`: NA-01's argument line.

- [ ] **Step 1: the log,** in the P3.18 log's form:
  - each task's red and green runs;
  - the mutants;
  - each ruling made while building;
  - the cards document's masks: each one's size in pixels, and in bytes compressed, as the spec's risks ask;
  - the suite's count, and the gate comparison.
- [ ] **Step 2: carry #183's records.**
  - The P3.18 log's CI table gains run [49512187668](https://github.com/Maviray/pdf/actions/runs/49512187668), on `55560c7`: Build passed, 3,554 of 3,554 and 555 of 555 without ICU, with the guard's invoice 1,225,824 bytes, report 141,817,544, table 322,538,896 and catalogue 617,827,720.
  - The index row for #176 becomes "Merged, 2026-12-15, in #183 as `c1a0d32`", with the review's minors fixed in the same pull request.
  - The row for #177 becomes "In review", with links to this plan and its log.
- [ ] **Step 3: amend the spec.** NA-01's rule for `radius` and `blur` reads: zero or more, and in points no larger than 3.4028235E+38. An italic note follows, dated the day it is made, in P3.18's form: the bound keeps each sum of the shape and its mask finite, and a radius of more than half the largest double became 0 when fitted to its box (ruling 10).
- [ ] **Step 4: the full suite once more.** Expected: all pass. Then commit `#177 record corners and shadows`.
