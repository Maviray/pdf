# P2 Text, canvas and rendering checks: design

**Status:** approved, 2026-12-05, in [#106](https://github.com/Maviray/pdf/pull/106); VR-05 added 2026-12-10, in [#161](https://github.com/Maviray/pdf/issues/161). Release 0.6.0. The fifth and last spec for phase P2 of the [design document](../../../design/Maviray.Pdf-Design-Document.md) (draft v0.11). It builds on the [P1 text spec](../../0.1.0/specs/2026-11-23-p1-text-design.md), the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), the [P2 tables spec](../../0.3.0/specs/2026-12-02-p2-tables-design.md), the [P2 images spec](../../0.4.0/specs/2026-12-03-p2-images-design.md) and the [P2 composition spec](../../0.5.0/specs/2026-12-03-p2-composition-design.md).

## Intent

This spec finishes P2:
- **justified text** (FR-07): a paragraph's lines filled out to both edges;
- **widow and orphan control:** a paragraph that splits across pages leaves no line alone at the foot or the head of a page;
- **font fallback** (FR-15): a style names more families, and a character its family lacks comes from the first of them that has it;
- **the vector canvas** (FR-16): lines, rectangles with rounded corners, ellipses, arcs and paths, filled and stroked, with dashes, caps, joins, opacity and clipping, in a `Canvas` element of a fixed size;
- **the rendering checks:** every page of every gate document, rendered by poppler and by PDFium in CI, and compared with approved renders.

Business documents need the first four to look right:
- contracts and letters are set justified;
- a paragraph split across pages shouldn't leave one line behind;
- a feature table uses ✓ and ✗, and terms use ≤, ≥ and →, which Noto Sans lacks;
- a certificate has rules, frames and a seal.

The rendering checks are what P2's gate asks for: "The driving invoice matches its approved renders in every viewer". They come last, so that the renders are approved once, after the last change to how pages look.

The maintainer chose this scope on 2026-12-05: all of what P2 has left, in one release.

**Gate:** P2's own (GT-02):
- the driving invoice, and every other gate document, match their approved renders in poppler and PDFium, in CI;
- the e-invoice is still PDF/A-3b, and passes veraPDF and Mustang;
- a typography sampler and a canvas sampler pass their checks, and the canvas sampler passes veraPDF as PDF/A-2b;
- the release's viewer check passes in Acrobat, Chrome and Firefox, and in Preview when a Mac is at hand.

## Goals, non-goals, anti-goals

**Goals**

1. A paragraph is justified with one call, and copies out with the spaces it was written with.
2. Widow and orphan control is on for every paragraph, and a paragraph can change it or turn it off.
3. A style names its fallback families once. Each character falls back on its own, and line spacing doesn't change.
4. A drawing of a fixed size is written in points from its top-left corner, like the rest of the library, with no knowledge of PDF.
5. A change to how any page of a gate document looks fails CI, until the pull request that makes it approves the new renders.

**Non-goals for this spec**

- **Justification between letters,** a justified last line, and a separate alignment for the last line, as CSS's `text-align-last`.
- **Hyphenation.** It is P3's (FR-18). Without it, a justified line in a narrow column can be loose. A soft hyphen helps.
- **Keeping elements together,** such as a heading with the paragraph after it. KeepTogether does that.
- **Fallback chosen by the library,** by script or by language, and fallback fonts in the default font package.
- **On the canvas:** text, images and gradients; a canvas that takes the size of the space it is given; opacity for a group of shapes; the even-odd fill rule; a dash phase.
- **Rounded corners on Border and Background.**
- **Comparing renders across renderer versions,** and rendering with pdf.js in CI. The viewer check covers Firefox.
- **A user guide beyond the README,** or an API reference site.

**Anti-goals.** This work fails, even if every test passes, if:

- a document that uses none of this comes out different from 0.5.0 by a byte, unless widow and orphan control moves one of its lines;
- justified text copies out with a space missing, or with one too many;
- a character draws as `.notdef` although a fallback family has it, or a fallback glyph changes a line's height;
- a canvas draws outside its box, or a file that uses opacity fails veraPDF in PDF/A mode;
- a render check passes when a line has moved or a glyph is missing, or fails when the same file is rendered again;
- a public name copies one that is distinctive to another library (L-02);
- the same document and settings give different bytes in deterministic mode, on any platform.

## Constraints

- Every earlier constraint holds: no runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member, clean-room.
- **The text engine's two steps stay** (T-14). Justification is part of filling a line, and doesn't change which lines a fill makes. Widow and orphan control belongs to the Text element, where it meets the page.
- **The element protocol is L-03's, unchanged.** `Measure` keeps no side effects.
- **The canvas's public types are fluent builders.** The internal drawing canvas (L-10) stays internal.
- **Renderers and test fonts are test tools.** They never become package dependencies. PDFium runs only in CI and on a developer's machine, through the Python package pypdfium2, as fontTools and Pillow do now.

## Approaches considered

**What 0.6.0 carries.** The maintainer chose D.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. Text: justification, widows and orphans, fallback | One area, the text engine. The invoice gains little | Part of D |
| B. The vector canvas | The bigger feature. Opacity needs graphics states that veraPDF must accept | Part of D |
| C. The rendering checks and the API docs | No new feature. It makes P2's gate checkable in CI | Part of D |
| **D. All three, with the checks last** | One release closes P2. The renders are approved once, after the last change to how pages look | **Chosen,** by the maintainer |

**How a justified line is spread.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Between words:** the line's spaces share its extra width equally | What CSS and word processors do for Latin, Cyrillic and Greek by default | **Chosen** |
| B. Between letters as well | Tighter without hyphenation, but it looks wrong in these scripts | Rejected |
| C. Knuth–Plass line breaking | Better lines, but it changes which lines a fill makes. The design document keeps it as a later option | Not now |

**How a drawing is described.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. A builder that records shapes** at the call, drawn when the page is drawn | Like every other builder: the callback runs once per compose, and no user code runs while pages are drawn. The size is fixed, so it is known at the call | **Chosen** |
| B. A callback run while drawing, on a drawing surface | It could size itself to its space. But the surface becomes public API over the internal canvas, and user code runs in every pass | Rejected |
| C. SVG path strings | Compact, but it needs a parser and a format of its own. SVG comes in P5 | Rejected |

**How renders are compared.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. One renderer setup:** the renders are approved with the renderers, packages and platform CI pins, compared closely, and not compared under any other | Exact and stable. The renders are checked only where that setup runs: in CI | **Chosen** |
| B. Across versions, with a loose tolerance | It runs anywhere, but a loose threshold misses small changes, and new anti-aliasing still breaks it | Rejected |
| C. Hashes of the renders | The simplest. But any noise fails it, and a failure shows nothing | Rejected |

## Design

The decisions have ids, so plans and tests can refer to them. TX is text, VG vector graphics, VR the rendering checks, and GT the gate and delivery.

### TX-01 Public names: text

| Concept | Name | |
| --- | --- | --- |
| Justified alignment | `TextBuilder.Justify()`, beside `AlignLeft()`, `AlignCenter()` and `AlignRight()` | |
| Orphan control | `TextBuilder.Orphans(int lines)`: the fewest lines a paragraph leaves at the foot of a page when it splits there | |
| Widow control | `TextBuilder.Widows(int lines)`: the fewest lines it carries to the head of the next page | |
| Fallback families | `TextStyle.FontFamily(string family, params string[] fallbacks)`, and the same on `TextSpanBuilder`, beside `FontFamily(string family)` | |

```csharp
page.DefaultTextStyle(t => t.FontFamily("Noto Sans", "DejaVu Sans"));

page.Content().Column(column =>
{
    column.Item().Text(t =>
    {
        t.Justify();
        t.Span(contract.Terms);
    });

    column.Item().Text("Lieferung ✓   Montage ✗   Zahlung ≤ 30 Tage");
});
```

**Checks at the call,** as L-02:
- `Orphans` and `Widows` below 1 throw `ArgumentOutOfRangeException`;
- a null `fallbacks` array throws `ArgumentNullException`, and a null or blank family in it throws `ArgumentException`, as a blank family does now.

### TX-02 Justification

`Justify()` aligns a paragraph's lines with both edges of the width it is filled at.

- **Which lines:** every line that ends at an allowed break. The paragraph's last line, and a line that ends at a required break, are aligned left.
- **Where the extra width goes:** a line's extra width is W − w (T-10). Its stretchable spaces share it equally. A stretchable space is a U+0020 or U+00A0 that has a drawn cluster before it on the line, and doesn't hang (T-09).
- **What keeps its width:** every other space, such as U+202F in a number or U+2009, a tab, and letter spacing (T-10).
- **A line with no stretchable space** is aligned left.
- **The lines don't change.** A justified fill makes the same lines as a left-aligned fill, and measures the same width. So the measured width still round-trips (T-09).
- **Infinite width, and a line wider than W:** the line is aligned left. T-10 already puts such a line at offset 0.
- **Drawing:** each stretchable space is drawn as its glyph, with its share as the extra advance after it in the `TJ` array (T-13). The text therefore copies out with the spaces it has, and no more.
  *Amended 2026-12-06, during [P2.23](../execution-logs/2026-12-06-issue-111-p2-gate.md):* a widened U+00A0 keeps its glyph, but copies out as U+0020. PDFium, the engine of Chrome's viewer, copies a wide gap beside anything but a U+0020 with a space of its own, so a widened U+00A0 that copied as itself would copy as two spaces. A U+00A0 that isn't widened copies as U+00A0.
- **Decorations** run across the stretched spaces, as they run across any inner space (T-11).

### TX-03 Widow and orphan control

When a paragraph splits between pages:
- the page before the break keeps at least `Orphans` of its lines;
- the page after the break starts with at least `Widows` of them;
- both are 2 unless the paragraph sets them, as in CSS;
- the rule applies at every break inside the paragraph, if it runs over three pages or more.

**How the Text element applies it.** Say k lines fit on the page, and r lines remain, with k < r:
1. if r − k is less than `Widows`, the page takes only r − `Widows` lines;
2. if what the page then takes is less than `Orphans`, nothing of the paragraph's rest is placed on that page, and it moves to the next page whole.

So a paragraph of fewer than `Orphans` + `Widows` lines never splits. `Orphans(1)` with `Widows(1)` splits as 0.5.0 does.

**Where a page can place nothing.** The control is relaxed for that page, as KeepTogether is (TB-08, TB-12), and the page takes the lines that fit. There is no diagnostic: the control is a preference, and nothing the caller asked to keep together breaks.

**It counts lines, not heights.** A table cell, a column item and a layer apply it like any paragraph.

### TX-04 Font fallback

**The list.** A style's font family is a list: the family, then its fallbacks, in order.
- It is inherited as one value. A span that sets a family sets its fallbacks with it, or none if it names none, as in CSS.
- Each family in the list resolves to its nearest face for the style's weight and italic, as a family does now.
- A fallback family that isn't registered fails as an unregistered family does now, with the same message.
- A fallback whose face differs from the asked weight or style raises `FontFaceSubstituted` only if it draws a glyph.

**Per grapheme cluster.** Each cluster comes from the first font in the list that covers it.
- A font covers a cluster when T-07's rules draw every code point of the cluster without `.notdef`, in that font: a substituted space and a decomposition count.
- Break characters, tabs, soft hyphens, default ignorables and controls are covered by every font, so they come from the first font.
- A cluster that no font covers draws from the first font as `.notdef`, and raises `MissingGlyph` for the first font, as now. In PDF/A it is a `LayoutException` (E-04), as now.
- A soft hyphen that draws a hyphen takes it from the first font that has U+2010 or U+002D.

**Metrics.** A span's line metrics and its decorations come from its first font only (T-08, T-11). A fallback glyph stands on the same baseline. It changes neither the line's height nor where its underline is drawn.

**Advances and letter spacing.** A glyph's advance is its own font's, at the span's size. Letter spacing is the span's (T-10).

**Runs and embedding.**
- A glyph run splits where the font changes, as the pipeline's itemize step says, and each run draws in its own font.
- Each font that draws a glyph is subset and embedded with its ToUnicode, so the text copies out. A fallback that draws nothing isn't embedded.

**Cost.** A cluster that the first font covers costs what it costs now.

### VG-01 Public names: canvas

| Concept | Name | |
| --- | --- | --- |
| The element | `.Canvas(double width, double height, Action<CanvasBuilder> draw)` and `.Canvas(double width, double height, Unit unit, Action<CanvasBuilder> draw)`, extension methods of `IContainer` that return nothing, as `Image` does | |
| Its size, inside | `CanvasBuilder.Width` and `CanvasBuilder.Height`, in the canvas's unit | |
| Shapes | `CanvasBuilder.Line(x1, y1, x2, y2)`, `Rectangle(x, y, width, height, cornerRadius = 0)`, `Ellipse(x, y, width, height)` and `Path(Action<PathBuilder> path)`, each returning a `CanvasShape` | |
| Clipping | `CanvasBuilder.Clip(Action<PathBuilder> path, Action<CanvasBuilder> draw)` | |
| Paths | `PathBuilder`: `MoveTo(x, y)`, `LineTo(x, y)`, `CurveTo(x1, y1, x2, y2, x, y)`, `Arc(centerX, centerY, radiusX, radiusY, startAngle, sweepAngle)`, `Rectangle(...)`, `Ellipse(...)` and `Close()`, each returning the `PathBuilder` | |
| Painting | `CanvasShape.Fill(Color color, double opacity = 1)`, `Stroke(Color color, double width = 1, double opacity = 1)`, `Dash(params double[] pattern)`, `Cap(LineCap cap)` and `Join(LineJoin join)`, each returning the `CanvasShape` | |
| Caps and joins | `enum LineCap { Butt, Round, Square }` and `enum LineJoin { Miter, Round, Bevel }` | |

```csharp
column.Item().Canvas(160, 60, canvas =>
{
    canvas.Rectangle(0.5, 0.5, 159, 59, cornerRadius: 6)
        .Fill(Color.FromHex("#EEF2F7"))
        .Stroke(Color.FromHex("#3366AA"));

    canvas.Line(12, 40, 148, 40).Stroke(Color.Black, 0.5).Dash(3, 2);

    canvas.Clip(p => p.Ellipse(112, 6, 36, 36), inside =>
        inside.Rectangle(112, 6, 36, 18).Fill(Color.FromHex("#CC3333"), opacity: 0.6));
});
```

**Checks at the call,** as L-02:
- a null argument throws `ArgumentNullException`;
- a width or height that isn't positive and finite throws `ArgumentOutOfRangeException`, as do a coordinate, angle or radius that isn't finite, a stroke width that isn't positive, a negative corner radius, width or height of a shape, and an opacity outside 0 to 1;
- a dash pattern that is empty, has a negative or infinite length, or is all zeros, throws `ArgumentException`;
- `LineTo`, `CurveTo` or `Close` before a `MoveTo` throws `InvalidOperationException`;
- after the callback, a shape that is neither filled nor stroked throws `ArgumentException`, naming its position, as a `Layers` callback without a `Main()` does.

Calling `Fill` or `Stroke` twice on one shape keeps the last call.

### VG-02 Geometry

- **Coordinates** are in the canvas's unit, points unless a `Unit` is given, from its top-left corner, with y growing downward, as everywhere in the library (L-10). Stroke widths, dash lengths and corner radii are in the same unit.
- **A rounded rectangle's** corners are quarter ellipses of radius min(r, width ÷ 2, height ÷ 2).
- **An ellipse** fills the box it is given.
- **An arc's** angles are in degrees, clockwise as seen on the page, from the positive x axis. A negative sweep runs counter-clockwise. A sweep beyond ±360° is clamped to it.
  - It starts with a straight line from the current point, or a new subpath if there is none.
  - It is written as cubic Bézier curves of at most 90° each.
- **In a path,** `Rectangle` and `Ellipse` each add a closed subpath.
- **Fill rule:** nonzero winding.
- **Clipping:** the canvas clips everything to its own box. `Clip` clips its callback's shapes to its path as well, and nested clips intersect.

### VG-03 Painting

- **Order:** shapes are painted in the order of the calls, so a later shape lies over an earlier one. A shape's fill is painted before its stroke.
- **Strokes:** colour and width. The dash pattern alternates on and off lengths, from the start of each subpath. The cap is `Butt` and the join `Miter` unless set, with PDF's default miter limit of 10.
- **Opacity** belongs to each paint: one for the fill and one for the stroke, from 0 to 1.
  - An opacity of 1 writes nothing new.
  - Below 1, the paint uses an ExtGState with `/ca` for a fill or `/CA` for a stroke. A page's resources hold each distinct ExtGState once, named in order of first use, so deterministic mode holds.
  - Overlapping shapes blend one by one. There is no group opacity.
- **A page that paints with opacity below 1** gets a transparency group in `DeviceRGB`, as a page with a soft mask does (IM-07), so every viewer blends the same way.
- **PDF/A:** opacity is allowed in PDF/A-2b and PDF/A-3b. The blend mode stays `Normal`, and no ExtGState carries a soft mask or a transfer function. The canvas sampler passes veraPDF (GT-02).
- **Isolation:** each shape, and each `Clip`, saves the graphics state before it and restores it after, so nothing carries over to the next shape or to the rest of the page.

### VG-04 The Canvas element

- **Size:** the width and height it is given, fixed. It never splits.
- **Paging:** like an image (IM-04). A `None` moves it to the next page. On a page where the content has drawn nothing, L-04's error names it: its path ends in `Canvas`, and the message gives its size and the space.
- **Width:** a canvas wider than its space, by more than the layout tolerance, can never fit, and throws `LayoutException` in the same way.
- **Place:** it is drawn at the top-left corner of its space. `Align` places it elsewhere.
- **Recording:** the callback runs once, at the call, as every builder's does. Its shapes are kept, and drawn whenever the page is drawn. The layout passes draw nothing.
- **Its element path** is `Canvas`.

### VR-01 What is rendered

Every page of every gate document:
- hello world, the fonts gate and the text gate;
- the invoice and the e-invoice;
- the image sampler and the composition sampler;
- from GT-02, the typography sampler and the canvas sampler.

Each page is rendered at 72 dpi, so one point is one pixel, as the tests render pages now.

*Amended 2026-12-06, during [P2.22](../execution-logs/2026-12-06-issue-110-rendering-checks.md):* each page is rendered at 144 dpi, two pixels to the point. At 72 dpi both renderers snap a thin fill's edges to whole pixels, and poppler a line's baseline, so some of VR-04's half-point changes drew no difference at all.

Hello world is rendered by PDFium only. Its Helvetica isn't embedded, so poppler draws it with whatever substitute font the runner has, which the repository doesn't control. PDFium draws it with its own built-in font.

### VR-02 Renderers

- **poppler,** with `pdftoppm` from Ubuntu's `poppler-utils`, and its default anti-aliasing.
- **PDFium,** through pypdfium2 at a pinned version, at scale 1, with its default flags.
- Both give RGB images.
- A missing renderer is skipped on a developer's machine, as the other validators are. In CI it fails the run (`MAVIRAY_PDF_REQUIRE_VALIDATORS`).
- **Pinned in the repository:**
  - The build and publish workflows run on `ubuntu-24.04`, not `ubuntu-latest`.
  - They install poppler, and every other package they take from Ubuntu, from Ubuntu's snapshot archive (`snapshot.ubuntu.com`), at a date the workflows pin. Ubuntu's updates, security fixes among them, then reach CI only when the repository moves that date.
  - pypdfium2 is pinned to an exact version.

*Amended 2026-12-06, during [P2.22](../execution-logs/2026-12-06-issue-110-rendering-checks.md):*
- **PDFium renders at 144 dpi,** as VR-01 now says, not at scale 1.
- **The workflows run on `ubuntu-26.04`.** `ubuntu-latest` already was 26.04, and 24.04's validators are two years older: its qpdf no longer catches a made-up JPEG.
- **The image's own libraries aren't pinned.** Every package the workflows install comes from the snapshot. The libraries already on the runner's image, which poppler draws with, such as FreeType and lcms2, stay as the image has them. The install step prints their versions.

*2026-12-10: [VR-05](#vr-05-where-the-packages-come-from) replaces where the packages come from, above and in this amendment. The versions stay the snapshot date's.*

### VR-03 Approved renders

- **Where:** they live in the test project, one PNG for each document, page and renderer, with a manifest.
- **What the manifest records:** the setup the renders were made with:
  - each renderer's version, as it reports it;
  - the platform: operating system and architecture;
  - the snapshot date of VR-02, which CI passes to the tests in an environment variable.
- **When they are compared:** only when the run's setup is the manifest's. Under any other, the test says what differs, and compares nothing. In CI that fails the run. So renders are compared in CI, and not on a developer's Windows machine.
- **What a mismatch leaves:** the new render, and an image of the differences, next to the PDF in the generated files that CI uploads. *Amended 2026-12-06, during [P2.22](../execution-logs/2026-12-06-issue-110-rendering-checks.md):* in `generated/Renders/<renderer>/`, among the generated files CI uploads, so a maintainer copies one folder's renders to approve them.
- **How a render is approved:** by committing the new render over the old one, in the pull request that changes the look, with the reason in its log. A guide in `docs/qa/guides/` says how.
- **A new setup,** such as a new pypdfium2 version or a later snapshot date, comes in a pull request of its own. That pull request approves every render again and changes nothing else, so a renderer's change is never mistaken for the library's.

### VR-04 Comparison

- Two renders of different sizes never match.
- Otherwise they match within thresholds that the plan pins after trying them on real renders. The thresholds must:
  - fail when a line of 10 pt text moves by 0.5 pt;
  - fail when one glyph is replaced by another, or is missing;
  - fail when 10 pt text turns from black to `#555555`;
  - fail when a 1 pt rule becomes 1.5 pt wide;
  - fail when a fill's opacity goes from 0.5 to 0.6;
  - pass when CI renders the same file again.
- Tests of the comparer make each of these files and check its verdict.
- A failure names the document, the page and the renderer, and gives the number of pixels that differ and the box around them.

### VR-05 Where the packages come from

Added 2026-12-10, in [#161](https://github.com/Maviray/pdf/issues/161), after Ubuntu's snapshot archive failed for more than a day. It replaces VR-02's source of the packages, which was the snapshot archive alone.

- **The versions stay the snapshot's.** A list next to the install step pins every package apt installs on the runner to the version the snapshot archive held at VR-02's date. pip, which the runner's image already has, is the one package asked for without a version. The list moves with the date, in the pull request that moves it, as VR-03 says.
- **The packages come from Ubuntu's archive,** through the Azure copy that the runners use. The snapshot archive is added as a second source only when a pinned version has left Ubuntu's archive.
- **No other version is installed.** apt installs a pinned package at its version or not at all. A version that neither archive holds fails the run, which names it.
- **Why:** from 2026-12-09, the snapshot archive failed for more than a day, and no run could install the validators, retries or not. Ubuntu's archive held every pinned version: 14 of the 19 packages are in the release's own suite, which doesn't change, and the other 5 hadn't been updated since the date.

### GT-01 What doesn't change

- **A document that uses no justification, fallback or canvas** is written as in 0.5.0, byte for byte, unless widow and orphan control moves one of its lines.
- **The gate files:**
  - hello world, the fonts gate and the text gate split no paragraph across pages. They keep the SHA-256 values that the [0.5.0 index](../../0.5.0/README.md) lists.
  - The invoice, the e-invoice, the image sampler and the composition sampler keep theirs, unless widow and orphan control moves a line.
  - Each work item's log records the comparison, and names any line that moved.
- **A family with no fallbacks** behaves as now.
- **Left, centre and right alignment** are unchanged.

### GT-02 P2 gate

**The typography sampler** covers what the invoice doesn't:
- **justification:** paragraphs in German, Turkish, Russian and Greek, with:
  - underlined words across stretched spaces;
  - a line that ends at a required break, and a last line;
  - a line with no stretchable space;
  - U+00A0, which stretches, and U+202F, which doesn't;
- **widow and orphan control:**
  - a paragraph split with the defaults;
  - one with `Orphans(1).Widows(1)`, and one with `Orphans(3)`;
  - a three-line paragraph that moves to the next page whole;
- **fallback:**
  - ✓, ✗, ≤, ≥ and → from a fallback family, in regular and bold, in table cells and in running text;
  - a cluster with a combining mark;
  - a character that no font has.

It passes when:
- `pdftotext`'s words are the source's words, and each space copies out once;
- every justified line ends within 0.5 pt of the right edge, except the lines TX-02 aligns left;
- each split paragraph has the lines on each page that TX-03 gives;
- `pdffonts` lists the fallback font, and lines with fallback glyphs are as far apart as lines without;
- the only diagnostic is the one `MissingGlyph`;
- its renders match the approved ones.

**The canvas sampler:**
- **lines:** each cap, each join on a polyline, and dashes;
- **shapes:** rectangles with and without corner radius, a radius clamped by a narrow rectangle, ellipses, and arcs of several sweeps, a negative one among them;
- **paths:** a closed, filled path, and a path with curves;
- **opacity:** overlapping fills and strokes;
- **clipping:** a clip by an ellipse, a nested clip, and shapes that cross the canvas's edge;
- **the element:** a canvas sized in millimetres, and a canvas that moves to the next page whole.

It passes when:
- it passes `qpdf --check`;
- pixels at known points have the colours they should: inside a fill, in a dash gap, outside the canvas's box, and where two shapes with opacity overlap, blended to within 2 levels of the value computed from their colours;
- its PDF/A-2b version passes veraPDF, and each page with opacity has its transparency group;
- two runs give the same bytes;
- its renders match the approved ones.

**The invoice and the e-invoice:**
- every check of L-17, E-10, TB-10, IM-11 and CO-11 still holds;
- the e-invoice passes veraPDF and Mustang;
- both match their approved renders.

**Every gate document** matches its approved renders in poppler and PDFium (VR-01).

**The viewer check** gains the typography and canvas samplers. The run before the release opens every gate document in Acrobat, Chrome and Firefox, and in Preview when a Mac is at hand. The files are deterministic, so a 0.6.0 run covers the 0.5.0 files that kept their hashes, too.

P2 is complete when all of this passes in CI, and the 0.6.0 viewer check passes.

### GT-03 The public API's documentation

NFR-09's XML docs already hold. The build makes a public member without them an error (CS1591, with warnings as errors), and the package ships the XML file. This spec adds:
- XML docs on every new public member, each with its checks at the call;
- the README's getting-started: a short example of justified text, fallback and a canvas;
- in the gate item, a check that the package holds `Maviray.Pdf.xml`, recorded in its log.

### GT-04 Documentation and delivery

As CO-12. This spec, the release index and the design document's amendments (draft v0.11) ship in one docs pull request. The amendments:
- FR-07 and the text pipeline: justification as TX-02, and the page step's widows and orphans as TX-03;
- fonts: the family list as TX-04, with line metrics from the first family;
- vector graphics: VG-01's names, opacity for each paint, and the canvas clipped to its box;
- the element catalog's Canvas row: "User-drawn vector content of a fixed size, clipped to its box" and "Never splits; moves to the next page";
- testing: the Rendering row names the pinned renderers, and the viewer check for the viewers CI can't run;
- the roadmap: 0.6.0 completes P2.

When 0.6.0 is released, the README's status names these and says that P2 is complete.

## Work items

They run in order. The rendering checks come after the last change to how pages look.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P2.19** Justified text, widows and orphans | TX-01 without fallback, TX-02 and TX-03 | The extra advance of each stretchable space; the lines aligned left instead; copying out; the round trip; splits with the defaults, with each setting, and a paragraph that moves whole; the relaxation on a page that can place nothing | The suite passes, and the gate files keep their hashes as GT-01 says |
| **P2.20** Font fallback | TX-01's `FontFamily` overloads, and TX-04 | The cluster each font draws; inheritance as one value; line metrics from the first font; a cluster no font covers, and PDF/A's refusal; only fonts that draw are embedded; an unregistered fallback | The suite passes, and the gate files keep their hashes as GT-01 says |
| **P2.21** Vector canvas | VG-01 to VG-04 | Each shape and paint; arcs and the corner clamp; dashes, caps and joins; the ExtGState resources and the page group; clips; the element's paging and errors; the checks at the call | The suite passes, and the gate files keep their hashes as GT-01 says |
| **P2.22** Rendering checks | VR-01 to VR-04, for the gate documents that exist | The comparer's verdicts in VR-04; a setup that differs from the manifest's; the pinned runner, snapshot date and pypdfium2 in CI | Every existing gate document matches its approved renders in CI |
| **P2.23** P2 gate | GT-02 and GT-03 | The typography and canvas samplers, with their checks and approved renders | All of GT-02 passes in CI. The viewer checklist covers both samplers, and the package holds its XML docs |

## Risks

- **Renderer drift.** The runner, Ubuntu's packages and pypdfium2 are pinned. A change is a pull request of its own (VR-03). *Amended 2026-12-06, during [P2.22](../execution-logs/2026-12-06-issue-110-rendering-checks.md):* the libraries on the runner's image aren't pinned (VR-02). An image update can change poppler's renders with no change in the recorded setup. The install step's printed versions show it. The fix is a pull request that approves the renders again, or the container image below.
- **Security fixes in CI's tools wait for the snapshot date to move.** These tools only read files the tests make, and the date can move in any pull request of its own.
- **Ubuntu's snapshot archive** must stay reachable. If it fails, the plan falls back to a container image pinned by its digest.
- **Repository size.** About 35 pages, two renderers and 72 dpi make about 2 to 4 MB for each full approval, and every approval again adds to the history. If that grows too much, a later spec can move the renders to Git LFS, or compare at a lower resolution. *Amended 2026-12-06, during [P2.22](../execution-logs/2026-12-06-issue-110-rendering-checks.md):* at 144 dpi the seven gate documents' 63 renders take 17.3 MB, and 10 MB as the files git stores, because the e-invoice's pages are the invoice's. A lower resolution is ruled out (VR-01), which leaves Git LFS.
- **Widows and orphans move lines in existing documents.** A minor version before 1.0 may change layout. GT-01 names any line that moved, and `Orphans(1).Widows(1)` restores the old splits.
- **Loose justified lines** in narrow columns, without hyphenation. Soft hyphens help, and P3 brings hyphenation.
- **A fallback font must allow embedding,** like any font (F-06).
- **pypdfium2** must keep a wheel for Linux x64 at the pinned version. If one goes missing, the plan pins another, in its own pull request.

## Left to the builder

- Internal type and member names.
- How a fill records justification, and how the Text element applies widows and orphans within L-03.
- How the coverage of a cluster is cached for each font.
- The canvas's recorded model, the internal canvas's new methods, and how a page names its ExtGState resources.
- The comparer's measure and thresholds, within VR-04, and the layout and format of the approved renders and their manifest.
- The samplers' content, within GT-02.
- Which open-licensed font the tests fall back to. It must cover ✓, ✗, ≤, ≥ and →, which Noto Sans lacks, and have a bold face, so that the sampler's bold fallback raises no `FontFaceSubstituted`. It ships in no package.
- The exact wording of messages, which plans pin in tests.
