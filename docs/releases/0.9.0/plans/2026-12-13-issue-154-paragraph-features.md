# P3.14 Paragraph features: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the paragraphs of one text can be spaced apart and their first lines indented, and a text can be cut to a number of lines, ending in an ellipsis.

**Architecture:**
- **The three values** travel as one internal record, made only for a text that sets one. A text without it fills, measures and draws by today's code (RG-01).
- **Paragraphs** are found from the line breaks the engine already has: a line ends one at every forced break but U+2028.
- **Spacing and the indent** are applied by the fill: spacing as a gap in the lines' tops, the indent as the first line's offset and a shorter limit. The element fits lines by their tops, so a gap at a page break takes no room.
- **The limit** is a fill argument. The element counts the lines it has drawn, and asks each page's fill for the rest. The fill rebuilds the last kept line with the ellipsis, in the place a hyphen takes.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler and PDFium for the documents; veraPDF for PDF/A.

**Spec:** [P3 Hyphenation, paragraphs and spans](../specs/2026-12-08-p3-hyphenation-paragraphs-spans-design.md):
- NA-01's `ParagraphSpacing`, `FirstLineIndent` and `MaxLines`;
- PA-01 and PA-02;
- RG-01.

Work item [#154](https://github.com/Maviray/pdf/issues/154). Branch `feature/154-paragraph-features`, cut from `develop` at `8d1d418`, the merge of [#166](https://github.com/Maviray/pdf/pull/166). Worktree `scratchpad/w154`.

## Global Constraints

- **Nothing changes for a document that uses none of the new names** (RG-01). A text that sets none of the three values, or sets each to its default, has no format, and fills, measures and draws as 0.8.0 does. The ten gate files and the navigation sampler keep their SHA-256 values, which are 0.8.0's gate's: P3.6's list, and `31658a95…` for the sampler.
- **A line limit never cuts inside a ligature, and never leaves the ellipsis past the text's width** (anti-goals). The one exception is a line whose single cluster and ellipsis don't fit: it overflows, and the element throws, as for a character too wide (PA-02, T-08).
- **A PDF/A-2b or PDF/A-3b document that uses all of it passes veraPDF** (goal 7).
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs on every public member;
  - `PublicApi.txt` lists the public API;
  - a test's source escapes every non-ASCII character;
  - clean-room.

  Each task ends with one commit, `#154 <summary>`, and the records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to this worktree. The baseline on `8d1d418`, in Release, passes 3,164 of 3,164.

## Rulings made while planning

These were measured on a throwaway copy of `8d1d418`.

1. **Where the values live.**
   - **An internal `ParagraphFormat(double Spacing, double Indent, int MaxLines)`** holds them. The text's node makes one only when a value differs from its default (0, 0, none), and the element and the `Paragraph` keep it. Otherwise both keep null, and every top, offset and stretch is computed by today's code.
   - **The element** also keeps the count of lines it has drawn.
   - **Measured with the allocation guard:**
     - any field on the text element costs the table scenario about 400 KB a run (0.12%), since every cell is one;
     - two doubles on `Paragraph` would cost 150 KB more, so the values travel as one reference.
     - The table would use 92.3% of its ceiling.
2. **Where a paragraph ends** (PA-01).
   - **Measured:** LF, CR, CR LF, VT, FF, NEL, U+2028 and U+2029 are each a required break before the next character, and CR LF is one cluster.
   - **So a line ends a paragraph** when its last cluster is a break cluster whose first character isn't U+2028.
   - **A line starts one** at the text's start, or after a line that ends one.
   - **A fill from the cursor** looks at the cluster before its start. A page that starts inside a paragraph has no indent, and a page that starts a paragraph has one (PA-01).
3. **Spacing** goes before a line that starts a paragraph, other than a fill's first line.
   - **So it falls only between two lines of one fill:** never after the text's last line or the last line a limit keeps, and never at a page's top.
   - **The element fits and measures a line by its `Top` plus its `Height`,** a fill's first top being 0. So the spacing after a page's last placed line takes no room on that page, as a Column's spacing goes only between items on one page.
   - **A layout's height** is its last line's `Top` plus `Height`. Without a format, the tops are today's running sums, so each is the same double as today's.
4. **The indent** applies to a paragraph's first line in left-aligned and justified text:
   - **The fill:** the line's limit is the width less the indent, and its `Offset` is the indent. A justified line's stretch is the width less the indent less the line's width.
   - **The natural width** (`TextLayout.Width`) counts the indent, so filling again at it gives the same lines.
   - **The element** measures a line in left-aligned or justified text as `Offset + Width`, since only an indent moves such a line, and any other line as `Width`. So `TextLine` gains no member. Where the offset is 0, it is `Width` itself.
   - **An indent at or past the width** leaves the first line nothing, so it is cut as a word too wide is (T-08): the most clusters that fit, at least one. That line overflows, and the element throws `a character is 5 pt wide after a first-line indent of 50 pt, and the space is 40 pt.`
5. **The line limit** (PA-02):
   - **`Fill(width, from, limit)`** keeps at most `limit` lines.
     - The element passes `MaxLines` less the lines it has drawn, and adds each page's placed lines to that count. `Reset` sets it to 0.
     - The fill cache keeps its key: the count moves only with the cursor.
   - **When the limit is reached before the text's end,** the last kept line is rebuilt with an ellipsis:
     - **Its span:** the span of the line's last drawn cluster, as filled, or of its first cluster on a line with none.
     - **Its glyphs:**
       - U+2026 from the first of that span's fonts that has it;
       - else three U+002E from the first that has a full stop, letter-spaced as the span is, the last without;
       - else none.

       All at the span's glyph size.
     - **The kept clusters:** from the line's end back, until the kept text and the ellipsis fit the line's limit.
       - The kept text has its trailing spaces removed. Its last drawn cluster keeps its letter spacing and gives back its kerning, as before a drawn hyphen.
       - An end inside a ligature moves before it.
       - The least kept is the first cluster, with the whole ligature it may start.
       - A line with no drawn cluster keeps its clusters.
     - **The line:**
       - no hyphen and no stretch;
       - its range ends after its kept clusters, so a dropped `PageNumberOf` span is never reported (LK-03);
       - its height and baseline are the line's as filled;
       - its runs end with the ellipsis, in its span, so its decorations, background and link area cover it.
   - **Copy-out, measured:** pdftotext and PDFium both copy U+2026 as U+2026, and three full stops as `...`.
   - **A line too wide** throws `a character and the ellipsis after it are 24 pt wide and the space is 10 pt.` The element knows the ellipsis line: it is the layout's last line, and it ends before the text does.
6. **The fonts' ellipses, measured:**

   | Font | U+2026 | Full stop |
   | --- | --- | --- |
   | Noto Sans Regular, Bold, Italic, Bold Italic | 791, 855, 769, 833 of 1,000 | 268, 281, 256, 287 |
   | DejaVu Sans, both faces | 2,048 of 2,048 | 651, 778 |

   - At 12 pt in Noto Sans Regular, an ellipsis is 9.492 pt.
   - The layout test font maps the full stop to its 5 pt letter and has no U+2026, so its ellipsis is three full stops, 15 pt at size 10.
7. **The builder:**
   - **`ParagraphSpacing` and `FirstLineIndent`** convert by `Units.ToPoints`, as `ColumnBuilder.Spacing` does. A negative or non-finite value throws `ArgumentOutOfRangeException` with the parameter's name and `A length must be zero or more, and finite.`
   - **`MaxLines(lines)` below 1** throws it with `lines` and `A text keeps at least one line.`
   - **Each throws `InvalidOperationException`** once the text is built, as `Orphans` does.
   - **The docs** of the class, `Span` and `Justify` name paragraphs: a line feed or other forced break ends one, and U+2028 breaks a line inside one.

## Review Focus

1. **A limited text measured at its natural width, then filled at it,** as a Row's Auto item does: the same lines, with the ellipsis on the same line (Task 3).
2. **A `PageNumberOf` span in the dropped text:** it isn't reported, so a name no section has doesn't fail the document (Task 3).
3. **The ellipsis of a raised span:** at the span's glyph size, in its run, so it is raised with it (Task 3).
4. **Widows and orphans in spaced text:** the kept lines' height counts only the spacing between them (Task 1).
5. **A kerned pair across the cut:** the last kept cluster gives back its kerning (Task 3).

---

### Task 1: Paragraphs and their spacing

**Files:**
- Create:
  - `src/Maviray.Pdf/Text/ParagraphFormat.cs`;
  - `tests/Maviray.Pdf.Tests/Text/ParagraphSpacingTests.cs`;
  - `tests/Maviray.Pdf.Tests/Elements/ParagraphFeaturesTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Text/Paragraph.cs`, `PreparedParagraph.cs` (`Fill`) and `TextLayout.cs`;
  - `src/Maviray.Pdf/Elements/TextElement.cs` (its constructor, `Count` and `Placed`);
  - `src/Maviray.Pdf/Fluent/TextBuilder.cs` and `Fluent/Nodes/TextNode.cs`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Fluent/TextBuilderTests.cs`.

**Interfaces:**
- Produces:
  - `internal sealed record ParagraphFormat(double Spacing = 0, double Indent = 0, int MaxLines = int.MaxValue)`, in `Maviray.Pdf.Text`;
  - `Paragraph`'s new last parameter `ParagraphFormat? format = null`, and its property `Format`;
  - `PreparedParagraph.StartsParagraph(int cluster)`, private;
  - `TextElement`'s new last parameter `ParagraphFormat? format = null`;
  - `TextNode.ParagraphSpacing`, a double, 0 by default;
  - `TextBuilder.ParagraphSpacing(double spacing)` and `ParagraphSpacing(double spacing, Unit unit)`.

- [ ] **Step 1: the failing tests.**
  - **`ParagraphSpacingTests`,** at size 10 on the layout test font, where a line is 10 high:
    - **`SpacingFollowsEachParagraphButTheLast`:** `ab`, LF, `cd`, LF, `ef`, with spacing 6, at width 100. The tops are 0, 16 and 32, and the `Height` is 42.
    - **`EveryForcedBreakButTheLineSeparatorEndsOne`:** a theory over LF, CR, CR LF, VT, FF, NEL and U+2029, between `ab` and `cd`: the second line's `Top` is 16. Over U+2028, it is 10.
    - **`AWrappedLineIsntSpaced`:** `ab cd ef`, LF, `gh` at width 30. The tops are 0, 10 and 26.
    - **`AnEmptyParagraphIsSpacedToo`:** `ab`, LF, LF, `cd`. The tops are 0, 16 and 32.
    - **`TheTextsLastLineHasNone`:** `ab`, LF. One line, and the `Height` is 10.
    - **`AFillFromAParagraphStartsAtTheTop`:** `ab`, LF, `cd`, filled from 3. One line, with `Top` 0 and `Height` 10.
    - **`WithoutAFormatTheTopsAreTheHeightsSummed`** (RG-01): `ab`, LF, `cd`, LF, `ef`, with no format and with `new ParagraphFormat()`. Each top, and the `Height`, equal the running sum of the heights exactly.
  - **`ParagraphFeaturesTests`,** in Noto Sans at 10 pt with a line height of 1.2, so each line is 12 pt:
    - **`TheSpacingIsntCarriedOverAPageBreak`:** `A1` to `A5`, one per paragraph, with spacing 6, orphans and widows 1, and pages whose content is 48 high:
      - the pages hold `A1` to `A3`, and `A4` and `A5`;
      - page 2's first line is drawn at the same y as page 1's.
    - **`AMeasuredHeightEndsAtItsLastLine`:**
      - the same text, measured at (495, 50), is `Partial`, 48 high;
      - `A1` and `A2` alone are `Full`, 30 high.
    - **`WidowsAndOrphansCountOnlyTheSpacingBetweenKeptLines`** (Review Focus 4): the same five lines with the default counts, measured at (495, 66).
      - Four fit, and the widow rule keeps three.
      - So it is `Partial`, 48 high.
  - **`TextBuilderTests`:**
    - **`ParagraphSpacingTakesAUnit`:** with `ParagraphSpacing(1, Unit.Centimetre)`, two paragraphs' lines are drawn 72 ÷ 2.54 further apart than with none, within 1e-9.
    - **`ParagraphSpacingRefusesANegativeOrEndlessLength`:** a theory over −1, NaN and positive infinity: `ArgumentOutOfRangeException`, with `spacing` and the message of ruling 7.
    - `ParagraphSpacing` returns the builder, and throws `InvalidOperationException` after building.
  - **Expected:** the build fails on the missing members.
- [ ] **Step 2: implement:**
  - **`Fill`** adds the spacing by ruling 3, and its layout's height is its last line's `Top` plus `Height`. `TextLayout.Height`'s doc says so.
  - **`Count` and `Placed`** fit and measure by ruling 3.
  - **`TextNode`** builds the format by ruling 1, and passes it to the element, which passes it to each `Paragraph`.
  - **`ParagraphSpacing`'s XML doc says:**
    - the space goes below each paragraph but the last;
    - a paragraph ends at a line feed, or any other forced line break but U+2028, which breaks a line inside its paragraph;
    - where a page breaks after a paragraph, the space isn't carried to the next page;
    - it is 0 unless set.
  - **The docs of the class, `Span` and `Justify`** follow ruling 7, and `PublicApi.txt` gains the two methods.
- [ ] **Step 3: the new tests pass, then mutants.** Restore and touch each mutant before the next. Each must turn a test red:
  - "the spacing added after a paragraph's line even when it is the fill's last";
  - "U+2028 ends a paragraph";
  - "`Count` fitting by the heights summed".
- [ ] **Step 4: the suite passes,** in Release. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#154 space a text's paragraphs`.

### Task 2: The first-line indent

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Text/FirstLineIndentTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Text/PreparedParagraph.cs` (`Fill` and `BuildLine`);
  - `src/Maviray.Pdf/Elements/TextElement.cs` (`Count`, `Placed` and `Measure`);
  - `src/Maviray.Pdf/Fluent/TextBuilder.cs` and `Fluent/Nodes/TextNode.cs`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Elements/ParagraphFeaturesTests.cs` and `Fluent/TextBuilderTests.cs`.

**Interfaces:**
- Consumes: Task 1's `ParagraphFormat` and `StartsParagraph`.
- Produces:
  - `TextNode.FirstLineIndent`, a double, 0 by default;
  - `TextBuilder.FirstLineIndent(double indent)` and `FirstLineIndent(double indent, Unit unit)`.

- [ ] **Step 1: the failing tests.**
  - **`FirstLineIndentTests`,** at size 10 on the layout test font, with indent 10 unless said:
    - **`TheFirstLineIsMovedAndShortened`:** `ab cd ef gh` at width 40.
      - The first line is `ab cd `, with `Offset` 10 and its first glyph at x 10.
      - The second is `ef gh`, with `Offset` 0.
      - Without the indent, the first line is `ab cd ef `.
    - **`EachParagraphsFirstLineIsIndented`:** `ab`, LF, `cd`, U+2028, `ef`. The offsets are 10, 10 and 0.
    - **`AJustifiedFirstLineIsJustifiedInWhatIsLeft`:** `aa bb cc dd ee`, justified, at width 40. The first line is `aa bb `, with `Offset` 10 and `Stretch` 7.5, and its last glyph ends at 40.
    - **`CentredAndRightAlignedTextIgnoreIt`:** a theory over `Center` and `Right`. `ab cd ef gh` at width 40 has the same lines and offsets as without the indent.
    - **`AFillFromInsideAParagraphIsntIndented`:**
      - `ab cd ef gh` at width 40, filled from its second line's start, has `Offset` 0;
      - `ab`, LF, `cd`, filled from `cd`, has `Offset` 10.
    - **`TheNaturalWidthCountsTheIndent`:** `abcd ef`, U+2028, `gh` at positive infinity has `Width` 42.5. Filled again at 42.5, it gives the same lines.
    - **`AnIndentPastTheWidthLeavesTheFirstLineOneCluster`:** `ab cd` with indent 50, at width 40.
      - The first line is `a`, with `Offset` 50.
      - The second is `b cd`, with `Offset` 0.
  - **`ParagraphFeaturesTests`,** with indent 20, orphans and widows 1, and pages whose content is 36 high:
    - **`AParagraphContinuedOnANewPageIsntIndented`:** one paragraph of the words `w1` to `w120`. Page 1's first line has `Offset` 20, and page 2's has 0.
    - **`AParagraphStartingAPageIsIndented`:** `A1` to `A5`, one per paragraph. Page 2's first line, `A4`, has `Offset` 20.
    - **`TheMeasuredWidthCountsTheIndent`:** `Absatz`, measured at an infinite width, is its unindented width plus 20, exactly.
    - **`AnIndentWiderThanTheSpaceThrows`:** `ab`, with indent 50, measured at width 40, throws `LayoutException`. Its message matches `^Page 1 > Text: a character is [\d.]+ pt wide after a first-line indent of 50 pt, and the space is 40 pt\.$`.
  - **`TextBuilderTests`:** as Task 1's three tests, for `FirstLineIndent` and `indent`. A first line indented `FirstLineIndent(1, Unit.Centimetre)` starts 72 ÷ 2.54 further right.
  - **Expected:** the build fails on the missing members.
- [ ] **Step 2: implement:**
  - **`Fill` and `BuildLine`** apply the indent by ruling 4.
  - **`Count`, `Placed` and `Measure`'s first-line size** measure a line by ruling 4, and the overflow message gains the indent.
  - **`FirstLineIndent`'s XML doc says:**
    - the first line of each paragraph starts that far to the right, and is that much shorter;
    - in left-aligned and justified text only, since centred and right-aligned text ignore it;
    - a line that continues a paragraph on a new page isn't indented;
    - it is 0 unless set.
  - **`PublicApi.txt`** gains the two methods.
- [ ] **Step 3: the new tests pass, then mutants.** Restore and touch each mutant before the next. Each must turn a test red:
  - "every line indented";
  - "the indent kept in centred text";
  - "a fill from the cursor taken as a paragraph's start";
  - "the natural width without the indent".
- [ ] **Step 4: the suite passes,** in Release. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#154 indent a paragraph's first line`.

### Task 3: The line limit

**Files:**
- Create: `src/Maviray.Pdf/Text/Ellipsis.cs`; `tests/Maviray.Pdf.Tests/Text/MaxLinesTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Text/PreparedParagraph.cs` (`Fill`, `BuildLine` and `Place`);
  - `src/Maviray.Pdf/Elements/TextElement.cs` (`Layout`, `Draw`, `Count` and `Reset`);
  - `src/Maviray.Pdf/Fluent/TextBuilder.cs` and `Fluent/Nodes/TextNode.cs`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Text/KerningTests.cs`, `Elements/ParagraphFeaturesTests.cs` and `Fluent/TextBuilderTests.cs`.

**Interfaces:**
- Consumes: Task 1's `ParagraphFormat`; Task 2's indented limit.
- Produces:
  - `PreparedParagraph.Fill(double width, int from, int limit)`, where `Fill(width, from)` passes `int.MaxValue`, and a negative `limit` throws `ArgumentOutOfRangeException`;
  - `internal sealed class Ellipsis`, with `int Span`, `int Font`, `IReadOnlyList<PreparedGlyph> Glyphs` and `double Width`, and `static Ellipsis? Find(SpanStyle style, int span)`, by ruling 5;
  - `TextNode.MaxLines`, an `int?`, null by default;
  - `TextBuilder.MaxLines(int lines)`.

- [ ] **Step 1: the failing tests.**
  - **`MaxLinesTests`,** at size 10 on the layout test font, so an ellipsis is three full stops of 5 pt each, unless said. "The ellipsis font" is `LayoutTestFont.Create(b => b.Map(0x2026, LayoutTestFont.WideW))`, whose U+2026 is 9 pt.
    - **`TheFirstLinesAreKept`:** `ab`, LF, `cd`, LF, `ef`, limit 2, at width 100. Two lines. The second's code points are `c`, `d` and three U+002E, and its `Width` is 25.
    - **`NothingDroppedNothingChanges`:** the same lines, glyphs and widths as without a limit for:
      - `ab`, LF, `cd` with limit 2, and with limit 5;
      - `ab`, LF with limit 1.
    - **`ClustersAreDroppedUntilTheEllipsisFits`:** `abcd efgh` at width 30, limit 1. The line is `a`, `b`, `c` and three full stops, with `Width` 30 and `Length` 3.
    - **`TrailingSpacesGoBeforeTheEllipsis`:** `ab cdef` at width 25, limit 1. The line is `a`, `b` and three full stops, the first at x 10, with `Width` 25.
    - **`AFontsEllipsisIsUsed`:** `abcd efgh` on the ellipsis font, at width 30, limit 1. The line is `a` to `d`, then U+2026 at x 20, with `Width` 29.
    - **`AFallbacksEllipsisIsUsed`:** a span on the layout test font with the ellipsis font as its fallback. Its U+2026 is in a run of font 1.
    - **`TheFullStopsAreLetterSpaced`:** `ab`, LF, `cd`, limit 1, letter spacing 1.
      - The glyphs are at x 0, 6, 12, 18 and 24.
      - The full stops' extra advances are 1, 1 and 0.
      - The `Width` is 29.
    - **`TheEllipsisTakesTheLastSpansStyle`:** spans `ab ` at size 10 and `cdef gh` at size 20, at width 70, limit 1.
      - The line keeps `ab cd`.
      - Its full stops are span 1's, at x 32.5, 42.5 and 52.5.
      - Its `Width` is 62.5.
    - **`ARaisedSpansEllipsisIsItsGlyphSize`** (Review Focus 3): `x`, then superscript `ab`, LF, `cd`, on P3.13's scripts font, limit 1.
      - The full stops are 2.5 pt each, at x 10, 12.5 and 15, in a run of span 1.
      - The `Width` is 17.5.
    - **`ASoftHyphensLineEndsInTheEllipsisInstead`:** `abc`, U+00AD, `def gh` on the ellipsis font, at width 20, limit 1. The line is `a`, `b` and U+2026, with no U+00AD, and `Width` 19.
    - **`TheLeastKeptIsAWholeLigature`:** `ffi bb` on the ligature test font, at width 10, limit 1.
      - The line keeps the `ffi` glyph, with `Length` 3.
      - Its `Width` is 24.
    - **`ALigatureIsDroppedWhole`:** `affib cd` on the ligature test font, at width 25, limit 1. The line is `a` and three full stops, with `Length` 1.
    - **`AtLeastOneClusterStays`:** `Wa Wb` at width 10, limit 1. The line is `W` and three full stops, with `Width` 24.
    - **`AnEmptyLastLineIsTheEllipsisAlone`:** `ab`, LF, LF, `cd`, limit 2. The second line is three full stops, with `Width` 15.
    - **`TheEllipsisLineIsntJustified`:** `aa bb cc dd ee ff`, justified, at width 40, limit 1. `Stretch` is 0.
    - **`TheNaturalWidthHoldsTheEllipsis`** (Review Focus 1): `ab`, LF, `cdef`, LF, `gh` at positive infinity, limit 2.
      - The `Width` is 35.
      - Filled again at 35 with limit 2, it gives the same lines and glyphs.
    - **`ALimitOfZeroKeepsNothing`:** no lines, and `Height` 0.
  - **`KerningTests.TheLastClusterBeforeAnEllipsisGivesBackItsKerning`** (Review Focus 5): `aWa bb` on the file's kerned font, kerned, at width 20, limit 1. The line is `a` and three full stops, the first at x 5, with `Width` 20.
  - **`ParagraphFeaturesTests`:**
    - **`TheLimitCountsLinesOverPages`:** `A1` to `A9`, one per paragraph, with `MaxLines` 5 and the default counts, on pages whose content is 48 high.
      - The pages hold `A1` to `A3`, then `A4` and `A5` followed by U+2026.
      - So the widow rule counts the kept lines.
    - **`ALimitedTextKeepsTheContract`:** `ElementContract.Check` over that text at (495, 48), (495, 36) and (495, 24).
    - **`ACharacterAndTheEllipsisWiderThanTheSpaceThrow`:** `W W` at 100 pt with `MaxLines` 1, measured at width 150. It throws `LayoutException`, matching `^Page 1 > Text: a character and the ellipsis after it are [\d.]+ pt wide and the space is 150 pt\.$`.
  - **`TextBuilderTests`:**
    - **`MaxLinesRefusesFewerThanOne`:** a theory over 0 and −1: `ArgumentOutOfRangeException`, with `lines` and the message of ruling 7.
    - `MaxLines` returns the builder, and throws `InvalidOperationException` after building.
    - **`ADroppedPageNumberOfIsntLookedUp`** (Review Focus 2): a document whose text is `A`, LF, `B `, then `PageNumberOf("missing")`, with `MaxLines(1)`, writes. Without the limit, writing it throws `LayoutException`.
  - **Expected:** the build fails on the missing members.
- [ ] **Step 2: implement:**
  - **`Ellipsis.Find`** by ruling 5.
  - **`Fill`** stops at the limit, and builds the last kept line by ruling 5 when text is left. `Place` takes the ellipsis where it takes a drawn hyphen: after the kept text, with the kerning and spacing rules of ruling 5, decorated as its span.
  - **`TextElement`** passes the limit, counts the lines it draws and zeroes the count in `Reset`. The overflow message names the ellipsis by ruling 5.
  - **`MaxLines`'s XML doc says:**
    - the text draws at most that many lines, over all its paragraphs and pages;
    - when text is left over, its last line ends in an ellipsis, U+2026, or three full stops in a font without it;
    - whole characters are dropped from its end until the ellipsis fits, and that line isn't justified;
    - widows and orphans count the lines kept.
  - **`PublicApi.txt`** gains the method.
- [ ] **Step 3: the new tests pass, then mutants.** Restore and touch each mutant before the next. Each must turn a test red:
  - "the ellipsis line justified";
  - "the least kept a single cluster, even inside a ligature";
  - "the limit not lessened by the lines drawn";
  - "the last kept cluster keeping its kerning".
- [ ] **Step 4: the suite passes,** in Release. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#154 cut a text to a number of lines`.

### Task 4: The documents, RG-01 and the records

**Files:**
- Create:
  - `tests/Maviray.Pdf.Tests/Fluent/ParagraphFeaturesDocumentTests.cs`;
  - `docs/releases/0.9.0/execution-logs/<date>-issue-154-paragraph-features.md`, dated the day the work is done.
- Modify:
  - `tests/Maviray.Pdf.Tests/Fluent/ConformanceVeraPdfTests.cs`;
  - `docs/releases/0.9.0/README.md`, for #154's row and #153's;
  - `docs/releases/0.9.0/execution-logs/2026-12-12-issue-153-span-features.md`, for #166's CI-record run.

**Interfaces:**
- Consumes: the public names of Tasks 1 to 3.

- [ ] **Step 1: the tests.** Documents are in Noto Sans at 12 pt, on pages 300 by 400 with margins of 20, written with `Deterministic()` and `Compression(CompressionLevel.NoCompression)`, so their content can be read from the bytes.
  - **`ParagraphFeaturesDocumentTests`:**
    - **`IndentAndSpacingSitWhereTheyAreSet`:** three paragraphs that each wrap to at least two lines, with `FirstLineIndent(12)` and `ParagraphSpacing(6)`. Each line is one run, so its `Tm` gives its left edge and baseline.
      - Each paragraph's first line starts at x 32 and the others at 20, within 0.001.
      - The baselines between paragraphs are 6 further apart than within one, within 0.001.
    - **`ACutTextEndsInAnEllipsisAndCopiesOut`:** a text of four sentences with `MaxLines(2)`. In pdftotext's text and PDFium's:
      - two lines, the second ending in U+2026;
      - none of the words of the last sentence.
  - **`ConformanceVeraPdfTests.ADocumentWithParagraphFeaturesPasses`:** a theory for PDF/A-2b and 3b, with:
    - a justified text of three paragraphs, with spacing and an indent, one of them holding a U+2028;
    - a text cut by `MaxLines`.
  - **Expected:** they pass. They check Tasks 1 to 3 from the file, so no production code changes here. A failure is a finding for the task that owns it.
- [ ] **Step 2: RG-01.** Run the Release suite on `8d1d418`, in a throwaway worktree, and on the branch, and compare every PDF both runs write. Expected:
  - the same, apart from the dates, IDs and XMP UUIDs that change with each run;
  - the four theories that save every case under one name;
  - the new tests' PDFs.

  Every gate file and the sampler keep their hashes. Run the allocation guard on both, and record each scenario's change.
- [ ] **Step 3: the records:**
  - **The log:**
    - each task's red, green and mutants;
    - RG-01's comparison and the guard;
    - the rulings made while building.
  - **The release index:**
    - #154's row: in review, with the plan and the log;
    - #153's row: #166's merge.
  - **The P3.13 log:** #166's CI-record run, `49095875734` on `5ee2394`, after a Maven Central refusal and a rerun, and #166's merge, `8d1d418`.
- [ ] **Step 4: the suite passes,** in Release, with every validator.
- [ ] **Step 5:** commit `#154 record the paragraph features`.
