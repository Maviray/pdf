# P2.19 Justified text, widows and orphans: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a paragraph can be justified with one call, and a paragraph that splits across pages keeps at least two lines on each side of the break unless it sets other counts.

**Architecture:**
- **Justification is part of the fill** (T-14). `PreparedParagraph` keeps the same lines, and for a justified line adds each stretchable space's share of the extra width to the extra advance after its glyph. `PdfCanvas` already writes extra advances in `TJ` (T-13), so the canvas doesn't change.
- **Widow and orphan control belongs to the Text element.** It trims the lines that fit on a page by TX-03's rule, in one method that `Measure` and `Draw` share. It keeps content together in the sense of TB-08, so the paging loop's existing relax loop relaxes it where a page can place nothing.
- **`TextBuilder`** gains `Justify()`, `Orphans(int)` and `Widows(int)`, carried by `TextNode` to the element.

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf and poppler in the document tests.

**Spec:** [P2 Text, canvas and rendering checks](../specs/2026-12-05-p2-text-canvas-rendering-design.md), decisions TX-01 without fallback, TX-02 and TX-03, and GT-01. Work item [#107](https://github.com/Maviray/pdf/issues/107). Branch `feature/107-justify-widows-orphans`, cut from `d33b201`, the head of the spec's pull request [#106](https://github.com/Maviray/pdf/pull/106), which isn't merged yet.

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, no partial classes, tests first, only the fluent API public, XML docs on every public member, clean-room.
- **The public API grows by exactly** `TextBuilder Justify()`, `TextBuilder Orphans(int lines)` and `TextBuilder Widows(int lines)`. `PublicApi.txt` lists them.
- **GT-01:** a document that uses no justification is written as in 0.5.0, byte for byte, unless widow and orphan control moves one of its lines. The log compares the seven gate files with the [0.5.0 index](../../0.5.0/README.md), and names any line that moved.
- **Each task ends with one commit,** subject `#107 <summary>`. The records are the last commit.
- **Worktree names** have at most 4 characters, because of Windows' path limit in the Release run's damage tests.

## Rulings made while planning

1. **`TextAlignment.Justify`** joins `Left`, `Center` and `Right`. `Paragraph` refuses any other value with `The alignment must be Left, Center, Right or Justify.`
2. **Which lines are justified (TX-02):** a line is justified when all of these hold:
   - the paragraph's alignment is `Justify`;
   - the line isn't a cut (T-09);
   - the break after it is `LineBreakKind.Allowed`, so it is neither the last line nor one ending at a required break;
   - the width is finite;
   - its natural width is less than the available width.

   Every other line is aligned left.
3. **Which spaces stretch.** A stretchable space is a cluster that is exactly U+0020 or exactly U+00A0, and lies after the line's first *word* cluster and before its last one. A word cluster is a drawn cluster whose first code point is neither a space separator (Zs) nor U+0009.
   - The spec says "a drawn cluster before it on the line, and doesn't hang".
   - Requiring a word on each side reads that as "between words". It keeps leading spaces after a required break (an indent) at their width. It also keeps a trailing U+00A0, which doesn't hang, from taking a share and leaving the right edge short.
   - Cost if wrong: such spaces would need a share, which a later change can give them without changing any line.
4. **The share** is (W − w) ÷ n, for n stretchable spaces. It is added to the extra advance after the space's glyph, on top of its letter spacing.
   - The line keeps its natural `Width`, and its `Offset` is 0, so `TextLayout.Width` and every measurement are unchanged (TX-02, "measures the same width").
   - Glyph positions and decorations follow the extra advances, as letter spacing already does.
5. **The element:** `TextElement(runs, style, inherited, alignment, fonts, int orphans = 2, int widows = 2)`.
   - A value below 1 throws `ArgumentOutOfRangeException`.
   - `KeepsTogether` is true unless both are 1. So the paging loop's relax loop (TB-08, TB-12) and `Table.NoRoom` relax it like a `KeepTogether`, and `Orphans(1).Widows(1)` runs exactly as 0.5.0.
6. **The rule (TX-03)** runs in one private method that `Measure` and `Draw` both call. Say k lines fit, and r remain from the cursor, with 0 < k < r, on a page that doesn't relax the element:
   1. if r − k < `widows`, then k = r − `widows`;
   2. if k < `orphans`, then k = 0.

   When k becomes 0, the measurement is `Measurement.None(this, available)`. A partial fit has the size of the k lines it keeps. Nothing about the rule is reported (TX-03: no diagnostic).
7. **Fluent:** `TextNode` gains `Orphans` and `Widows`, both 2, and passes them on.
   - `TextBuilder.Orphans(int lines)` and `Widows(int lines)` check `ThrowIfBuilt` as `Align` does.
   - A value below 1 throws `ArgumentOutOfRangeException` with the parameter name `lines` and the message `A paragraph keeps at least one line on each side of a page break.`
   - `Text(string)` gets the defaults.
8. **Tests that pin 0.5.0's splits:** an existing test that expects a paragraph to leave one line alone at a break takes TX-03's result, when splitting is what it checks. When it checks something else, it passes `orphans: 1, widows: 1`. Each change is a ledger line.

## Review Focus

1. **Copying out a justified line:** `pdftotext` gives each space once, with no double space, although the space glyphs carry wide extra advances (Task 3).
2. **Justified text drawn at its own measured width,** in a Row's Auto item or under `AlignRight`: every line but the last ends at that width, and nothing overflows or throws (Task 1, Task 3).
3. **A line that ends at a soft hyphen that draws a hyphen** is justified, with the hyphen at the right edge (Task 1).
4. **Widow control in a table row or a Row:** a row whose text cell would leave one line alone moves to the next page whole. On a page that can place nothing, it relaxes instead of looping or throwing (Task 2).
5. **A paragraph drawn at another width than it was measured at,** under an Align or in a Row: `Draw` trims to the same count that `Measure` gave, with the fill of that width (Task 2).

---

### Task 1: Justification in the text engine

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Text/JustifyTests.cs`
- Modify: `src/Maviray.Pdf/Text/TextAlignment.cs`, `src/Maviray.Pdf/Text/Paragraph.cs`, `src/Maviray.Pdf/Text/PreparedParagraph.cs`

**Interfaces, produced:** `TextAlignment.Justify`. `PreparedParagraph.Fill` justifies as rulings 2 to 4.

- [ ] **Step 1: the failing tests,** in `JustifyTests`, on the layout test font at size 10. A letter is 5 pt and a space 2.5 pt.
  - **`AWrappedLineFillsTheWidth`:** `"aa bb cc dd ee"` at 40.
    - Line 1 is `"aa bb cc "`, 35 pt wide, with two stretchable spaces, each with an extra advance of 2.5.
    - `bb` starts at 15 and `cc` at 30. The last glyph ends at 40.
    - Line 2, `"dd ee"`, is aligned left, with `ee` at 12.5.
  - **`TheLastLineAndARequiredBreakStayLeft`:** `"aa bb\ncc dd ee ff"` at 40. The line `"aa bb\n"` has `bb` at 12.5, and every extra advance is 0.
  - **`NoBreakSpacesStretchAndNarrowOnesDont`:** `"aa\u00A0bb\u202Fcc dd"` at 40.
    - Line 1 is `"aa\u00A0bb\u202Fcc "`, 35 pt.
    - Only U+00A0 stretches, by 5: `bb` at 17.5, and `cc` at 30.
  - **`LeadingSpacesKeepTheirWidth`:** `"a\n  bb cc dd"` at 30. Line 2's leading spaces keep 2.5 each, so `bb` is at 5. The space between `bb` and `cc` takes 2.5 more, so `cc` is at 20.
  - **`ALineWithoutAStretchableSpaceStaysLeft`:** `"aaaaaaaa"` at 30, which is cut. Both lines have offset 0 and no extra advance.
  - **`InfiniteWidthsAndOverflowsStayLeft`:**
    - at infinity, each line is as left alignment draws it;
    - a line of one `W` at width 5 is as well.
  - **`TheLinesAndWidthsDontChange`:** for each of the texts above at widths 20, 30 and 40, a justified fill gives the same line starts, lengths, widths, offsets and `TextLayout.Width` as a left fill.
  - **`LetterSpacingAddsToTheShare`:** `"aa bb cc dd"` with a letter spacing of 1 pt at 50. Line 1 is `"aa bb cc "`, 42 pt wide with its spacing, and each inner space's extra advance is 1 + 4.
  - **`DecorationsRunAcrossStretchedSpaces`:** underlined `"aa bb cc dd ee"` at 40. Line 1's underline runs from 0 with a width of 40.
  - **`ASoftHyphenLineEndsAtTheEdge`:** `"aa bbb\u00ADccc"` at 33. Line 1 draws the hyphen (3.2 pt) and ends at 33. Its one space takes 2.3.
  - **`ParagraphRefusesAnUnknownAlignment`:** `(TextAlignment)9` throws ruling 1's message.
  - **Expected:** a build failure on `TextAlignment.Justify`, then failures on the offsets and extra advances.
- [ ] **Step 2: implement rulings 1 to 4.**
  - Preparation keeps each cluster's stretchable flag and word flag, from the same space-separator test that T-07's space substitution uses.
  - `BuildLine` decides whether the line is justified. `Place` adds the share.
- [ ] **Step 3: the tests pass,** and so do `FillTests`, `GlyphRunTests`, `DecorationTests`, `RoundTripTests` and the whole suite.
- [ ] **Step 4: mutants,** each failing a test:
  - the last line justified;
  - a line that ends at a required break justified;
  - a hanging space or a leading space given a share;
  - U+00A0 not stretched, and U+202F stretched;
  - the line's `Width` reported as the available width.
- [ ] **Step 5:** commit `#107 justify text in the text engine`.

### Task 2: Widow and orphan control in the Text element

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Elements/WidowsAndOrphansTests.cs`
- Modify: `src/Maviray.Pdf/Elements/TextElement.cs`, and existing tests as ruling 8 says

**Interfaces:**
- Consumes: nothing from Task 1.
- Produces: `TextElement(..., int orphans = 2, int widows = 2)`, and `KeepsTogether` as ruling 5 says.

- [ ] **Step 1: the failing tests,** in `WidowsAndOrphansTests`.
  - **Setup:** text at 10 pt with a line height of 1.2, so each line is 12 pt. Paragraphs of n lines are built with required breaks. The page holds four lines, with the paging harness of `TextElementSplitTests`.
  - **Expected lines on each page:**
    - **`TheDefaultsCarryTwoLinesToTheNextPage`:** five lines give [3, 2]. 0.5.0 gave [4, 1].
    - **`TheDefaultsMoveALoneFirstLineOn`:** a Column of a three-line paragraph and a five-line one. Page 1 holds the first paragraph alone, page 2 three lines of the second, and page 3 its last two.
    - **`AThreeLineParagraphMovesWhole`:** after a two-line block, a three-line paragraph goes whole to page 2.
    - **`OneAndOneSplitAsBefore`:** `orphans: 1, widows: 1` gives [4, 1]. `KeepsTogether` is false.
    - **`ThreeOrphansMoveTheParagraph`:** with `orphans: 3`, after a two-line block, a five-line paragraph moves to page 2.
    - **`TheRuleHoldsAtEveryBreak`:** ten lines give [4, 4, 2], and nine give [4, 3, 2].
    - **`APageThatCanPlaceNothingRelaxesIt`:** on a page that holds one line, a three-line paragraph gives [1, 1, 1], with no exception and no diagnostic.
  - **Other tests:**
    - **`ARowWithATextCellUnderTheRuleMovesWhole`:**
      - **Setup:** after a two-line block, a Row of a three-line cell and a one-line cell.
      - **Expected:** both cells are drawn on page 2.
    - **`AnAlignedTextKeepsTheRule`:** the five-line paragraph under a centring `Align`, which measures it at one width and draws it at another, gives [3, 2].
    - **`ItSatisfiesTheElementContract`,** with the defaults.
    - **`ItRefusesCountsBelowOne`:** `orphans: 0` and `widows: 0` each throw `ArgumentOutOfRangeException`.
  - **Expected:** failures on the line counts.
- [ ] **Step 2: implement rulings 5 and 6.**
- [ ] **Step 3: the tests pass.** Run the whole suite, and apply ruling 8 to each test that pinned a lone line. Each change goes in the ledger, with its reason.
- [ ] **Step 4: mutants,** each failing a test:
  - the rule applied on a page that relaxes the element;
  - `r − k <= widows` in place of `<`;
  - `KeepsTogether` always false;
  - `Draw` drawing the untrimmed count.
- [ ] **Step 5:** commit `#107 keep two lines on each side of a page break`.

### Task 3: `Justify`, `Orphans` and `Widows` in the fluent API

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Fluent/JustifiedTextDocumentTests.cs`
- Modify: `src/Maviray.Pdf/Fluent/TextBuilder.cs`, `src/Maviray.Pdf/Fluent/Nodes/TextNode.cs`, `src/Maviray.Pdf/PublicApi.txt`, `tests/Maviray.Pdf.Tests/Fluent/TextBuilderTests.cs`

**Interfaces, consumed:** `TextAlignment.Justify` (Task 1), and `TextElement`'s `orphans` and `widows` (Task 2).

- [ ] **Step 1: the failing tests.**
  - **In `TextBuilderTests`:**
    - `Justify()`, `Orphans(3)` and `Widows(3)` return the builder;
    - each throws `InvalidOperationException` once the text is built;
    - `Orphans(0)` and `Widows(0)` throw ruling 7's exception, with the parameter name `lines`.
  - **In `JustifiedTextDocumentTests`,** on A4 with margins of 50, Noto Sans at 10 pt:
    - **`AJustifiedParagraphCopiesOutWithItsSpaces`:**
      - **Setup:** a German paragraph of at least six lines, justified.
      - **Expected:** `Poppler.ExtractText`'s words are the source's words, in order, and no line of its output holds two spaces in a row.
    - **`EveryJustifiedLineButTheLastEndsAtTheRightEdge`:**
      - **Setup:** the same paragraph.
      - **Expected:** by `Poppler.Words`, each line's last word ends within 0.5 pt of the right margin, and its first starts within 0.5 pt of the left. The last line ends short of the margin.
    - **`AJustifiedTextUnderAlignRightEndsAtItsOwnWidth`:**
      - **Setup:** the paragraph in a 300 pt `Width`, under `AlignRight`.
      - **Expected:** its lines but the last end at the right margin, and the document saves.
    - **`AParagraphCarriesTwoLinesToTheNextPage`:**
      - **Setup:** a paragraph placed so 0.5.0 would leave one line on page 2.
      - **Expected:** `pdftotext` shows two of its lines on page 2.
    - **`OrphansAndWidowsOfOneSplitAsBefore`:** the same document with `Orphans(1).Widows(1)` leaves one.
  - **Expected:** a build failure on the missing methods.
- [ ] **Step 2: implement ruling 7.**
  - XML docs on the three methods, each with its checks.
  - `Justify()`'s summary says which lines stay left.
  - Add the three lines to `PublicApi.txt`.
- [ ] **Step 3: the tests pass, and so does the whole suite,** in Release with every validator required.
  - Compute the SHA-256 of the seven gate files, and compare them with the 0.5.0 index (GT-01).
  - If a gate check fails because a line moved, its expected value takes TX-03's result, and the log names the line. No gate document opts out.
- [ ] **Step 4: mutants,** each failing a test:
  - `Justify()` setting `Left`;
  - `TextNode` passing the defaults instead of the set values;
  - the check accepting 0.
- [ ] **Step 5:** commit `#107 add Justify, Orphans and Widows to the fluent API`.

### Task 4: Records

**Files:**
- Create: `docs/releases/0.6.0/execution-logs/<date>-issue-107-justified-text-widows-orphans.md`
- Modify: `docs/releases/0.6.0/README.md`

- [ ] **Bring in develop.** If #106 has merged, merge `develop` into the branch first, so the pull request shows only P2.19's commits.
- [ ] **The index:** #107 in review, with its plan and log.
- [ ] **The log** records:
  - the commits, every ruling with its cost, and the mutants;
  - the gate hashes against the 0.5.0 index, with any line that moved;
  - the review.
- [ ] **Commit** `#107 record P2.19`. Open the pull request into `develop`, record its CI run in a commit, and push that commit before the merge.
