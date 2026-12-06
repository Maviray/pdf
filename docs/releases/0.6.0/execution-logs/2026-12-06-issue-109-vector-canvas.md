# P2.21 Vector canvas: execution log

Issue [#109](https://github.com/Maviray/pdf/issues/109). Plan: [2026-12-06-issue-109-vector-canvas.md](../plans/2026-12-06-issue-109-vector-canvas.md).

The maintainer approved the plan on 2026-12-06. The branch `feature/109-vector-canvas` is cut from `develop` at `6dadb0e`, the merge of P2.20. The plan was built in one session, with one fresh reviewer for the whole branch at the end. This commit also carries P2.20's CI record: #113 merged before its record commit landed.

## 2026-12-06

- **Task 1, the drawing model and its builders** (`98c13f2`):
  - **Red:** a build failure on the new types. Then 19 tests passed: path geometry to within 1e-9 against the quarter-circle factor, recording in call order, and the checks at the call.
  - **Mutants:** 5 of 5 failed a test:
    - the handle factor 0.55;
    - the radius not clamped;
    - the sweep not clamped;
    - an arc after a point starting with a move;
    - the unpainted check counting anew inside a clip.

    One was first written in a form the compiler refuses (CS1718), and rewritten.
  - **Rulings:**
    - **The error for an unpainted shape names no parameter.** CA2208 forbids naming `draw` from `Finish()`, and the message names the shape.
    - **`Clip` returns nothing.** VG-01's table gives no return type.
    - **Two tests the plan didn't name were added:** an arc of no sweep, and `Close` returning to its subpath's start.
- **Task 2, the content stream** (`ae98d76`):
  - **Red:** a build failure on the operators. The behaviour rests on the mutants, because no stub stage ran.
  - **Mutants:** 5 of 5 failed a test:
    - every opacity pair named anew;
    - `/CA` for the fill;
    - no group after opacity;
    - `h` ending the path;
    - the current opacity not tracked.

    The last survived at first, so `TheCurrentOpacityIsntWrittenAgain` was added.
  - **Rulings:**
    - **Each ExtGState carries both `/ca` and `/CA`,** and `SetOpacity` tracks the current pair in the saved graphics state. So a pair that restores full opacity inside a `q` can be written. The plan put only the keys below 1, which can't restore 1 once it is lowered in the same state.
    - **`DrewSoftMask` is now `NeedsTransparencyGroup`,** as the plan says.
- **Task 3, the `Canvas` element** (`dd95595`):
  - **Red:** a build failure on `CanvasElement` and `Canvas(…)`.
  - **The public API grows by exactly** VG-01's names: the two `Canvas` overloads, `CanvasBuilder`, `PathBuilder`, `CanvasShape`, `LineCap` and `LineJoin`.
  - **The document tests** check pixels in poppler's renders, to within 2 levels:
    - fills, dashes and gaps;
    - the clip at the canvas's edge;
    - opacity blends;
    - nested clips;
    - a canvas in millimetres;
    - shapes with nothing to draw.

    Also, a PDF/A-2b page with opacity and a PNG with alpha passes veraPDF with one transparency group. A header canvas lists `GS1` on each of three pages, with the same bytes on every run.
  - **Mutants:** 5 of 5 failed a test:
    - no box clip;
    - the `cm` without its y flip;
    - a shape without its own `q`/`Q`;
    - `Measure` ignoring the width;
    - the scale ignored.

    The shape mutant survived at first, so `ADashDoesntCarryToTheNextShape` was added.
  - **Rulings:**
    - **A shape or clip with an empty path draws nothing,** and an empty clip hides its items.
    - **The element contract also runs at a width narrower than the canvas.**
  - **The Release suite,** with every validator required, passed 2,523 of 2,523 before that test, and 2,524 with it.
- **GT-01:** the seven gate files keep their 0.5.0 SHA-256 values:
  - `HelloWorldPassesEveryValidator.pdf`: `78781de5…`;
  - `FontsGatePassesEveryValidator.pdf`: `90b7fac5…`;
  - `TextGatePassesEveryCheck.pdf`: `58c1f7f4…`;
  - `InvoiceGatePassesEveryCheck.pdf`: `25c3d2ce…`;
  - `EInvoiceGatePassesEveryCheck.pdf`: `930f0d7e…`;
  - the image sampler: `a9d5ee43…`;
  - the composition sampler: `061ee31c…`.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, one important and eight minor.
  - **It confirmed** the suite, GT-01's hashes, and the five Review Focus items, by probes of its own:
    - a canvas too wide in a Row cell or a table column, and too tall in a header or a layer;
    - one transparency group with both images and opacity states listed;
    - shapes with nothing to draw;
    - a header canvas over three pages;
    - PDF/A-3b with opacity, a dash, a cap and a join.
- **Fixed** (`9793699`):
  - **A fill under a translucent stroke was painted with `B`.** `B` is one knockout group, which PDFium, Acrobat and MuPDF blend unlike poppler: the reviewer measured (255, 128, 128) in PDFium where poppler drew (128, 0, 127). VG-03 paints the fill, then the stroke over it.
    - The fix writes the path, `f`, the path again and `S`. `B` stays for an opaque stroke, which gives the same pixels.
    - **Red, then green:** `AFillUnderATranslucentStrokeIsPaintedFirst`.
    - `AFillShowsThroughATranslucentStroke` pins poppler's pixels. PDFium 159.0.8149.0, through pypdfium2 5.15.2 in a scratch environment, now draws (127, 0, 128) there too.
  - **The Release suite** passed 2,526 of 2,526, with the gate hashes unchanged.
- **Rulings on what the reviewer set aside:**
  - **A call on a builder after its callback returns** does nothing, because the drawing was recorded when the callback returned (VG-04).
  - **A second `Canvas` on a filled slot** runs its callback before the slot's error, as every builder does.
  - **The callback runs again on every save,** as every builder's does.
  - **A canvas too tall for a layer** gets Layers' own message (CO-07).
  - **A page's opacity states are found by a linear scan;** a page holds a handful.
  - **The default stroke width is 1 in the canvas's unit,** as VG-02 has widths.
- **Deferred minors:**
  - large finite inputs pass the builders and fail at save in the writer;
  - values below the writer's four decimals round to 0. A stroke of 1e-9 becomes a hairline, and a dash of 0.00001 becomes the forbidden `[0] 0 d`;
  - 27 or more nested clips exceed PDF/A's `q` depth of 28;
  - the millimetre scale is written as 2.8346, so the drawn box is 0.0016% smaller than the measured one;
  - XML docs: the miter limit's wording, `Butt` called square, and "every save draws what it recorded", which `Image`'s docs say too;
  - a new writer test sits between `Write`'s summary and `Write`;
  - three Review Focus cases rest only on the reviewer's probes: both resources listed, opacity inside a clip rendered, a canvas in a table column;
  - `CanvasBuilder` keeps `List<object>`, and `CurveTo`'s errors name its points `a` to `f`.
- **Pull request** [#115](https://github.com/Maviray/pdf/pull/115) into `develop`.
  - **CI** run [47583561274](https://github.com/Maviray/pdf/actions/runs/47583561274), on `a23ebd1`, passed 2,526 of 2,526, and the text tests without ICU 330 of 330. Its seven gate files have the 0.5.0 SHA-256 values on Linux too.
