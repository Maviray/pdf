# P3.13 Span features: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a span can be superscript or subscript, have a background, and be underlined or struck through in five styles and a colour of its own.

**Architecture:**
- **A raised or lowered span** keeps its font size and gains a glyph size and a shift, both worked out once from its font's `OS/2` values. Its glyphs are measured and drawn at the glyph size, and its line makes room for it. Its decorations and background stay at its font size, on the line's baseline.
- **Line styles** ride on today's decoration rectangle. The layout records each decoration's style and makes room for double and wavy lines. The drawing side draws each style from the rectangle, in the line's own colour.
- **A background** is one more list on each line, measured as decorations are, and drawn before the line's text.
- **Nothing changes for a span that uses none of it:** the same sizes, extents, operators and bytes (RG-01).

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler and PDFium for the documents; veraPDF for PDF/A.

**Spec:** [P3 Hyphenation, paragraphs and spans](../specs/2026-12-08-p3-hyphenation-paragraphs-spans-design.md):
- NA-01's `Superscript`, `Subscript`, `BackgroundColor`, `TextLineStyle`, and the styled `Underline` and `Strikethrough`;
- SP-01, SP-02 and SP-03;
- RG-01.

Work item [#153](https://github.com/Maviray/pdf/issues/153). Branch `feature/153-span-features`, cut from `develop` at `917afdc`, the merge of [#163](https://github.com/Maviray/pdf/pull/163). Worktree `scratchpad/w153`.

## Global Constraints

- **Nothing changes for a document that uses none of the new names** (RG-01). A span that is neither raised nor lowered keeps its exact size and a shift of 0. A solid line in the text's colour draws exactly as 0.8.0's does. The ten gate files and the navigation sampler keep their SHA-256 values, which are 0.8.0's gate's: P3.6's list, and `31658a95…` for the sampler.
- **No raised or lowered span, wave or background overlaps the line above or below** (anti-goal).
- **A PDF/A-2b or PDF/A-3b document that uses all of it passes veraPDF** (goal 7).
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs on every public member;
  - `PublicApi.txt` lists the public API;
  - a test's source escapes every non-ASCII character;
  - clean-room.

  Each task ends with one commit, `#153 <summary>`, and the records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to this worktree. The baseline on `917afdc`, in Release, passes 3,099 of 3,099.

## Rulings made while planning

These were measured on a throwaway copy of `917afdc`, with the repository's fonts and hand-written PDFs rendered by poppler 26.09 and PDFium through pypdfium2.

1. **The fonts' values:**

   | Font | Units per em | Subscript size, offset | Superscript size, offset |
   | --- | --- | --- | --- |
   | Noto Sans (all four faces) | 1,000 | 600, 75 | 600, 350 |
   | DejaVu Sans (both faces) | 2,048 | 1,433, 286 | 1,433, 983 |

   - **So at 12 pt in Noto Sans,** a superscript is 7.2 pt, raised 4.2 pt, and a subscript is 7.2 pt, lowered 0.9 pt.
   - **Neither grows a Noto Sans line** at its normal line height. The fallback's subscript, 7.8 pt lowered 1.8 pt, grows one by 0.57 pt.
2. **What a raised or lowered span is:**
   - **`SpanStyle` keeps `Size`,** the size `FontSize` set, and gains `GlyphSize` and `Shift`, in points, `Shift` positive upward. Both come from the span's first font: its size value times `Size ÷ unitsPerEm`, and its offset likewise, raising or lowering.
   - **At `GlyphSize`:** every glyph's advance, the drawn hyphen, kerning and ligatures, for the span's first font and its fallbacks alike.
   - **The line's extent:** `FontLineMetrics.Extent(GlyphSize, LineHeight)`, with `Shift` added above and taken from below. So the extent is the smaller text's, moved, as SP-01's "the line makes room" asks.
   - **Drawing:** each run of the span at `GlyphSize`, on the line's baseline less `Shift`.
   - **Letter spacing** stays em times `Size`, as `LetterSpacing` is "a fraction of the font size".
   - **With neither,** `GlyphSize` is `Size` itself and `Shift` is 0, so every sum is the same double as before.
3. **A raised or lowered span's decorations and background** stay at its `Size`, on the line's baseline: today's rectangle, and SP-02's ascent and descent "at its size". So a line under, through or behind `x²` is one even line, as word processors draw it.
   - **The other reading,** moved and shrunk with the glyphs, would give `x²` a broken underline and a background in two heights.
   - **The cost if wrong:** an underlined superscript on its own has its line at the baseline.
4. **Unusual values:**
   - **The offsets count by their size.** OpenType gives both as positive, and a font that gives a negative one still raises its superscripts and lowers its subscripts.
   - **A size of 0 or less, or no `OS/2`,** takes the fallback for both values: 0.65 em, raised 0.35 em or lowered 0.15 em.
5. **Room for line styles.**
   - **Where each style reaches.** With the line's top edge `s` above the baseline and its thickness `t`:

     | Style | Its band, above the baseline |
     | --- | --- |
     | Solid, Dotted, Dashed | `s − t` to `s` |
     | Double underline | `s − 3t` to `s` |
     | Double strikethrough | `s − 2t` to `s + t` |
     | Wavy, either line | `s − 2t` to `s + t` |

   - **Double and wavy lines** add their band to the span's extent, as SP-03's "Room" asks. A solid, dotted or dashed line changes no line, as today (RG-01).
6. **Drawing each style,** in PDF space, from the decoration's left edge `x`, width `w`, thickness `t`, and centre `c`, which is its rectangle's middle:
   - **Solid:** today's filled rectangle.
   - **Double:** two filled rectangles of thickness `t`. An underline's second is `2t` below the first. A strikethrough's are `t` above and `t` below today's.
   - **Dotted:** in `q` and `Q`, a stroke of width `t`, round caps (`1 J`) and dash `[0 2t] 0 d`. It runs from `x + t/2` to `x + t/2 + n·2t + t`, with `n = max(0, ⌊(w − t) ÷ 2t⌋)`. So it ends in a gap, and every viewer draws its last dot.
   - **Dashed:** in `q` and `Q`, a stroke of width `t` and dash `[3t 2t] 0 d`, from `x` to `x + w`, with butt caps.
   - **Wavy:** in `q` and `Q`, clipped to `x`, `c − 2t`, `w`, `4t` (`re W n`), with a stroke of width `t`. From `(x, c)`, a cubic per half wavelength `3t`, to `(x + 3t, c)`, with both controls at `x + t` and `x + 2t`, `4t/3` above the centre and then below, by turns, rising first. It stops at the first that reaches `x + w`. A cubic with both controls at `h` peaks at `3h/4`, so the wave's amplitude is `t`.
   - **The order on a line:** backgrounds, then the glyph runs, then the decorations.
   - **Measured:** poppler and PDFium both draw these dots, dashes and waves, from a hand-written PDF at 600 dpi.
7. **Colours.** A new internal `SpanPaint` carries each span's text, underline and strikethrough colour, and from Task 3 its background. `DrawTextLine` takes paints instead of colours. A line with no colour of its own takes the text's colour, so a solid underline in the text's colour is drawn by the same call as today.
8. **How the style stores the values:**
   - **The script** is one value: none, superscript or subscript. `Superscript(true)` and `Subscript(true)` set theirs, and either one's `false` sets none.
   - **A background** is set or not, and when set it may be null, which removes an inherited one.
   - **A line's style and colour** are set together by `Underline(style, color)`, which also turns the line on, and they inherit together. A null colour means the text's colour, and it overrides an inherited colour. `Underline(bool)` sets only on or off. Strikethrough works the same way.
   - **An undefined `TextLineStyle`** throws `ArgumentOutOfRangeException` at the call, as `Weight` does for a weight out of range.
9. **Copy-out,** measured on hand-written PDFs with the same shifts:
   - **pdftotext** keeps `H2O`, `x2`, `CO2` and `Hinweis1` whole.
   - **PDFium** gives `x\r\n2`: it starts a new line at a raised character that doesn't overlap the letter before it, whether the raise is made by the text matrix or by `Ts`. It keeps `m2`, after other text, and `Hinweis1`. It keeps every subscript whole.
   - **The ruling:** SP-01's "copies out as its characters" is checked whole from pdftotext, and from PDFium with its line breaks removed. The log records PDFium's text as it is.
   - **For the gate:** RG-02 asks that every word copy out whole from PDFium too. The P3.16 plan decides how its sampler's superscripts meet that.

## Review Focus

1. **A raised span that falls back to another font for some characters** (TX-04): every run of the span is at its glyph size and shift (Task 1).
2. **A styled line or background on a span that wraps:** each line has its own, with its pattern starting at the run's left edge, and the space where the line breaks left out (Tasks 2 and 3).
3. **A justified line:** its dashes, dots, waves and backgrounds cover the stretched spaces (Tasks 2 and 3).
4. **A run of one letter:** its dots, dashes and wave stay inside it (Task 2).
5. **A hyphen drawn in a raised span,** at a soft hyphen or a hyphenation point: at the span's glyph size, and raised with it (Task 1).

---

### Task 1: Superscript and subscript

**Files:**
- Create: `src/Maviray.Pdf/Text/ScriptPosition.cs`; `tests/Maviray.Pdf.Tests/Text/ScriptTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fonts/Os2Table.cs` and `TrueTypeFont.cs`;
  - `src/Maviray.Pdf/Text/SpanStyle.cs`, `PreparedParagraph.cs` (lines 702, 709, 928 and 930), `GlyphKerning.cs:57` and `GlyphLigatures.cs:284`;
  - `src/Maviray.Pdf/Drawing/PdfCanvas.cs:143-144`;
  - `src/Maviray.Pdf/Fluent/TextStyle.cs` and `TextSpanBuilder.cs`;
  - `src/Maviray.Pdf/Elements/ResolvedTextStyle.cs` and `TextElement.cs:383`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Fonts/TestFontBuilder.cs` and `TrueTypeFontTests.cs`;
  - `tests/Maviray.Pdf.Tests/Text/KerningTests.cs` and `LigatureTests.cs`;
  - `tests/Maviray.Pdf.Tests/Drawing/PdfCanvasTests.cs` and `tests/Maviray.Pdf.Tests/Fluent/TextStyleTests.cs`.

**Interfaces:**
- Produces:
  - `internal enum ScriptPosition { None, Superscript, Subscript }`, in `Maviray.Pdf.Text`;
  - `TrueTypeFont.SubscriptSize`, `SubscriptOffset`, `SuperscriptSize` and `SuperscriptOffset`, each `int?`, null without `OS/2`;
  - `SpanStyle`'s new last parameter `ScriptPosition script = ScriptPosition.None`, and its properties `Script`, `GlyphSize` and `Shift`;
  - `TextStyle.Superscript(bool value = true)` and `Subscript(bool value = true)`, and the same on `TextSpanBuilder`;
  - `ResolvedTextStyle`'s new last parameter `ScriptPosition Script = ScriptPosition.None`;
  - `TestFontBuilder.Scripts(short subscriptSize, short subscriptOffset, short superscriptSize, short superscriptOffset)`, written at `OS/2` offsets 12, 16, 20 and 24; 0 by default.

- [ ] **Step 1: the failing tests.** The layout test font at size 10 has its baseline 8 pt below a 10 pt line, and a letter 5 pt wide. "The scripts font" is `LayoutTestFont.Create(b => b.Scripts(500, 200, 500, 500))`.
  - **`TrueTypeFontTests.ReadsTheScriptValues`:**
    - `Scripts(500, 200, 450, 500)` reads back as `SubscriptSize` 500, `SubscriptOffset` 200, `SuperscriptSize` 450 and `SuperscriptOffset` 500;
    - with `Without("OS/2")` all four are null;
    - Noto Sans Regular gives 600, 75, 600 and 350, in the same order.
  - **`ScriptTests`:**
    - **`ASuperscriptIsSmallerAndRaised`:** on the scripts font, superscript gives `GlyphSize` 5 and `Shift` 5, and subscript gives 5 and −2.
    - **`WithoutValuesTheFallbackApplies`:** a theory over the default builder, whose sizes are 0, and `Without("OS/2")`. Superscript gives 6.5 and 3.5, and subscript gives 6.5 and −1.5, within 1e-9.
    - **`ANegativeOffsetCountsByItsSize`:** `Scripts(500, -200, 500, -500)` gives `Shift` 5 and −2.
    - **`NeitherIsTheSpanAsBefore`:** `GlyphSize` equals `Size` exactly and `Shift` is 0. The line of `ab` is 10 high, with its baseline at 8.
    - **`ARaisedSpansGlyphsAreItsSize`:** `x` then superscript `ab`: the second run's `X` is 5, and the line's `Width` is 10.
    - **`TheLineMakesRoomAboveAndBelow`:**
      - `x` then superscript `2`: `Height` 11, `Baseline` 9;
      - `x` then subscript `2`: `Height` 11, `Baseline` 8;
      - on the fallback (default builder): superscript gives `Baseline` 8.7 and `Height` 10.7, and subscript gives `Baseline` 8 and `Height` 10.8.
    - **`ARaisedSpansHyphenIsItsSize`** (Review Focus 5): superscript `ab` U+00AD `cd`, filled so that it breaks at the soft hyphen. The first line's `Width` is 6.6: two letters of 2.5 and the hyphen's 320 units at 5 pt.
    - **`ADecorationOfARaisedSpanStaysAtItsSize`** (ruling 3): `x` then an underlined superscript `2`, on the scripts font. The `2`'s decoration has `Top` 10, which is the baseline 9 plus 1, and `Thickness` 0.5.
    - **`ARaisedSpanCanBeALink`** (SP-01): `x` then a linked superscript `2`, on the scripts font. The line's one link area is at `X` 5, 2.5 wide.
  - **`KerningTests.ARaisedSpanIsKernedAtItsGlyphSize`** and **`LigatureTests.ARaisedSpansLigatureIsItsGlyphSize`:** a superscript span at size 10 on each file's font, whose sizes fall back, places its glyphs at the same x positions as a plain span at 6.5.
  - **`PdfCanvasTests`:**
    - **`ARaisedRunIsDrawnAtItsSizeAboveTheBaseline`:** `x` then superscript `2` on the scripts font, drawn at (72, 100). The second run is set at `5 Tf`, with its `Tm` y at `PageHeight − (100 + 9 − 5)`. The first run is set at `10 Tf`, with its `Tm` y at `PageHeight − (100 + 9)`.
    - **`AFallbackRunOfARaisedSpanIsRaisedToo`** (Review Focus 1): a superscript span `aä` on the scripts font, whose `ä` comes from the fallback `LayoutTestFont.Create(b => b.Map('ä', LayoutTestFont.Letter))`. Both runs are at `5 Tf`, with the same raised `Tm` y.
  - **`TextStyleTests.AScriptIsOneValueInheritedAndUndone`:**
    - an inherited `Superscript()` resolves to `Superscript`;
    - a span's `Subscript()` over it resolves to `Subscript`;
    - a span's `Superscript(false)`, or its `Subscript(false)`, over it resolves to `None`;
    - `Superscript().Subscript()` resolves to `Subscript`;
    - `BuiltIn.Script` is `None`, and a resolved superscript isn't equal to `BuiltIn`.
  - **Expected:** the build fails on the missing members.
- [ ] **Step 2: implement:**
  - **`Os2Table`** reads `Int16`s at 12, 16, 20 and 24. Version 0's 78 bytes hold them.
  - **`SpanStyle`** works out `GlyphSize` and `Shift` by rulings 2 and 4.
  - **`PreparedParagraph`:**
    - lines 702, 709 and 928 measure at `GlyphSize`;
    - line 930 becomes the extent at `GlyphSize`, with `Shift` added above and taken from below.
  - **`GlyphKerning:57` and `GlyphLigatures:284`** scale by `GlyphSize`.
  - **`PdfCanvas`** sets the font at `GlyphSize`, and the `Tm` y at `page.Height - (_y + y + line.Baseline - style.Shift)`.
  - **The style:** by ruling 8. The XML docs say:
    - the text is set smaller and raised, or lowered, by the font's values, else 0.65 em, raised 0.35 em or lowered 0.15 em;
    - a later `Superscript` or `Subscript` replaces it, and `false` returns the text to the baseline;
    - the line grows to make room.
  - **`TextElement`** passes the resolved script to `SpanStyle`, and `PublicApi.txt` gains the four methods.
- [ ] **Step 3: the new tests pass, then mutants.** Restore and touch each mutant before the next. Each must turn a test red:
  - "the shift left out of the extent";
  - "glyphs measured at `Size`";
  - "the offsets' signs kept";
  - "`PdfCanvas` drawing at `Size`".
- [ ] **Step 4: the suite passes,** in Release. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#153 raise and lower spans`.

### Task 2: Underline and strikethrough styles

**Files:**
- Create: `src/Maviray.Pdf/Fluent/TextLineStyle.cs`; `src/Maviray.Pdf/Drawing/SpanPaint.cs`.
- Modify:
  - `src/Maviray.Pdf/Fluent/TextStyle.cs` and `TextSpanBuilder.cs`;
  - `src/Maviray.Pdf/Elements/ResolvedTextStyle.cs`, `TextElement.cs` and `PreparedText.cs`, whose `Colors` becomes `Paints`;
  - `src/Maviray.Pdf/Text/SpanStyle.cs`, `TextDecoration.cs` and `PreparedParagraph.cs` (`MeasureSpans` and `FlushDecoration`);
  - `src/Maviray.Pdf/Drawing/ICanvas.cs`, `PdfCanvas.cs`, `BoundsCanvas.cs`, `NullCanvas.cs` and `PlaceCanvas.cs`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Drawing/RecordingCanvas.cs` and `CanvasCall.cs`, whose `SpanColors` becomes `Paints`;
  - `tests/Maviray.Pdf.Tests/Drawing/PdfCanvasTests.cs`, `Text/DecorationTests.cs`, `Fluent/TextStyleTests.cs` and `Elements/TextElementTests.cs`.

**Interfaces:**
- Consumes: Task 1's `SpanStyle` parameters.
- Produces:
  - `public enum TextLineStyle { Solid, Double, Dotted, Dashed, Wavy }`, 0 to 4, in `Maviray.Pdf`;
  - `TextStyle.Underline(TextLineStyle style, Color? color = null)` and `Strikethrough(TextLineStyle style, Color? color = null)`, and the same on `TextSpanBuilder`;
  - `ResolvedTextStyle`'s new last parameters `TextLineStyle UnderlineStyle = TextLineStyle.Solid, Color? UnderlineColor = null, TextLineStyle StrikethroughStyle = TextLineStyle.Solid, Color? StrikethroughColor = null`;
  - `SpanStyle`'s new last parameters `TextLineStyle underlineStyle = TextLineStyle.Solid, TextLineStyle strikethroughStyle = TextLineStyle.Solid`, and the properties of the same names;
  - `TextDecoration`'s new last member `TextLineStyle Style = TextLineStyle.Solid`;
  - `internal readonly record struct SpanPaint(RgbColor Text, RgbColor Underline, RgbColor Strikethrough)`, with a constructor `SpanPaint(RgbColor text)` that uses the text's colour for both lines;
  - `ICanvas.DrawTextLine(TextLayout layout, int lineIndex, double x, double y, IReadOnlyList<SpanPaint> paints)`, which throws `ArgumentException` without a paint for every span, as it does now for colours.

- [ ] **Step 1: the failing tests.** At size 10 on the layout test font, the underline's top edge is 1 below the baseline, the strikeout's is 3 above it, and both are 0.5 thick.
  - **`TextStyleTests`:**
    - **`ALineStyleAndColourInheritTogether`:** over an inherited `Underline(TextLineStyle.Wavy, red)`:
      - nothing on the span resolves to on, `Wavy`, red;
      - `Underline(false)` resolves to off, `Wavy`, red;
      - `Underline()` over an element's `Underline(false)` resolves to on, `Wavy`, red;
      - `Underline(TextLineStyle.Dotted)` resolves to on, `Dotted`, null.

      The same four for `Strikethrough`.
    - **`RefusesAnUnknownLineStyle`:** a theory over `(TextLineStyle)(-1)` and `(TextLineStyle)5`, for `Underline` and `Strikethrough`, on `TextStyle` and on `TextSpanBuilder`: `ArgumentOutOfRangeException`.
  - **`DecorationTests`:**
    - **`ADecorationCarriesItsStyle`:** a dashed underline and a wavy strikethrough have the geometry of today's solid ones, with `Style` `Dashed` and `Wavy`.
    - **`ADoubleUnderlineMakesRoomBelow`:** `Height` 10.5, `Baseline` 8.
    - **`ADoubleStrikethroughAboveTheAscentRaisesTheLine`:** on `LayoutTestFont.Create(b => b.Strikeout(50, 800))`, double gives `Baseline` 8.5 and `Height` 10.5, and solid gives 8 and 10.
    - **`AWaveMakesRoomWhereItReaches`:** at `LineHeight` 0.8, where the line is 8 high with its baseline at 7, a wavy underline gives `Height` 9, and a double one 9.5.
    - **`ASolidDottedOrDashedLineLeavesTheLine`:** a theory over the three, at `LineHeight` 0.8: `Height` 8, `Baseline` 7.
  - **`PdfCanvasTests`:** every existing call passes `[new(Blue)]` for `[Blue]`. `ADecorationIsAFilledRectangleInItsSpansColour` keeps its assertions (RG-01).
    - **`ALineInItsOwnColour`:** a solid underline with `SpanPaint(Blue, Red, Blue)` is filled in `1 0 0 rg`.
    - **`EachLineStyleIsDrawnByItsGeometry`:** a theory over the four other styles, for an underline and a strikethrough of `abcd`, drawn at (72, 100). The expected operators are worked out from ruling 6 with the file's `Number` helper:
      - **Double:** two `re` and `f`;
      - **Dotted:** `0.5 w`, `1 J`, `[0 1] 0 d`, a move to `x + 0.25` and a line to `x + 19.75`, then `S`, in its own `q` and `Q`;
      - **Dashed:** `[1.5 1] 0 d`, from `x` to `x + 20`;
      - **Wavy:** the clip `re W n`, then 14 `c` operators, the first rising.

      Each stroke is in the line's colour as `RG`.
    - **`AOneLetterRunsLineStaysInsideIt`** (Review Focus 4): for an underlined `a`, 5 wide, the dotted line ends at `x + 4.75`, the dashed line at `x + 5`, and the wave's clip is 5 wide.
    - **`AStretchedRunsLineCoversTheStretch`** (Review Focus 3): a justified line's dashed underline runs to its stretched width.
  - **`TextElementTests.ALinesStyleAndColourReachTheCanvas`:** a span with `Underline(TextLineStyle.Wavy, red)` and `Strikethrough(TextLineStyle.Double)`. Its decorations' styles are `Wavy` and `Double`. Its recorded paint has red for the underline and the text's colour for the strikethrough.
  - **Expected:** the build fails on the missing members.
- [ ] **Step 2: implement:**
  - **The style:** by ruling 8. The XML docs name the five styles and say that, without a colour, the line takes the text's colour.
  - **`MeasureSpans`** adds the band of a double or wavy line to the span's extent, by ruling 5.
  - **`FlushDecoration`** records the span's style on each decoration.
  - **`PdfCanvas`** draws each style by ruling 6, in the paint's colour.
  - **`TextElement`** builds the paints, and `PublicApi.txt` gains the enum and the four methods.
- [ ] **Step 3: the new tests pass, then mutants.** Restore and touch each mutant before the next. Each must turn a test red:
  - "a solid line's band added to the extent";
  - "the dotted line ending at `x + w`";
  - "the wave falling first";
  - "the underline's colour taken from the text".
- [ ] **Step 4: the suite passes,** in Release. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#153 style underlines and strikethroughs`.

### Task 3: Backgrounds

**Files:**
- Create: `src/Maviray.Pdf/Text/TextBackground.cs`; `tests/Maviray.Pdf.Tests/Text/BackgroundTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fluent/TextStyle.cs` and `TextSpanBuilder.cs`;
  - `src/Maviray.Pdf/Elements/ResolvedTextStyle.cs` and `TextElement.cs`;
  - `src/Maviray.Pdf/Text/SpanStyle.cs`, `TextLine.cs` and `PreparedParagraph.cs` (`MeasureSpans`, `BuildLine` and `Place`);
  - `src/Maviray.Pdf/Drawing/SpanPaint.cs` and `PdfCanvas.cs`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Drawing/PdfCanvasTests.cs`, `Fluent/TextStyleTests.cs` and `Elements/TextElementTests.cs`.

**Interfaces:**
- Consumes: Task 2's `SpanPaint` and `DrawTextLine`; Task 1's scripts.
- Produces:
  - `TextStyle.BackgroundColor(Color? color)` and `TextSpanBuilder.BackgroundColor(Color? color)`;
  - `ResolvedTextStyle`'s new last parameter `Color? Background = null`;
  - `SpanStyle`'s new last parameter `bool background = false`, and its property `Background`;
  - `internal readonly record struct TextBackground(int SpanIndex, double X, double Width, double Top, double Height)`, with `Top` from the line's top;
  - `TextLine`'s new last parameter `IReadOnlyList<TextBackground>? backgrounds = null`, and its property `Backgrounds`, one shared empty list on a line with none, as `LinkAreas` is;
  - `SpanPaint`'s new last member `RgbColor? Background = null`.

- [ ] **Step 1: the failing tests.** At size 10 on the layout test font, a span's ascent is 8 and its descent 2.
  - **`TextStyleTests.ABackgroundIsInheritedAndRemoved`:**
    - an inherited `BackgroundColor(yellow)` resolves to yellow;
    - a span's `BackgroundColor(null)` over it resolves to null;
    - a span's `BackgroundColor(blue)` over an element's `BackgroundColor(null)` resolves to blue;
    - `BuiltIn.Background` is null.
  - **`BackgroundTests`:**
    - **`ABackgroundCoversItsRunFromAscentToDescent`:** `ab cd` gives `[TextBackground(0, 0, 22.5, 0, 10)]`.
    - **`EachLineHasItsOwnWithoutTheBreakingSpace`** (Review Focus 2): `ab cd` at width 15 gives `(0, 0, 10, 0, 10)` on each line.
    - **`AJustifiedLinesBackgroundCoversItsStretch`** (Review Focus 3): `ab cd ef gh`, justified at width 40. The first line's background is 40 wide.
    - **`ATallerSpanMovesTheBackgroundDown`:** `AB` at size 20, then `cd` at 10 with a background. The line is 20 high with its baseline at 16, so the background is `(1, 20, 10, 8, 10)`.
    - **`ABackgroundStaysInsideItsLine`:** at `LineHeight` 0.8, where the line is 8 high with its baseline at 7, the background is cut to `Top` 0 and `Height` 8.
    - **`ARaisedSpansBackgroundIsAtItsSize`** (ruling 3): `x` then superscript `2` with a background, on Task 1's scripts font. The line is 11 high with its baseline at 9, so the background is `(1, 5, 2.5, 1, 10)`.
    - **`ASpanWithoutABackgroundHasNone`:** `Backgrounds` is empty, and is the same list object on two lines.
  - **`PdfCanvasTests.ABackgroundIsFilledBeforeTheText`:** a paint with a yellow background. Its `re` and `f`, at `(72 + X, PageHeight − (100 + Top + Height), Width, Height)` in yellow, come before the line's `BT`.
  - **`TextElementTests.ABackgroundsColourReachesTheCanvas`:** the recorded paint's `Background` is the span's colour, and null for a span without one.
  - **Expected:** the build fails on the missing members.
- [ ] **Step 2: implement:**
  - **`MeasureSpans`** keeps each span's ascent and descent at `Size`, by `FontLineMetrics.Of(font)`.
  - **`Place`** adds a background where `FlushDecoration` closes a run of a span with one. Its top is the baseline less the ascent, and its bottom the baseline plus the descent, each cut to the line, whose height `BuildLine` now passes in. A background cut to nothing is left out.
  - **`PdfCanvas`** fills each background, in its paint's colour, before the line's runs.
  - **The style:** by ruling 8. The XML docs say the background fills behind the text from its ascent to its descent, within its line, and that `null` removes an inherited one.
  - **`TextElement`** sets the paint's background, and `PublicApi.txt` gains the two methods.
- [ ] **Step 3: the new tests pass, then mutants.** Restore and touch each mutant before the next. Each must turn a test red:
  - "a background not cut to the line";
  - "a background drawn after the text";
  - "a raised span's background moved with its shift".
- [ ] **Step 4: the suite passes,** in Release. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#153 give spans a background`.

### Task 4: The documents, RG-01 and the records

**Files:**
- Create:
  - `tests/Maviray.Pdf.Tests/Fluent/SpanFeaturesDocumentTests.cs`;
  - `docs/releases/0.9.0/execution-logs/<date>-issue-153-span-features.md`, dated the day the work is done.
- Modify:
  - `tests/Maviray.Pdf.Tests/Fluent/ConformanceVeraPdfTests.cs`;
  - `docs/releases/0.9.0/README.md`, for #153's row and #152's;
  - `docs/releases/0.9.0/execution-logs/2026-12-12-issue-152-hyphenation-patterns-package.md`, for #164's CI-record run.

**Interfaces:**
- Consumes: the public names of Tasks 1 to 3.

- [ ] **Step 1: the tests.** Documents are in Noto Sans at 12 pt, written with `Deterministic()` and `Compression(CompressionLevel.NoCompression)`, so their content can be read from the bytes.
  - **`SpanFeaturesDocumentTests`:**
    - **`RaisedAndLoweredTextSitsByTheFontsValues`:** `x`, then superscript `2`, then ` H`, subscript `2` and `O`. Each `2` is set at `7.2 Tf`. Its `Tm` y is 4.2 above, or 0.9 below, the `Tm` y of the run before it, within 0.001.
    - **`RaisedAndLoweredTextCopiesOut`** (ruling 9): pdftotext's text holds `x2` and `H2O`. PDFium's text, with every CR and LF removed, holds both.
    - **`EveryStyleAndABackgroundDraw`:** a text holding:
      - a span with a background, over a line break;
      - each `TextLineStyle` as an underline, and as a strikethrough, in `#C00000`.

      qpdf accepts it, and poppler renders it with no diagnostics. Its content holds:
      - a `d` operator for the dotted and the dashed lines;
      - a `W n` and `c` operators for the waves;
      - the background's fill before the first `BT` of its line.
  - **`ConformanceVeraPdfTests.ADocumentWithSpanFeaturesPasses`:** a theory for PDF/A-2b and 3b, with:
    - a superscript, a subscript and a background;
    - every `TextLineStyle` as an underline and as a strikethrough, in a colour other than the text's.
  - **Expected:** they pass. They check Tasks 1 to 3 from the file, so no production code changes here. A failure is a finding for the task that owns it.
- [ ] **Step 2: RG-01.** Run the Release suite on `917afdc`, in a throwaway worktree, and on the branch. Compare every PDF both runs write. Expected:
  - the same, apart from the dates, IDs and XMP UUIDs that change with each run;
  - the four theories that save every case under one name;
  - the new tests' PDFs.

  Every gate file and the sampler keep their hashes.
- [ ] **Step 3: the records:**
  - **The log:**
    - each task's red, green and mutants;
    - RG-01's comparison;
    - PDFium's text from `RaisedAndLoweredTextCopiesOut`, as it is;
    - the rulings made while building.
  - **The release index:**
    - #153's row: in review, with the plan and the log;
    - #152's row: #164's merge, if it has merged.
  - **The P3.12 log:** #164's CI-record run, `49020354126` on `5cc16c6`, and its merge if it has merged.
- [ ] **Step 4: the suite passes,** in Release, with every validator.
- [ ] **Step 5:** commit `#153 record the span features`.
