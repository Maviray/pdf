# P3.15 Inline elements: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** any element can stand in a text's line as a word does, aligned to the line's baseline, middle or top.

**Architecture:**
- **In the text,** an inline element is a span of one U+FFFC, an `InlineSpan`, so UAX #14 breaks around it as it does around an object. Its cluster draws no glyph and is as wide as the element's box. On a line, its run is a run with no glyphs at the box's left edge.
- **Its box** is measured by the Text element, at the text's width and an unbounded height, on each page it lays out. The sizes enter the prepared text, which is prepared again when one changes, as it is when a page number does.
- **Its extent** joins the line's height by its alignment. The Text element draws each element of a line it draws, at the box's top-left.
- **A text without inline elements** holds no new value: nothing changes for it but one null reference on its element and one on its node (RG-01).

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler and PDFium for the documents; veraPDF for PDF/A.

**Spec:** [P3 Hyphenation, paragraphs and spans](../specs/2026-12-08-p3-hyphenation-paragraphs-spans-design.md):
- NA-01's `Inline` and `InlineAlignment`;
- IE-01;
- RG-01.

Work item [#155](https://github.com/Maviray/pdf/issues/155). Branch `feature/155-inline-elements`, cut from `develop` at `77b081c`, the merge of [#169](https://github.com/Maviray/pdf/pull/169). Worktree `scratchpad/w155`.

## Global Constraints

- **Nothing changes for a document that uses none of the new names** (RG-01). A text without an inline element prepares, fills, measures and draws as 0.8.0 does. The ten gate files and the navigation sampler keep their SHA-256 values, which are 0.8.0's gate's: P3.6's list, and `31658a95…` for the sampler.
- **An inline element is one unbreakable box** (non-goal): no break inside it. It takes no decoration or background of the text (non-goal): an element styles itself.
- **A PDF/A-2b or PDF/A-3b document that uses it passes veraPDF** (goal 7).
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs on every public member;
  - `PublicApi.txt` lists the public API;
  - every source stays ASCII: U+FFFC is written `\uFFFC`, by script, since the editing tools turn a typed escape into the character;
  - clean-room.

  Each task ends with one commit, `#155 <summary>`, and the records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to this worktree. The baseline on `77b081c`, in Release, passes 3,257 of 3,257.

## Rulings made while planning

These were measured on a throwaway copy of `77b081c`.

1. **How the element sits in the text.**
   - **Its span** is an `InlineSpan`: a `TextSpan` of one U+FFFC, which holds the element's index in the text, its alignment and its box's size. `TextSpan` is unsealed for it.
   - **Breaks come from UAX #14,** which gives U+FFFC class CB: a break before and after it (LB20), unless an earlier rule keeps it. Measured on `BreakOpportunities.Find`:
     - `ab`, U+FFFC, `cd` breaks on both sides of it, and so does a digit on each side;
     - two of them break between each other;
     - no break before a full stop or comma after it (LB13), after `(` or before `)` (LB14, LB13), beside U+00A0 or U+2060 (LB12, LB11), or after U+201E (LB19).

     So "a break is allowed before and after it" (IE-01) holds where UAX #14 allows one, and a full stop or closing bracket stays on its line.
   - **Its cluster:** a mark after U+FFFC joins its cluster (GB9, measured). So preparation starts a cluster at each inline span's start and end, and the box is always one cluster. The mark draws after it, with no break before it.
   - **It has no glyph,** so nothing of the text copies out for it, and it is never missing, kerned, ligated or hyphenated.
   - **In filling, it is a drawn cluster** as wide as its box, of a new `ClusterKind.Inline`:
     - it has no letter spacing and no kerning;
     - it is a word, not a stretchable space, for justification (TX-02);
     - the cluster before it keeps its own letter spacing, as before any drawn cluster.
   - **On a line,** its run is a `GlyphRun` of its span with no glyphs, whose `X` is the box's left edge. `PdfCanvas.DrawTextLine` already skips a run with no glyphs, and the reports and `Holds` count glyphs, so `TextLine` and `TextLayout` gain no member.
   - **The allocation guard, measured:**
     - a field on `Paragraph`, `TextLayout` and two on `PreparedParagraph`, with one on `TextElement`, would cost the table scenario 1.6 MB a run (0.5%);
     - one null reference on `TextElement` costs it 176,072 bytes, and one on `TextNode` 176,048 (0.05% each);
     - the report and the catalogue move by about 10,000 bytes between runs of one build.

     So only those two are added, each null for a text without inline elements. The table would use 92.5% of its ceiling, from 92.4%.
2. **The box's size.**
   - **Each layout of the text** measures its inline elements at the text's width (the width it fills at) and an unbounded height, with the page's context, from the cursor on. An element before the cursor was drawn, and keeps the size it was drawn at.
   - **An answer other than `Full` throws `LayoutException`** naming the measurement's source, whose path runs through `Inline n`: `an inline element must fit in full, because it is set in a line whole. The space is 200 × ∞ pt, and it needs 250 × 10 pt.` The last clause comes only with a needed size, as in the header's message. An element wider than the text measures `None` at its width (L-03), so this one check covers both of IE-01's cases. `LayoutEngine`'s private `Needs` moves to `LayoutErrors`, so both messages share it.
   - **The sizes are part of the prepared text:**
     - it is prepared again when a box's size changes, as when a page number changes, and the fill caches are cleared with it;
     - the sizes are read back from its `InlineSpan`s, so `PreparedText` gains no member;
     - an element of a fixed size, such as an image with a width and a height, never prepares the text again;
     - an element whose size follows the width prepares it at each width a Row measures it at.

     So each page's lines use the sizes measured on that page (the spec's "left to the builder").
3. **The inline span's style.**
   - **The span needs fonts and a size,** for the ellipsis a line limit may draw after the box, and for `Middle`'s x-height. They are those of the span before it, else of the text's first span. A text with no span takes its own style, so its family must be registered, as for any text.
   - **The style keeps the font, its fallbacks and the size, and nothing else:** no decoration, link, background, letter spacing, kerning, ligatures, script or hyphenation. So an underline stops before the box and starts again after it.
   - **Its paint is that span's,** with no background, and no face substitution is reported for it.
4. **Alignment and the line's height.** With `h` the box's height, `x` the span's x-height and `A` and `B` the line's other extents above and below its baseline:

   | Alignment | Above the baseline | Below it | The box's top, from the line's top |
   | --- | --- | --- | --- |
   | `Baseline` | `h` | 0 | baseline − `h` |
   | `Middle` | `h`/2 + `x`/2 | `h`/2 − `x`/2 | baseline − `x`/2 − `h`/2 |
   | `Top` | none | `B` becomes max(`B`, `h` − `A`) | 0 |

   - **`Top`** is applied after the line's other extents. On a line with nothing else, `A` is 0, so the box's top is the baseline.
   - **The x-height** is the font's `OS/2.sxHeight`, from version 2, at the span's size: its `Size`, not its glyph size, so a superscript before a box doesn't move it. A font without one, or with 0 or less, takes 0.5 em, as CSS's `ex` unit does.
   - **The fonts, measured:**
     - Noto Sans Regular and Italic: 536 of 1,000, Bold and Bold Italic 546, in `OS/2` version 4;
     - DejaVu Sans: `OS/2` version 1, so 0.5 em;
     - the test font builder: 500 of 1,000, from version 2. At size 10, the layout test font's x-height is 5 pt and its line is 8 pt above the baseline and 2 below.
   - **`TrueTypeFont.XHeight`** is read as `CapHeight` is, from offset 86.
5. **Drawing.**
   - **`TextElement` adopts each element in a `Slot` named `Inline n`,** from 1.
   - **It draws each line's elements after the line's text,** each at (its run's `X`, the line's `Top` plus the box's top), at the box's size, with the page's context.
   - **What a page doesn't take isn't drawn there.** An element in text a line limit drops is never drawn.
   - **`Reset` resets the elements,** and `ShowsPageCount` asks them too.
6. **A line too wide.**
   - **An element that fits the text's width can still overflow** a first line shortened by an indent, or a last line with an ellipsis.
   - **The overflow message then names it:** `Inline 1 is 190 pt wide after a first-line indent of 20 pt, and the space is 200 pt.`, and `Inline 1 and the ellipsis after it are 205 pt wide and the space is 200 pt.`
7. **The builder.**
   - **`Inline(alignment)`** returns the element's `ContainerSlot`:
     - an undefined alignment throws `ArgumentOutOfRangeException` with `alignment` and `An inline alignment must be Baseline, Middle or Top.`;
     - after the text is built, `InvalidOperationException`, as `Orphans` does.
   - **`TextNode` keeps each element with the number of spans before it,** so the runs are built in call order. The elements are built with the text's `BuildContext`.
   - **An empty `Inline()`** builds an empty Column, a box of 0 by 0.
   - **The docs:**
     - `TextBuilder`'s summary names elements set in its lines;
     - `IContainer`'s names an element in a text's line among its places.

## Review Focus

1. **A Row's Auto item:** a text holding an inline text that wraps, measured at an infinite width, then at the width it gave, gives the same lines (Task 3).
2. **A header repeated on every page,** holding a text with an inline element: the element draws on every page (Task 3).
3. **An element in text a line limit drops** is never drawn (Task 3).
4. **A superscript before a `Middle` box:** the box takes the span's x-height at its size, unshifted (Task 3).
5. **A text of inline elements only** is as wide as its boxes, and takes its x-height from its own style (Task 3).

---

### Task 1: A box in a line

**Files:**
- Create:
  - `src/Maviray.Pdf/Fluent/InlineAlignment.cs`;
  - `src/Maviray.Pdf/Text/InlineSpan.cs`;
  - `tests/Maviray.Pdf.Tests/Text/InlineBoxTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Text/TextSpan.cs`, unsealed;
  - `src/Maviray.Pdf/Text/PreparedParagraph.cs` (`Prepare`, `ResolveCodePoints`, `FindClusters`, `MeasureSpans` and `Place`);
  - `src/Maviray.Pdf/Text/GlyphRun.cs`, its `X`'s doc;
  - `src/Maviray.Pdf/PublicApi.txt`.

**Interfaces:**
- Produces:
  - `public enum InlineAlignment { Baseline = 0, Middle = 1, Top = 2 }`, in `Maviray.Pdf`;
  - `internal sealed class InlineSpan : TextSpan`, in `Maviray.Pdf.Text`, made by `InlineSpan(SpanStyle style, int index, InlineAlignment alignment, double width, double height)`, with `Index`, `Alignment`, `Width` and `Height`. Its `Text` is U+FFFC.
  - Each inline span a line keeps has a `GlyphRun` with no glyphs at its box's left edge.

- [ ] **Step 1: the failing tests.** `InlineBoxTests`, at size 10 on the layout test font: a letter is 5 pt, a space 2.5 and a line 10. "A box" is an `InlineSpan` on the same style, set on the baseline, and 5 high unless said, so it leaves the line's height alone.
  - **`ABoxTakesItsWidthInTheLine`:** `ab`, a box 20 wide, `cd`, at width 100.
    - One line of `Width` 40.
    - Its runs are `ab` at x 0, the box's empty run at x 10, and `cd` at x 30.
  - **`ALineBreaksBeforeAndAfterABox`:** the same at width 25. Three lines: `ab`, the box alone, and `cd`. The second's `Start` is 2 and its `Length` 1.
  - **`UaxKeepsBracketsWithABox`:** `ab (`, a box 10 wide, `) cd`, at width 30. The lines are `ab `, then `(`, the box and `) `, with `Width` 20, then `cd`.
  - **`JustificationStretchesTheSpacesAroundABox`:** `aa `, a box 10 wide, ` bb cc dd`, justified at width 45.
    - The first line's `Stretch` is 10, shared by its two spaces.
    - The box's run is at x 17.5, and the line's last glyph ends at 45.
  - **`ABoxIsntLetterSpaced`:** with letter spacing 1, `ab`, a box 10 wide, `cd`.
    - The glyphs are at x 0, 6, 22 and 28, and the box's run at 12.
    - The `Width` is 33.
  - **`NothingOfTheTextIsDrawnForABox`:** the layout test font doesn't map U+FFFC. `Missing` is empty, and no run holds a glyph for U+FFFC.
  - **`AMarkAfterABoxIsAClusterOfItsOwn`:** a box, then U+0301 and `b`. `IsClusterStart(1)` is true, and the line holds the box and both.
  - **`TheNaturalWidthCountsABox`:** `ab`, a box 20 wide, `cd`, at positive infinity. The `Width` is 40.
  - **`ALimitDropsABoxWhole`:** `ab`, a box 20 wide, `cd ef`, a line feed, `gh`, limit 1, at width 40. The line is `ab` and three full stops, with `Width` 25, and no empty run.
  - **`AnEllipsisAfterABoxIsInItsSpan`:** `ab`, a box 5 wide, `cdefgh ij`, limit 1, at width 35. The line is `ab`, the box, and three full stops in a run of the box's span, at x 15.
  - **Expected:** the build fails on the missing types.
- [ ] **Step 2: implement:**
  - **`InlineSpan`** by ruling 1. Until Task 2, every box stands on the baseline: `h` above it and 0 below.
  - **`Prepare`:**
    - forces a cluster start at each inline span's start and end;
    - `ResolveCodePoints` gives its code point no glyph and no missing entry;
    - `FindClusters` makes its cluster `ClusterKind.Inline`, by ruling 1;
    - `MeasureSpans` gives its span the box's extent.
  - **`Place`** ends the current run at an inline cluster, adds the box's empty run, and moves on by the box's width.
  - **`InlineAlignment`'s XML docs:**
    - `Baseline`: the element's bottom stands on the line's baseline; the default.
    - `Middle`: the element's middle is half the x-height of the span before it above the baseline, or of the text's first span.
    - `Top`: the element's top is at the line's top.
  - **`PublicApi.txt`** gains the enum.
- [ ] **Step 3: the new tests pass, then mutants.** Restore and touch each mutant before the next. Each must turn a test red:
  - "an inline cluster as wide as nothing";
  - "an inline cluster letter-spaced";
  - "no cluster start after an inline span";
  - "an inline cluster a stretchable space, not a word".
- [ ] **Step 4: the suite passes,** in Release. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#155 set a box in a text's line`.

### Task 2: Alignments and the line's height

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Text/InlineAlignmentTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fonts/Os2Table.cs` and `Fonts/TrueTypeFont.cs`;
  - `src/Maviray.Pdf/Text/InlineSpan.cs` and `Text/PreparedParagraph.cs` (`MeasureSpans` and `BuildLine`);
  - `tests/Maviray.Pdf.Tests/Fonts/TestFontBuilder.cs` and `Fonts/TrueTypeFontTests.cs`.

**Interfaces:**
- Consumes: Task 1's `InlineSpan` and `InlineAlignment`.
- Produces:
  - `int? TrueTypeFont.XHeight`, `OS/2.sxHeight` from version 2, or null;
  - `double InlineSpan.XHeight`, in points, by ruling 4;
  - `double InlineSpan.TopIn(TextLine line)`, the box's top from the line's top, by ruling 4;
  - `TestFontBuilder.XHeight(short value)`, the `sxHeight` it writes from version 2, 500 by default.

- [ ] **Step 1: the failing tests.**
  - **`TrueTypeFontTests`:**
    - the builder's font has `XHeight` 500;
    - a font without `OS/2`, or with `OS/2` version 1, has null;
    - `NotoSansStyles` gains the x-height: 536, 546, 536 and 546;
    - DejaVu Sans has null.
  - **`InlineAlignmentTests`,** at size 10 on the layout test font, where the text's line is 8 above its baseline and 2 below, and the x-height is 5. Each text is `ab`, a box 10 wide, `cd`, unless said.
    - **`ABaselineBoxStandsOnTheBaseline`:**
      - 20 high: the line's `Height` is 22 and its `Baseline` 20, and the box's top is 0;
      - 4 high: `Height` 10, top 4.
    - **`AMiddleBoxIsCentredHalfTheXHeightAboveTheBaseline`:**
      - 20 high: `Height` 20, `Baseline` 12.5, top 0;
      - 4 high: `Height` 10, top 3.5.
    - **`TheXHeightIsTheSpansAtItsSize`:** the box's span at size 20, 4 high, `Middle`. Its top is 1.
    - **`TheXHeightIsReadFromTheFont`:** the box's span on a font of `XHeight(300)`, 4 high, `Middle`. Its top is 4.5.
    - **`WithoutAnXHeightAFontTakesHalfAnEm`:** a theory over a font of `XHeight(300)` with `OS/2` version 1, and one of `XHeight(0)`. The box's top is 3.5.
    - **`ATopBoxHangsFromTheLinesTop`:**
      - 20 high: `Height` 20, `Baseline` 8, top 0;
      - 6 high: `Height` 10, top 0.
    - **`ATopBoxAloneIsItsLine`:** the text is the box alone, 20 high, `Top`. `Height` 20, `Baseline` 0.
    - **`BoxesOfEachAlignmentShareALine`:** `ab`, then boxes 10 wide of 20 high on the baseline, 30 high at the top, and 4 high in the middle.
      - `Height` 30, `Baseline` 20;
      - the tops are 0, 0 and 15.5.
  - **Expected:** the build fails on the missing members.
- [ ] **Step 2: implement:**
  - **`XHeight`** as `CapHeight` is read, from offset 86.
  - **`InlineSpan`'s extent, `XHeight` and `TopIn`** by ruling 4.
  - **`BuildLine`** applies each `Top` box on the line after its other extents.
- [ ] **Step 3: the new tests pass, then mutants.** Restore and touch each mutant before the next. Each must turn a test red:
  - "a `Middle` box centred on the baseline";
  - "a `Top` box's extent below the baseline its whole height";
  - "the x-height at the span's glyph size";
  - "a missing x-height taken as 0".
- [ ] **Step 4: the suite passes,** in Release. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#155 align a box in its line`.

### Task 3: The element and the builder

**Files:**
- Create:
  - `src/Maviray.Pdf/Elements/TextInline.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/InlineElementTests.cs`;
  - `tests/Maviray.Pdf.Tests/Layout/MeasureProbe.cs`.
- Modify:
  - `src/Maviray.Pdf/Elements/TextElement.cs` and `Elements/TextRunKind.cs`;
  - `src/Maviray.Pdf/Layout/LayoutErrors.cs` and `Layout/LayoutEngine.cs`;
  - `src/Maviray.Pdf/Fluent/TextBuilder.cs`, `Fluent/Nodes/TextNode.cs` and `Fluent/IContainer.cs`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Fluent/TextBuilderTests.cs`.

**Interfaces:**
- Consumes: Task 1's `InlineSpan`; Task 2's `TopIn`.
- Produces:
  - `TextRunKind.Inline`;
  - `internal readonly record struct TextInline(Element Element, InlineAlignment Alignment)`, in `Maviray.Pdf.Elements`;
  - `TextElement`'s new last parameter `IReadOnlyList<TextInline>? inlines = null`, the elements of its `Inline` runs, in order;
  - `static string LayoutErrors.Needs(Measurement measurement)`;
  - `ContainerSlot TextNode.AddInline(InlineAlignment alignment)`;
  - `IContainer TextBuilder.Inline(InlineAlignment alignment = InlineAlignment.Baseline)`;
  - `MeasureProbe(string name, double width, double height)`, a test element of that size that records each space it is measured in.

- [ ] **Step 1: the failing tests.**
  - **`InlineElementTests`,** in Noto Sans at 10 pt with a line height of 1.2, as `ParagraphFeaturesTests` sets it. A block is a `FixedBlock`. Noto Sans's x-height at 10 pt is 5.36.
    - **`AnElementDrawsAtItsBox`:** `ab`, a block 20 by 20, `cd`, drawn at (495, 100).
      - The block's rectangle is at its run's `X`.
      - Its bottom is on the line's baseline.
      - `cd`'s run starts 20 further right.
    - **`AnElementIsMeasuredAtTheTextsWidth`:** a `MeasureProbe` in a text measured at (200, 100). Every space it saw is 200 by positive infinity.
    - **`AnElementThatDoesntFitInFullThrows`:** a `PageBreak`, at width 200. `LayoutException`, matching `^Page 1 > Text > Inline 1 > PageBreak: an inline element must fit in full, because it is set in a line whole\. The space is 200 × ∞ pt\.$`.
    - **`AnElementWiderThanTheTextThrows`:** a block 250 by 10, at width 200. The message matches `^Page 1 > Text > Inline 1 > Block: an inline element must fit in full, because it is set in a line whole\. The space is 200 × ∞ pt, and it needs 250 × 10 pt\.$`.
    - **`AnElementsPathRunsThroughItsText`:** with two elements, the second block's `Path` is `Text > Inline 2 > Block`.
    - **`AnElementOverflowingAnIndentThrows`:** a first-line indent of 20 and a block 190 by 10, at width 200. The message matches `^Page 1 > Text: Inline 1 is 190 pt wide after a first-line indent of 20 pt, and the space is 200 pt\.$`.
    - **`ALineTakesItsElementsToTheNextPage`:** `A1` to `A5`, one per line, with a `PageProbe` after `A5`, orphans and widows 1, on pages whose content is 36 high. The probe draws in the render pass on page 2 only.
    - **`EachPageSizesItsElements`:** `p`, an inline text of the page number, `q`. One element, measured at an infinite width on page 9 and then on page 10:
      - it is wider on page 10 by what the inline text gains;
      - drawn on page 10, `q`'s run starts after the inline text's width on that page.
    - **`ATextWithElementsKeepsTheContract`:** `ElementContract.Check` over a text of six lines, three of them with a block, at (495, 48), (495, 36) and (200, 100).
    - **`ShowsPageCountAsksItsElements`:** a text whose element is a `PageCountBlock` shows the page count, and not with `showsPageCount` false.
    - **`AMiddleBoxTakesTheSpanBeforeIt`:** `ab` at 20 pt, a block 10 by 4 in the middle, `cd` at 10 pt. The block's top is 10.72 / 2 + 2 above the baseline.
    - **`AFirstBoxTakesTheTextsFirstSpan`:** the block first, then `ab` at 20 pt. The same.
    - **`ASuperscriptBeforeAMiddleBoxGivesItsXHeightAtItsSize`** (Review Focus 4): superscript `ab` at 10 pt, then the block in the middle. Its top is 5.36 / 2 + 2 above the baseline.
    - **`ATextOfElementsOnlyTakesItsOwnStyle`** (Review Focus 5): the block alone, in the middle.
      - The text is 10 wide.
      - The block's top is 5.36 / 2 + 2 above the baseline.
    - **`AnAutoItemsTextKeepsItsLines`** (Review Focus 1): `ab `, an inline text `xx yy`, ` cd`. Measured at positive infinity it is `w` wide. Measured at (`w`, 100), it is `Full`, one line, the same height.
    - **`AHeadersElementsDrawOnEveryPage`** (Review Focus 2): a header text holding a `PageProbe`, over content that takes three pages. The probe draws on pages 1, 2 and 3 in the render pass.
    - **`AnElementInDroppedTextIsNeverDrawn`** (Review Focus 3): `A1`, a line feed, `A2`, then a `PageProbe`, with `MaxLines` 1. The probe never draws.
  - **`TextBuilderTests`:**
    - **`InlineSetsAnElementBetweenTheSpans`:** `ab`, then `Inline().Width(20).Height(10).Background(...)`, then `cd`. One rectangle, 20 by 10, at the end of `ab`'s run.
    - **`AnEmptyInlineIsAnEmptyBox`:** `ab`, `Inline()`, `cd`. `cd`'s run starts where `ab`'s ends.
    - **`InlineRefusesAnUndefinedAlignment`:** `(InlineAlignment)3` throws `ArgumentOutOfRangeException`, with `alignment` and the message of ruling 7.
    - `Inline` throws `InvalidOperationException` after building.
    - **`AnInlineElementsErrorNamesItsPath`:** a document whose inline text asks for an unregistered family throws `LayoutException` with `ElementPath` `Page 1 > Content > Text > Inline 1 > Text`.
  - **Expected:** the build fails on the missing members.
- [ ] **Step 2: implement:**
  - **`TextElement`:**
    - adopts the elements, measures them and prepares their spans, by rulings 2 and 3;
    - draws, resets and reports the page count by ruling 5;
    - names an element in the overflow message by ruling 6.
  - **`TextNode` and `TextBuilder.Inline`** by ruling 7. `LayoutEngine` uses `LayoutErrors.Needs`.
  - **`Inline`'s XML doc says:**
    - the element is set in the text where it is called, between the spans before and after it, as a word;
    - it is measured at the text's width with no limit on its height, and must fit in full;
    - a line may break before and after it, but never inside it, and spaces around it are the text's own;
    - it isn't hyphenated, letter-spaced, underlined, struck through or given a background;
    - justification stretches the spaces around it;
    - it draws on the page its line is drawn on;
    - nothing of the text copies out for it;
    - its path is the text's, then `Inline n`, counted from 1.
  - **The docs of `TextBuilder` and `IContainer`** by ruling 7, and `PublicApi.txt` gains the method.
- [ ] **Step 3: the new tests pass, then mutants.** Restore and touch each mutant before the next. Each must turn a test red:
  - "the elements measured at the text's available height";
  - "a `Partial` element accepted";
  - "`Reset` leaving the elements";
  - "the text not prepared again when a box's size changes".
- [ ] **Step 4: the suite passes,** in Release. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#155 set elements in a text's lines`.

### Task 4: The documents, RG-01 and the records

**Files:**
- Create:
  - `tests/Maviray.Pdf.Tests/Fluent/InlineElementDocumentTests.cs`;
  - `docs/releases/0.9.0/execution-logs/<date>-issue-155-inline-elements.md`, dated the day the work is done.
- Modify:
  - `tests/Maviray.Pdf.Tests/Fluent/ConformanceVeraPdfTests.cs`;
  - `docs/releases/0.9.0/README.md`, for the rows of #155, #154 and #168;
  - `docs/releases/0.9.0/execution-logs/2026-12-13-issue-154-paragraph-features.md`, for #167's CI-record run and merge.

**Interfaces:**
- Consumes: the public names of Tasks 1 and 3.

- [ ] **Step 1: the tests.** Documents are in Noto Sans at 12 pt, on pages 300 by 400 with margins of 20, written with `Deterministic()` and `Compression(CompressionLevel.NoCompression)`. The image is `rgb.jpg`, set 12 by 12. Each run has its own text matrix, which gives its left edge and its baseline, and the image's `cm` gives its box.
  - **`InlineElementDocumentTests`:**
    - **`ABaselineImageStandsOnTheBaseline`:** `ab`, the image, `cd`.
      - The image's bottom is the runs' baseline.
      - `cd`'s run starts at the image's right edge.
      - Both within 0.001.
    - **`AMiddleImageIsCentredOnHalfTheXHeight`:** the same, in the middle. The image's centre is 3.216 above the baseline, within 0.001.
    - **`NothingCopiesOutForAnElement`:** `Price `, the image, ` each`. In pdftotext's text and PDFium's, with runs of white space made one space, `Price each`, and no U+FFFC.
    - **`TextInAnElementCopiesOutAsItsOwn`:** `see `, a bordered inline text `note`, ` here`. Both copy `note` between `see` and `here`.
  - **`ConformanceVeraPdfTests.ADocumentWithInlineElementsPasses`:** a theory for PDF/A-2b and 3b, of a justified text over several lines with:
    - the image at a line's start;
    - a bordered inline text in the middle;
    - the image at the top.
  - **Expected:** they pass. They check Tasks 1 to 3 from the file, so no production code changes here. A failure is a finding for the task that owns it.
- [ ] **Step 2: RG-01.** Run the Release suite on `77b081c`, in the throwaway worktree, and on the branch, and compare every PDF both runs write. Expected:
  - the same, apart from the dates, IDs and XMP UUIDs that change with each run;
  - the theories that save every case under one name;
  - the new tests' PDFs.

  Every gate file and the sampler keep their hashes. Run the allocation guard on both, and record each scenario's change.
- [ ] **Step 3: the records:**
  - **The log:**
    - each task's red, green and mutants;
    - RG-01's comparison and the guard;
    - the rulings made while building.
  - **The release index:**
    - #155's row: in review, with the plan and the log;
    - #154's row: merged on 2026-12-14 in #167, as `3c16a18`, whose tree is `ae151f9`'s;
    - #168's row: merged on 2026-12-14 in #169, as `77b081c`, with the runs on its CI record and the first push to `develop`, which filled `develop`'s cache.
  - **The P3.14 log:** #167's CI-record run, `49136273011` on `ae151f9`, which passed on its second attempt after Maven Central refused the first with HTTP 429, and #167's merge.
  - **Later, in the pull request's CI-record commit:** its runs, and whether its first Build restored veraPDF and Mustang from `develop`'s cache. If it did, that is the first pull request to do so, and #168's row says so.
- [ ] **Step 4: the suite passes,** in Release, with every validator.
- [ ] **Step 5:** commit `#155 record the inline elements`.
