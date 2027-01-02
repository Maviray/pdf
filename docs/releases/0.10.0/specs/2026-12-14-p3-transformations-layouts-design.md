# P3 Transformations and layouts: design

**Status:** approved, 2026-12-14, in [#174](https://github.com/Maviray/pdf/pull/174). Release 0.10.0. The fourth spec for phase P3 of the [design document](../../../design/Maviray.Pdf-Design-Document.md), which this spec amends to draft v0.17. It builds on:
- the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), for the element protocol, pages and passes, and today's containers (L-03, L-04, L-06);
- the [P2 images spec](../../0.4.0/specs/2026-12-03-p2-images-design.md), for images with a soft mask, and how images are shared (IM-06, IM-07);
- the [P2 composition spec](../../0.5.0/specs/2026-12-03-p2-composition-design.md), for page conditions, tallies and layers (CO-05 to CO-07);
- the [P2 text, canvas and rendering spec](../../0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md), for the canvas's rounded rectangles, clips and opacity, and the approved renders (VG-02, VG-03, VR-01 to VR-05);
- the [P3 navigation spec](../../0.8.0/specs/2026-12-07-p3-navigation-design.md), for sections, links and headings, and where the PDF puts them (LK-01, LK-02, LK-04, BK-01);
- the [P3 hyphenation, paragraphs and spans spec](../../0.9.0/specs/2026-12-08-p3-hyphenation-paragraphs-spans-design.md), for inline elements and the gate files' hashes (IE-01, RG-01).

## Intent

This spec gives the layout the tools of a designed page, FR-26 to FR-29:
- **transformations:** content rotated, turned a quarter, scaled, flipped, moved, shrunk to fit, or held to an aspect ratio;
- **decorations:** borders and backgrounds with rounded corners, and soft shadows;
- **pages:** a background and a foreground over the whole page, margins included, and pages as tall as their content;
- **flows:** content in newspaper columns, and items that wrap from line to line, as words do.

It also closes the review minors that 0.7.0 and 0.8.0 left open: four of #135's, and one of #131's.

**Who it serves:** certificates, catalogues, reports, labels and receipts: a table with turned column headings, a card with a shadow, a watermark across the margins, a receipt on one long page, a two-column article, a row of tags. The invoice, the library's driving document, uses none of it, and doesn't change.

**The maintainer's calls, 2026-12-14:**
- **The open minors** of #135 and #131 join this release, as a work item of their own (MN below).
- **Shadows** were left to the author ("your call"), who chose a blur drawn through a greyscale mask (approach A below).
- **The design below** was played back to the maintainer before it was written, and approved ("all good"): the transformations, and which of them take part in layout; `CornerRadius` and `Shadow`; the page layers and `AutoHeight`; `Columns` without balancing; `Wrap`; the minors' rules; and the order of the work items. What was settled after that is marked as the author's call.

**The gate** of 0.10.0 is RG-02: a layout sampler, in PDF/A-2b, that uses every new element, checked from the file, with its renders approved.

## Goals, non-goals, anti-goals

**Goals**

1. Any element can be rotated by any angle, turned a quarter, scaled, flipped, moved, shrunk to fit its space, or held to an aspect ratio.
2. Links, sections and headings inside a transformed element follow it: a link is clickable where it is drawn, and a bookmark leads to where its heading is drawn.
3. Borders and backgrounds can have rounded corners, which clip the content inside them too, and any element can cast a soft shadow.
4. A page set can have a background and a foreground over the whole page, and pages whose height follows their content.
5. Content can flow through columns, and items can wrap from line to line, both from page to page.
6. A document that uses none of this is written as in 0.9.0, byte for byte, with the same passes.
7. A PDF/A-2b or PDF/A-3b document that uses all of it passes veraPDF, and is written with the same bytes on every platform.

**Non-goals for this spec**

- **Balanced columns,** which CSS makes by default. Columns fill in turn (approach below). Balancing would lay the content out several times on each page; it stays a later option.
- **Elements that span the columns,** a rule between columns, and columns of different widths.
- **Skews, 3-D transforms, and a rotation about a point** other than the element's centre.
- **A different radius for each corner,** and elliptical radii given by the caller.
- **Inset shadows, shadows of text, and a list of shadows** on one element. Two `Shadow` calls nest, each around the other.
- **Items of a wrap that split** across lines or pages. An item is one unbreakable box, as an inline element is (IE-01).
- **Pages as wide as their content.** `AutoHeight` sets the height only.

**Anti-goals.** This work fails, even if every test passes, if:

- a document that uses none of the new names differs from 0.9.0's by a byte, or runs a layout pass it didn't run before, other than through MN-01's rule, which no gate file meets;
- a link inside a transformed element is clickable anywhere but where it is drawn, or a bookmark, a contents entry or a `PageNumberOf` span leads anywhere but to its transformed heading or section;
- a shadow's bytes, or a transformed drawing's, differ between Windows and Linux;
- a page is taller than its set's maximum, or shorter than 3 pt;
- content is lost, drawn twice or put out of order in columns or a wrap, within a page or across pages;
- a tally, section, heading or link is recorded twice, or on the wrong page, because columns measure by drawing again (FL-01);
- a PDF/A file that uses the new features fails veraPDF;
- a public name copies one that is distinctive to another library, such as `MultiColumn`, `Inlined`, `ContinuousSize`, `ScaleToFit`, `RotateLeft` or `RotateRight`.

## Constraints

- **Every earlier constraint holds:**
  - no runtime dependencies, no native code;
  - trimming- and AOT-safe;
  - `net10.0` only;
  - one type per file, and tests first;
  - only the fluent API public, with XML docs on every public member;
  - clean-room.
- **PDF/A:**
  - a page's sides are 3 to 14,400 pt, which PDF/A-2 and 3 require, and which the library already checks for each page set;
  - graphics states nest at most 28 deep, `q` in `q`, which PDF/A-2 and 3 require. Under PDF/A, a page that nests them deeper, by transforms, rounded corners or clips, throws `InvalidOperationException` where it draws them. *Added on 2026-12-15, in P3.19's review (minor 3): before, such a page was written, and failed veraPDF's rule 6.1.13-8.*
  - an image's `Interpolate` is false, so a shadow's mask needs pixels fine enough that their steps don't show;
  - transparency, soft masks included, is allowed, with the sRGB output intent the library writes and the transparency group in RGB that a page with opacity gets (VG-03).
- **The same bytes on every platform:**
  - the writer rounds every number to four decimals, so a rotation's sine and cosine reach the file as the canvas's arcs do (VG-02);
  - a shadow's mask sums many terms into each of its pixels, so it is computed with integers, additions, multiplications and square roots only, which every platform computes alike. No `Math.Exp` reaches it.
- **The element protocol** (L-03) doesn't change. `Measure` has no side effects, and no element gains a way to save and restore its state.
- **The benchmarks** use none of the new names, so their documents and the allocation guard's ceilings don't change.

## Approaches considered

**How a shadow is blurred.** The maintainer left it to the author, who chose A.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. A greyscale mask image, blurred, through which the shadow's colour is drawn** | Looks as CSS's shadows do, and stays smooth when zoomed. PDF/A-2 allows soft masks. One small compressed image for each different shadow | **Chosen** |
| B. A sharp shadow: the shape, offset, in a transparent colour | Pure vector and tiny, but flat | Rejected, though it is what a blur of 0 draws (DC-02) |
| C. A blur built from PDF shadings in a soft mask | Vector at any zoom, but the most work, and radial shadings only approximate a blurred corner | Rejected |

**Which rotations take part in layout.** Played back to the maintainer, and approved.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Any angle drawn only, as a CSS transform is, and quarter turns laid out, by `TurnLeft` and `TurnRight`** | The layout stays predictable: a quarter turn swaps width and height, and any other angle keeps the element's place | **Chosen** |
| B. Any angle laid out, by its bounding box | A rotated box's size depends on the width its content is given, which has no single answer between the quarters | Rejected |

**How corners are rounded.** Played back to the maintainer, and approved.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. One `CornerRadius(radius)`, around the borders and backgrounds it rounds, which also clips the content** | One radius for the border, the background, the shadow and the clip. Each inner radius follows from the bands outside it, as in CSS | **Chosen** |
| B. A radius parameter on `Border`, `Background` and `Shadow` | No new element, but the caller works out each inner radius, and content isn't clipped | Rejected |

**How columns fill.** Played back to the maintainer, and approved.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. In turn: each column as full as it can be, then the next** | One layout per column. A text shorter than a column stays in the first | **Chosen** |
| B. Balanced, on the page where the content ends | What CSS does, but it lays the content out several times on that page | Rejected, for now |

**How columns measure.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Draw again:** to measure a page's columns, the content is reset and drawn again to where it stood, onto a canvas that draws and records nothing, and then tried in each column | The element protocol doesn't change, and no element needs a new skill. The cost grows with the pages the columns already filled | **Chosen** |
| B. Every element saves and restores its state | Cheap to measure, but every element, today's and later ones, has to do it right, and one that doesn't breaks columns without a sign | Rejected |

## Design

The decisions have ids, so plans and tests can refer to them. NA is the public names, TR transformations, DC decorations, PG pages, FL flows, MN the minors, and RG the release's gate.

### NA-01 Public names

| Concept | Name |
| --- | --- |
| A rotation, drawn only | `IContainer Rotate(double degrees)` |
| Quarter turns | `IContainer TurnLeft()` and `TurnRight()` |
| Scaling | `IContainer Scale(double factor)` and `Scale(double x, double y)` |
| Mirroring | `IContainer FlipHorizontal()` and `FlipVertical()` |
| A move, drawn only | `IContainer Translate(double x, double y)` and `Translate(double x, double y, Unit unit)` |
| Shrinking to fit | `IContainer ShrinkToFit()` |
| A fixed ratio | `IContainer AspectRatio(double ratio)`, the width over the height |
| Rounded corners | `IContainer CornerRadius(double radius)` and `CornerRadius(double radius, Unit unit)` |
| A shadow | `IContainer Shadow(Color color, double blur, double offsetX = 0, double offsetY = 0, double spread = 0, double opacity = 1)`, and the same with a `Unit unit` after `blur`, for all four lengths |
| A page's layers | `IContainer PageBuilder.Background()` and `PageBuilder.Foreground()`, beside today's `Background(Color color)` |
| A page as tall as its content | `PageBuilder PageBuilder.AutoHeight()` |
| Columns | `IContainer Columns(int count, double gap = 0)` and `Columns(int count, double gap, Unit unit)` |
| Wrapping items | `void Wrap(Action<WrapBuilder> compose)` |
| An item | `IContainer WrapBuilder.Item()` |
| Spacing | `WrapBuilder.Spacing(double spacing)`, which sets both, `HorizontalSpacing(double spacing)` and `VerticalSpacing(double spacing)`, each also with a `Unit unit` last |
| A line's place | `WrapBuilder.AlignLeft()`, `AlignCenter()`, `AlignRight()` and `Justify()` |
| An item's place in its line | `WrapBuilder.AlignTop()`, `AlignMiddle()` and `AlignBottom()` |

*Amended on 2026-12-16, in P3.22's plan: `Spacing(double horizontal, double vertical)` became `HorizontalSpacing` and `VerticalSpacing`, because `Spacing(10, 0)` was ambiguous with `Spacing(double spacing, Unit unit)` and didn't compile.*

The container methods are extension methods on `IContainer`, as today's are. `Rotate`, `Scale`, `Translate`, `FlipHorizontal`, `FlipVertical`, `AspectRatio`, `CornerRadius`, `Shadow`, `Background` and `Foreground` are generic graphics and CSS terms, and stay. Names that are distinctive to another library get names of our own: `Columns`, `Wrap`, `AutoHeight`, `ShrinkToFit`, `TurnLeft` and `TurnRight`, as the design document's API principles ask.

```csharp
Document.Create(doc =>
{
    doc.Page(page =>
    {
        page.Size(80, 2000, Unit.Millimetre).Margin(5, Unit.Millimetre).AutoHeight();   // a receipt
        page.Foreground().AlignCenter().AlignMiddle().Rotate(-30).Text("COPY").FontSize(48);
        page.Content().Column(column =>
        {
            column.Item()
                .Shadow(Color.FromHex("#000000"), blur: 6, offsetY: 2, opacity: 0.3)
                .CornerRadius(8).Border(1, Color.FromHex("#D0D0D0")).Background(Color.FromHex("#FFFFFF"))
                .Padding(10).Text("Thank you for your order");
            column.Item().Wrap(tags =>
            {
                tags.Spacing(4).Justify();
                foreach (var tag in new[] { "fragile", "express", "gift" })
                {
                    tags.Item().CornerRadius(4).Background(Color.FromHex("#E8F0FE")).Padding(3).Text(tag);
                }
            });
            column.Item().Height(40).TurnLeft().ShrinkToFit().Text("Customer copy");
        });
    });
    doc.Page(page =>
    {
        page.Size(PageSize.A4).Margin(20, Unit.Millimetre);
        page.Content().Columns(2, gap: 12).Text(terms);                              // terms in two columns
    });
});
```

**Arguments** are checked at the call, and a wrong one throws `ArgumentOutOfRangeException`:
- `degrees` and the offsets must be finite;
- `x` and `y` of `Translate` must be finite, and in points no larger than 3.4028235E+38, the largest number a PDF holds;
- the factors of `Scale` and the `ratio` must be from 0.0001 to 10,000;
- `radius` must be zero or more, and in points no larger than 3.4028235E+38;
- `blur` must be zero or more, and `spread` of either sign, and in points no larger than 14,400 either way, the largest page side PDF/A allows;
- `gap` and the spacings must be zero or more, and finite;
- `opacity` is 0 to 1, and `count` is 1 or more.

*Amended on 2026-12-15, in P3.18's review: a factor below 0.0001 rounds to 0 in the content's four decimals, and the other bounds keep each matrix writable and each size short enough to print. Before, such values failed only when the file was written, or printed numbers of hundreds of digits.*

*Amended on 2026-12-15, in P3.19's plan (ruling 10): the bound on `radius` and `blur` keeps each sum of a shadow's shape and its mask finite. Under "finite" alone, a radius of more than half the largest double became 0 when fitted to its box.*

*Amended on 2026-12-15, in P3.19's review (minor 1): under the bound of 3.4028235E+38, a blur above about 1.13E+38, or a spread near 2E+38, made the mask's box a number no PDF holds, and failed only when the file was written. At 14,400, every number of a shadow's shape and mask is one a PDF holds, with offsets as large as `Translate`'s.*

`Background()` and `Foreground()` may be called once for each page set, as `Header()` may; a second call throws `InvalidOperationException`.

### TR-01 How a transform is drawn

- **One transform each:** a transforming element draws its child inside one `q`, `cm` and `Q` that maps the child's space onto the element's box. An identity writes nothing: `Rotate(0)`, `Scale(1)`, `Translate(0, 0)`, and a `ShrinkToFit` that doesn't shrink.
- **Areas follow** (goal 2). Every canvas keeps the areas it is given in page space, through every transform around them:
  - **a link inside a transform** clicks on its transformed area. That quadrilateral is written as the annotation's `/QuadPoints`, and its bounding box as `/Rect` (LK-04). An area that is still an upright rectangle is written as today, with no `/QuadPoints`;
  - **a link around a transformed element** covers the bounding box of what is drawn, transformed, as LK-02 makes a link's area from what its child draws;
  - **a section's destination and a heading's bookmark** take the highest point of their element's box, after the transforms, so they lead to the top of what is drawn, flipped or turned too. Contents entries and `PageNumberOf` spans use the same page as before. *Amended on 2026-12-15, in P3.18's review: the highest point of the top edge, as first written, sent them below content flipped top to bottom or turned past 90 degrees, against goal 2 and the anti-goals.*
- **Inline elements** follow the text they stand in. An inline element that is turned takes its turned size in its line, and one rotated by `Rotate` keeps its upright box (IE-01). This settles the risk that 0.9.0's spec recorded.
- **The clip of a page** still holds: what a transform moves past the page's edge isn't seen.

### TR-02 Rotate and Translate

- **`Rotate(degrees)`** turns its child clockwise by `degrees` about the centre of the box it is drawn in: the width and height it is given when drawn, on each page part. The layout doesn't change: the element's size, fit and splitting are its child's. So it may draw over its neighbours, as a CSS transform does.
- **`Translate(x, y)`** moves its child right by `x` and down by `y` when it is drawn. Its layout is its child's.

### TR-03 Quarter turns

- **`TurnLeft()`** turns its child a quarter counter-clockwise, so the child's text reads upward. **`TurnRight()`** turns it clockwise, so its text reads downward.
- **Layout:** the child is measured with the available height as its width, and the available width as its height. The element's size is the child's, with its sides swapped. In an unbounded width, such as a Row's `Auto` item (L-06), the child's height is unbounded, as an inline element's is when it is measured (IE-01).
- **It doesn't split.** A child that doesn't fit in full is `Fit.None`, so the element moves to the next page, and one that can't fit an empty page throws `LayoutException`, as content that never fits does (L-04).

*Amended on 2027-01-01, by [#285](https://github.com/Maviray/pdf/issues/285): in an item of a wrap or an element in a line of text, which is drawn with the heights it has in an unbounded height (IE-01), a turned child that doesn't fit in full in the height it is given, such as a box of a ratio in a row with a taller item, is laid out at its own width, as it was measured. Before, the row it is in was lost, or the child was drawn larger than its place. And anywhere, with no height left, a turned child that takes some at its own width doesn't fit, so the element moves to the next page, as a picture that isn't turned does. Before, a turned picture below a turned wrap was drawn without a size there, and so lost.*

*Amended on 2027-01-02, by [#288](https://github.com/Maviray/pdf/issues/288): a child that needs more width than it has, such as a text whose first character is wider, or a row, a table or a wrap of fixed widths, doesn't fit, so the element moves to the next page. An upright element has the same width on every page, so there it throws (L-04). A turned one has the height that is left on the page as its width, and the next page has more. Where no page has enough, the error names the child and what it needs, unless an element around it has an error of its own, such as a `ShrinkToFit`, or a column in a header. In the narrower space in which a column is asked again, the column moves the whole item on, as it did (L-06). With room for a character and not for the word, the word is still cut (T-09): the element can't tell the end of a page from a low box. A `MinHeight` around it moves it on.*

### TR-04 Scale and flip

- **`Scale(x, y)`** draws its child `x` times as wide and `y` times as tall. The child is measured in the available size divided by the factors, and the element's size is the child's multiplied by them. Its fit and splitting are the child's, so a scaled table still splits across pages. `Scale(factor)` is `Scale(factor, factor)`.
- **`FlipHorizontal()`** mirrors its child left to right in the box it is drawn in, and **`FlipVertical()`** top to bottom. Its layout is its child's. The library adds nothing to how mirrored text copies out: each viewer copies it as it reads its glyphs, and the viewer check records what each copies. *The author's call, after the builder check.*

### TR-05 ShrinkToFit

- **The scale:** the child is drawn at the largest scale, at most 1, at which it fits in full when measured in the available size divided by the scale. The scale is 1 or a multiple of 1/1024, found by bisection, so the same content gets the same scale everywhere.
- **Its size** is the child's at that scale, multiplied by the scale. It never splits.
- **Where no scale fits,** down to 1/1024, it is `Fit.None` and moves to the next page. On a page where it could never fit, it throws `LayoutException`, naming its path, as content that never fits does (L-04). Content with a page break inside is such a child.
- **It shrinks into the space it is given.** In an open column, that is what is left of the page, so near a page's foot the child is drawn small rather than moved on. It is meant for a box of a known size, such as one set by `Height` or `AspectRatio`, and a `RequireSpace` around it moves it on when too little is left. *The author's call, after the builder check.*

*Amended on 2027-01-01, by [#281](https://github.com/Maviray/pdf/issues/281): at the size it measured, the element finds a scale again, as L-03 asks, because an alignment, a row and a column draw it there. Where the child doesn't fit in that size at 1/1024, as a box of a ratio with a padding around it doesn't, the element is as large as both scales need, or else as the whole space. In an unbounded width or height it then takes the size at 1/1024, and is `Fit.None` where no other scale fits in that. A child that throws at a scale, as a row whose widths need more than the space, doesn't fit there. Where it throws at 1/1024 too, its error is the one at full size. A row draws its items at its own height, and where no scale fits there, the element is drawn in the size it took. Where none fits in that either, it throws. Each scale is tried on a page context of its own, as `Columns` draws its trials (FL-01), and what is found in a space is kept until the element is drawn or reset. Before, a row wider than the space failed the document, and a child without a scale at its own size was drawn there at full size: outside its box, or with a part of it lost without an error.*

*Amended on 2027-01-02, by [#286](https://github.com/Maviray/pdf/issues/286): in a space between the size it gave and the space that it searched last on the page, the element keeps its scale and its size. It is wider only where it was asked in an unbounded width, and a row with a `Flex` item in it takes the width that it gets now. Where the content doesn't fit there at that scale, or is higher than it was, the element looks for its scale again. The scales that fit can have gaps between them, as the lines of a text with an element in a line are others at each scale, and a `ShrinkToFit` inside takes the space that it gets. So a search in a narrower space could end at another scale. Before, a column under an alignment or in an `Auto` item drew the element higher than it had measured, and the item below it was lost without an error.*

*Corrected on 2027-01-02, with [#288](https://github.com/Maviray/pdf/issues/288): a `RequireSpace` around it doesn't move it on, because that moves only content that splits (TB-07), and a `ShrinkToFit` fits in full wherever it finds a scale. A `MinHeight` does.*

### TR-06 AspectRatio

- **The box:** `AspectRatio(ratio)` gives its child a box `ratio` times as wide as it is tall: the available width, and the height that gives the ratio. In an unbounded width, it takes the available height, and the width that gives the ratio. With both unbounded, it throws `LayoutException`, naming its path.
- **Where that height isn't available,** it is `Fit.None` and moves to the next page. On a page where it could never fit, it throws `LayoutException`, as content that never fits does (L-04).
- **The child** gets the box as `Width(w).Height(h)` would give it, with the box's sides (L-06).

### DC-01 Rounded corners

- **Its reach:** `CornerRadius(radius)` rounds:
  - the chain of `Border` and `Background` elements directly inside it, one directly inside another, down to the first element that is neither;
  - a `Shadow` directly around it (DC-02).
- **Each box's corners:**
  - the outermost box in the chain takes `radius`;
  - a box inside borders takes, at each corner, `radius` less the widths of the bands outside it, horizontally and vertically, and at least 0, as CSS's inner radii do;
  - radii that add up to more than a side are made smaller in proportion, as in CSS, so corners never overlap.
- **A rounded border's bands** fill the area between its box's rounded outline and its child's. So a band of width 0 tapers to nothing at the corner, as in CSS.
- **The clip:** the first element below the chain, and everything it draws, is clipped to its box's rounded outline. With no border or background in the chain, the child is clipped to its box, rounded by `radius`. So a photo inside a `CornerRadius` gets rounded corners.
- **On every page part:** each part is rounded at all four corners, as a border draws all four bands on each part (L-06).
- **A link's area** isn't clipped. An annotation can't be, so a link in a corner stays clickable there.
- **A radius of 0** changes nothing, and writes nothing.

### DC-02 Shadows

- **The shape** `Shadow(color, blur, offsetX, offsetY, spread, opacity)` draws under its child is:
  - the box the child is drawn in on each page part, as a border's box is (L-06). Under a `Border` or `Background` that doesn't stretch, directly inside the shadow or inside its `CornerRadius`, the box is only as tall as that element. *Amended on 2026-12-15, in P3.19's review: as first built, the shape filled a taller cell under a short card.*
  - rounded as a `CornerRadius` directly inside the shadow rounds it;
  - moved by the offsets, right and down;
  - grown by `spread` on every side, or shrunk where `spread` is negative, with its radius growing or shrinking alike, at least 0. A shape shrunk to nothing draws nothing.
- **The blur** is CSS's `box-shadow` blur: a Gaussian blur with a standard deviation of `blur / 2`. The colour is `color` at `opacity`.
- **It takes no space.** The layout is the child's. The shadow is drawn before the child, so the child's background and content cover it. It may reach past the box, onto neighbours and past the page's edge.
- **A blur of 0** draws the shape as a vector fill, in the colour at the opacity.
- **A blur above 0** draws the shape through a greyscale mask:
  - the mask covers the shape and three standard deviations around it;
  - three box blurs, in integers, stand for the Gaussian, as is usual, within a few percent of it;
  - its resolution is fixed by the plan: fine enough that its steps don't show in the approved renders, at 144 dpi, or in a viewer at 400%;
  - it is written Flate-compressed, as an image's soft mask (IM-06) or an extended graphics state's. Masks with the same pixels are written once, as images are (IM-07).
- **Transparency:** a page with a shadow gets the transparency group in RGB that a page with opacity gets (VG-03).

### PG-01 Page layers

- **The layers:** `PageBuilder.Background()` and `PageBuilder.Foreground()` return containers that cover the whole page, from edge to edge, margins included, on every page of the set.
- **They fit in full,** as a header must (L-04): each is measured at the page's size, and one that doesn't fit in full throws `LayoutException`, naming its path. Each is reset after a page, so it repeats, and a `ShowWhen` or a page component inside picks its pages, as in a header (CO-03, CO-05).
- **The order on the page:**
  1. the page's colour, from `Background(Color)`;
  2. the background layer;
  3. the header, the content and the footer;
  4. the foreground layer.

  So a watermark in the foreground lies over the text, and one in the background under it.
- **They take no space** from the header, the content or the footer.

### PG-02 Pages as tall as their content

- **The maximum:** `AutoHeight()` makes the height of the page set's size a maximum.
- **Each page is as tall as it needs:** its top margin, header, content, footer and bottom margin, at least 3 pt, or the maximum where that is lower.
  - The header and footer are measured as today.
  - The content is measured in the height that the maximum leaves it, and drawn in the height it measured.
  - The footer follows the content, and the page layers are measured at the page's own size (PG-01).
  - **A page layer that doesn't fit** in the height the rest gives the page grows it, to the height the layer takes on a page of the maximum height. A layer that fits leaves the page as it is, even one that takes all the height it is given. The footer stays at the page's foot. A layer that doesn't fit even at the maximum throws, as PG-01 has it.
- **Content that goes on to the next page** leaves a page as tall as what it holds, at most the maximum, whatever makes it go on: the maximum, a `PageBreak`, or a block that moves on whole. The next page is again as tall as it needs. So a receipt that a `PageBreak` splits into a merchant's copy and a customer's copy gives two short pages. *The author's call, after the builder check.*
- **Content that takes all the height it is given** makes its page as tall as the maximum.
- **Each page's `/MediaBox`** is its own size. PDF/A's limits are checked on the maximum, as on a page set's size today. Without a `Size`, the maximum is A4's height.
- **No pass is added.** A page's height comes from its own measuring, in the pass that draws it.

*Amended on 2026-12-16, in P3.20's review: a page layer grows a page that is too short for it. Before, a layer had to fit the height the content gave the page, so this spec's own receipt, whose watermark is 65 pt tall, threw on a copy of one or two lines, and worked from three.*

*Amended on 2026-12-16, after P3.20's review: a maximum lower than 3 pt is every page's height, as P3.20's plan ruled (ruling 3). Before, this section said only "at least 3 pt".*

### FL-01 Columns

- **The columns:** `Columns(count, gap)` lays its child out in `count` columns side by side, `gap` apart. Each is `(width − gap × (count − 1)) / count` wide.
- **Filling:** the child fills the first column from the top, then the second, and so on. What doesn't fit the last column goes on in the first column of the next page.
- **Each column is a page to the child:** it is measured and drawn in each column's size in turn. So a `PageBreak` inside ends a column, and a `KeepTogether` that doesn't fit moves to the next column. A column after the first starts empty, as a page does, so what can't be kept together there splits there, as at the top of a page (TB-08, TB-12).
- **Its size** is the available width, and the height of its tallest column.
- **Its fit:**
  - `Full` when the child finishes in the columns;
  - `Partial` when part of it is drawn;
  - `None` when nothing fits in the first column.
- **Measuring** (approach A above). To say how far the child gets in this page's columns without moving it, `Columns`:
  1. resets the child;
  2. draws it again to where it stood, onto a canvas that draws nothing and a page context that records nothing;
  3. tries this page's columns in the same way;
  4. resets and draws it again, to leave it where it stood.

  The result is kept for the page and the size, so measuring again costs nothing. Tallies, sections, headings and links are recorded by the real draw only.
- **Limits:**
  - in an unbounded width, it throws `LayoutException`, naming its path;
  - a width that leaves a column no room is `Fit.None`, as a padding's is (L-06);
  - one column lays its child out as the child alone would.
- **On a page with `AutoHeight`,** the content is measured in the height the maximum leaves (PG-02), so the child fills the first column up to it, and the other columns stay empty. Columns belong on pages of a fixed height. *The author's call, after the builder check.*

*Amended on 2026-12-16, after P3.21's review: what can't be kept together splits at the top of a column after the first. Before, P3.21's plan ended the page's columns there (ruling 8), so a `KeepTogether` taller than a column moved to the next page and left the page's later columns empty, and nested columns left more of the page empty.*

### FL-02 Wrap

- **The items** are placed left to right, `horizontal` spacing apart, as words are placed in a line. An item that doesn't fit the rest of the line starts the next line, `vertical` spacing below the line above. A line holds at least one item. The spacings are 0 unless set. Spacing goes only between two items that both take width: an item with no width, such as an empty one or one a `ShowWhen` hides, takes none, as a `Column` gives none to an item with no height. In the same way, `vertical` spacing goes only between two lines that both take height: a line with no height, such as one of items a `ShowWhen` hides whose width is set outside it, takes none, and stands at the end of the line above.
- **An item is measured as an inline element is** (IE-01):
  - at an unbounded width, for its own width, or at the wrap's width where that is less;
  - with an unbounded height;
  - in full. One that doesn't measure in full throws `LayoutException`, naming its path.

  An empty item is a box of 0 by 0.
- **A line's place:**
  - `AlignLeft()`, the default, `AlignCenter()` and `AlignRight()` place each line's items in the wrap's width;
  - `Justify()` spreads each line's spare width evenly between its items that take width, except on the wrap's last line, and on a line with fewer than two such items, which are aligned left.
- **An item's place in its line:** `AlignTop()`, the default, `AlignMiddle()` and `AlignBottom()` place each item in its line's height, which is its tallest item's.
- **Across pages:**
  - a line that doesn't fit moves to the next page whole, and the spacing above it isn't carried to the top of the page;
  - the wrap is `Partial` when some lines fit, and `None` when its first line doesn't;
  - a line too tall for an empty page throws `LayoutException`, as content that never fits does (L-04).
- **Its size** is the available width when that is bounded, and otherwise its widest line's width. Its height is its lines' and the spacing between them. A wrap with no items is `Full` and 0 tall.
- **Paths:** an item's path is the wrap's, then `Item n`, counted from 1.

*Amended on 2026-12-16, in P3.22's plan: an item with no width takes no spacing. Before, an empty or hidden item was placed as any other, with the spacing on both sides, so a hidden item left a double gap.*

*Amended on 2026-12-16, after P3.22's review: a line with no height takes no spacing. Before, it took the spacing above it and gave it below, so a line of hidden items left a double gap. The `Justify()` bullet now says "the wrap's last line", which is what it meant: the last line of a page the wrap goes on from is spread as any other.*

*Amended on 2027-01-01, by [#285](https://github.com/Maviray/pdf/issues/285): an item is drawn as IE-01's amendment of the same day says. Before, an item that was a column with a turned wrap above another item lost what was below the turned one, without an error.*

### MN-01 Content hidden inside a heading, section, tally or link

- **The rule:** a `Heading`, `Section` or `Tally` whose content a `ShowWhen` hides on a page records nothing on that page (BK-01, LK-01, CO-06), and a link over hidden content makes no area and reports no target (LK-02, LK-03). Today the `ShowWhen` counts only right inside it.
- **Links share the rule,** so they widen with the other three. *The author's call, after the builder check.*
- **From 0.10.0,** it counts at any depth reached through elements that hold one child:
  - padding, alignment, the size limits, borders, backgrounds, default text styles, `KeepTogether`, `RequireSpace`, links, sections, headings and tallies;
  - this release's transformations, `CornerRadius`, `Shadow` and `Columns`.
- **Where the search stops:** elements with several children (Column, Row, Table, Layers, Text and Wrap) end it, because their other children may show.
- **This answers #135's first minor:** `Heading("Hidden").Padding(5).ShowWhen(_ => false)` makes no bookmark.

### MN-02 The outline

- **Linear time:** `OutlineWriter` finds each item's place among its siblings in constant time, so the outline takes time in proportion to the headings, not to their square. Its bytes don't change.
- **A new test** checks every entry's `/Parent`, `/Prev`, `/Next`, `/First`, `/Last` and `/Count` against the headings' levels.

### MN-03 Tests that were missing

- **Line breaks in a title:** `LineBreaksInATitleAreSpaces` covers CR, CR LF, U+0085, U+2028 and U+2029. `ReplaceLineEndings` already turns them into spaces.
- **A large PNG with a bad zlib header,** with more rows than the bound allows, fails as "isn't zlib data". So moving the row bound above the header's check fails a test (#131).

### RG-01 What doesn't change

- **A document that uses none of the new names** is written as in 0.9.0, byte for byte, and runs the passes it runs in 0.9.0. The one exception is MN-01's rule, which changes only a document whose `ShowWhen` hides content one element or more inside a heading, section, tally or link.
- **The gate files:** the ten gate files, the navigation sampler and the paragraph sampler use none of it, so they keep the hashes 0.9.0's release recorded, and their approved renders. Each work item's log records the comparison.
- **The benchmarks:** the scenarios don't change, and the allocation guard keeps its ceilings.

### RG-02 The 0.10.0 gate

**A layout sampler,** in PDF/A-2b, on A5 pages, covers:
- **Transformations:**
  - a rotated block that holds a link and a heading;
  - a table whose column headings are turned;
  - a scaled table that splits over a page break;
  - both flips, and a move;
  - a long text shrunk to fit a fixed box;
  - an image in an aspect-ratio box.
- **Decorations:**
  - cards with rounded borders and backgrounds, one with borders of different widths, and one whose corners clip a photo;
  - shadows with a blur of 0 and above, with offsets, spread and opacity, one around a rounded card.
- **Pages:**
  - a page set with a background layer across the margins and a foreground watermark, on every page;
  - a set of receipt pages with `AutoHeight`: one shorter than its maximum, and content that runs past the maximum onto a second page.
- **Flows:**
  - text in two and three columns, over a page break, holding a heading and a section;
  - tags in a wrap, in each alignment and justified, over a page break.

It passes when:
- qpdf and veraPDF pass it;
- read back from the file:
  - each transformed drawing's matrix is the one its element gives, within 0.001;
  - the rotated link's `/QuadPoints` are its rotated area, and its `/Rect` is their bounding box, within 0.5 pt;
  - the bookmark of the rotated heading leads to its transformed top, within 0.5 pt;
  - each `AutoHeight` page's height is its content's, within 0.5 pt, and none is above the maximum;
  - the columns' text copies out column by column, in order, with no word lost or repeated, from pdftotext and PDFium, and each column's lines start at its left edge, within 0.5 pt;
  - each wrapped item's box stands where its line and alignment put it, within 0.5 pt;
  - each shadow's mask has the size and resolution that the plan gives;
- the sampler's SHA-256 is the same on Windows and Linux;
- the only diagnostics are those it sets out to raise;
- its renders match the approved ones.

**Also:**
- every other gate document keeps its hash and renders (RG-01);
- the error cases of NA-01, TR-03, TR-05, TR-06, PG-01, FL-01 and FL-02 have tests;
- the viewer check gains the layout sampler: how each viewer shows the shadows and the rounded clips, where the rotated link is clickable, and what it copies of mirrored text, in Acrobat, Chrome and Firefox.

### RG-03 Documentation and delivery

This spec, the release index and the design document's amendments ship in one docs pull request. The amendments (draft v0.17):
- **Public API design:** a principle for layout, with NA-01's names.
- **Layout engine:** the element catalogue gains the transformations, `CornerRadius` and `Shadow`, `Columns` and `Wrap`, and the page structure gains the page layers and `AutoHeight`.
- **Images and vector graphics:** shadows, blurred through a greyscale mask.

When 0.10.0 is released, the README's status names the transformations, rounded corners and shadows, page layers and growing pages, columns and wraps.

## Work items

They run in order. The minors go first, as they touch none of the new code. The renders are approved once, in the gate.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P3.17** Review minors | MN-01 to MN-03 | A hidden `ShowWhen` through each kind of single-child element, for headings, sections, tallies and links; the search stopping at several children; the outline's links; the title's line breaks; the large PNG | The suite passes, and every gate file keeps its hash |
| **P3.18** Transformations | NA-01's transformations; TR-01 to TR-06 | Each matrix; no transform for an identity; areas, destinations and bookmarks through nested transforms, on every canvas; quarter turns' layout and errors; a scaled split; the shrink's search; aspect boxes and their errors | The suite passes, and every gate file keeps its hash |
| **P3.19** Corners and shadows | NA-01's `CornerRadius` and `Shadow`; DC-01, DC-02 | Inner radii; radii made smaller in proportion; tapering bands; clips on every page part; the shadow's shape, offsets and spread; the mask's pixels; one mask for equal shadows; the same bytes on both platforms; PDF/A | The suite passes, and every gate file keeps its hash |
| **P3.20** Page layers and growing pages | NA-01's `Background()`, `Foreground()` and `AutoHeight`; PG-01, PG-02 | The order on the page; layers that don't fit; repetition and page conditions; page heights, the minimum, the maximum and content that runs past it; PDF/A | The suite passes, and every gate file keeps its hash |
| **P3.21** Columns | NA-01's `Columns`; FL-01 | Filling; page breaks and keep-together inside; splitting across pages; tallies, sections, headings and links recorded once; the unbounded width; the time a 50-page flow takes, recorded | The suite passes, and every gate file keeps its hash |
| **P3.22** Wrap | NA-01's `Wrap` and `WrapBuilder`; FL-02 | Lines; each alignment; justification; spacing; page breaks; item errors and paths | The suite passes, and every gate file keeps its hash |
| **P3.23** 0.10.0 gate | RG-01, RG-02 | The layout sampler and its renders | All of RG-02 passes in CI |

## Risks

- **Columns' cost** grows with the square of the pages they fill, since each page draws the content again from its start (FL-01). P3.21 measures a 50-page flow and records it. If it is too slow, a later release can keep the content's state between pages instead.
- **Viewers and `/QuadPoints`.** A viewer that ignores them makes the whole bounding box of a rotated link clickable. The viewer check records what each viewer does.
- **Soft masks** are drawn a little differently by each renderer. The approved renders pin poppler's and PDFium's, and the viewer check records the others.
- **A large blurred shadow** makes a large mask. The plan fixes the resolution and records the sizes of the gate's masks.
- **Transforms reach every canvas.** The link, bounds, place and null canvases each keep their areas in page space. 0.8.0's navigation tests run again inside transforms.
- **Pages of different heights in one set.** Page components and page conditions see each page as before, and the conformance rules check the maximum.

## Left to the builder

- Internal type and member names, how a transform is held, and how the canvases compose transforms.
- The cache that keeps a page's columns measured, within FL-01.
- The mask's resolution, how its shape's edge is smoothed, whether it is cut into nine pieces so its middle is a plain fill, and which soft mask writes it, within DC-02.
- The layout sampler's content, within RG-02.
- The exact wording of messages, which plans pin in tests.
