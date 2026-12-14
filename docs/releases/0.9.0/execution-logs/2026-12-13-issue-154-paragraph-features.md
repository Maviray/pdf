# #154 P3.14 Paragraph features: execution log

Issue [#154](https://github.com/Maviray/pdf/issues/154). Plan: [2026-12-13-issue-154-paragraph-features.md](../plans/2026-12-13-issue-154-paragraph-features.md).

- **Approval:** the maintainer approved the plan on 2026-12-13 ("yes").
- **The branch:** `feature/154-paragraph-features`, cut from `develop` at `8d1d418`, the merge of [#166](https://github.com/Maviray/pdf/pull/166).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `8d1d418`, in Release: 3,164 of 3,164.

## 2026-12-13

- **Task 1, paragraphs and their spacing** (`ee0b342`):
  - **Red:** the build failed on `ParagraphFormat`.
  - **What was built:**
    - `ParagraphFormat`, with the spacing, the indent and the line limit. The text's node makes one only when a value is set, and the element and the `Paragraph` keep it.
    - The fill puts the spacing above each line that starts a paragraph, other than its own first line. A line starts a paragraph at the text's start, or after a break cluster other than U+2028.
    - The element fits and measures a line by its top plus its height. A layout's height is its last line's top plus height.
    - `TextBuilder.ParagraphSpacing`, in points or in a unit. The docs of the class, `Span` and `Justify` name paragraphs and U+2028.
  - **A ruling:** `Orphans` and `Widows` now say "the text", not "the paragraph".
    - **Why:** the widow rule counts all of a text's lines, and "the paragraph" now reads as one of them.
  - **Green:** 39 of 39, with `ParagraphSpacingTests`, `ParagraphFeaturesTests` and `TextBuilderTests`, and `PublicApiTests`' 3.
  - **The mutants,** each restored and touched before the next:

    | Mutant | Tests that failed |
    | --- | --- |
    | The spacing added after a paragraph's line, even the fill's last | 1 |
    | U+2028 ending a paragraph | 1 |
    | `Count` fitting by the heights summed | 3 |

  - **The suite:** 3,187 of 3,187 in Release. The ten gate files and the navigation sampler keep their hashes.
- **Task 2, the first-line indent** (`87238a1`):
  - **Red:** the build failed on `FirstLineIndent`. With the builder's method added first, 11 of the new engine and element tests failed, as nothing was indented yet.
  - **What was built:**
    - In left-aligned and justified text, a paragraph's first line starts at the indent and is fitted to the width less the indent. A justified first line is spread to what is left. The natural width counts the indent.
    - A fill from the cursor indents its first line only where the cluster before it ends a paragraph.
    - The element measures a left-aligned or justified line by its offset and width. An indent that leaves a character no room throws, naming the indent.
    - `TextBuilder.FirstLineIndent`, in points or in a unit.
  - **Green:** 60 of 60, with `FirstLineIndentTests`, `ParagraphFeaturesTests`, `TextBuilderTests`, `PublicApiTests` and `ParagraphSpacingTests`.
  - **The mutants,** each restored and touched before the next:

    | Mutant | Tests that failed |
    | --- | --- |
    | Every line indented | 5 |
    | The indent kept in centred and right-aligned text | 2 |
    | A fill from the cursor taken as a paragraph's start | 2 |
    | The natural width without the indent | 1 |

  - **The suite:** 3,205 of 3,205 in Release. The ten gate files and the navigation sampler keep their hashes.
- **Task 3, the line limit** (`4c2c529`):
  - **Red:** the build failed on `MaxLines` and the three-argument `Fill`.
  - **What was built:**
    - `Fill(width, from, limit)` keeps at most `limit` lines. When text is left after the last of them, that line is rebuilt with an ellipsis:
      - the ellipsis is its last drawn cluster's span's: U+2026 from the first of that span's fonts that has it, else three letter-spaced full stops, at the span's glyph size;
      - the line keeps, from its end back, the most clusters whose text, without its trailing spaces, fits with the ellipsis, never ending inside a ligature, and at least its first cluster with the ligature that starts there;
      - its last kept cluster keeps its letter spacing and gives back its kerning, and the line isn't justified;
      - its range ends at the kept clusters, and its height is the line's as filled.
    - The element passes what is left of the limit after the lines it has drawn, and counts the lines it draws. A character and the ellipsis too wide for the space throw, naming the ellipsis.
    - `TextBuilder.MaxLines`.
  - **Six rulings:**
    - **`Ellipsis` has a `Spacing` member,** beside the plan's four. `Place` needs each full stop's extra advance.
    - **`PreparedParagraph.Glyph` is internal,** so `Ellipsis` builds its glyphs by the same formula as every other glyph.
    - **The ellipsis line is built by `BuildEllipsisLine` and `KeptWidth`.** `BuildLine` takes the kept end and the ellipsis, and still takes its height from the clusters as filled.
    - **`ParagraphFeaturesTests.ALaterPassCountsItsOwnLines` was added beyond the plan.** A later pass reaches page 2's cursor after three lines, where the pass before reached it after two.
      - **Why:** the fill cache keeps its key, and a stale fill would carry the old limit.
      - **What was found:** `Reset` first dropped a limited text's fills. A mutant without the drop left the test green: each pass fills from the text's start first, and each cache holds one fill, so the drop was dead code. It is gone, and the test stays.
    - **`ALimitOfZeroKeepsNothing` also checks that a negative limit throws,** as the plan's interface says.
    - **An indented line that ends in an ellipsis and overflows** names both: "a character and the ellipsis after it are X wide after a first-line indent of Y, and the space is Z."
  - **Green:** 107 of 107, with `MaxLinesTests`, `KerningTests`, `ParagraphFeaturesTests`, `TextBuilderTests`, `PublicApiTests`, `ParagraphSpacingTests` and `FirstLineIndentTests`.
  - **The mutants,** each restored and touched before the next:

    | Mutant | Tests that failed |
    | --- | --- |
    | The ellipsis line justified | 1 |
    | The least kept a single cluster, even inside a ligature | 1 |
    | The limit not lessened by the lines drawn | 1 |
    | The last kept cluster keeping its kerning | 1 |

  - **The suite:** 3,232 of 3,232 in Release. The ten gate files and the navigation sampler keep their hashes.
- **Task 4, the documents, RG-01 and the records:**
  - **The tests:** `ParagraphFeaturesDocumentTests`, with two tests, and `ConformanceVeraPdfTests.ADocumentWithParagraphFeaturesPasses`, for PDF/A-2b and 3b. They check Tasks 1 to 3 from the file.
    - **`IndentAndSpacingSitWhereTheyAreSet`:** three paragraphs in Noto Sans at 12 pt, each wrapped to two lines, with a first-line indent of 12 and spacing of 6. Each paragraph's first line starts at x 32 and the others at 20. Baselines are 16.344 apart within a paragraph and 22.344 apart between two.
      - It failed at first on its own pattern, which looked for a font before each line's `Tm`. Only a text's first run sets the font, as the text state carries over from one `BT` to the next, so the test now reads the `Tm` after each `BT`. The layout was right from the start.
    - **`ACutTextEndsInAnEllipsisAndCopiesOut`:** a text of four sentences cut to two lines. pdftotext and PDFium each copy out two lines, the second ending in U+2026, and none of the last sentence's words.
    - **`ADocumentWithParagraphFeaturesPasses`:** a justified German text of three paragraphs, spaced and indented, one holding a U+2028, and a text 120 wide cut to two lines. veraPDF accepts both flavours.
  - **RG-01's comparison:** the Release suite ran on `8d1d418` too, 3,164 of 3,164, in a throwaway worktree, and each PDF both runs write was compared.
    - 359 of the 365 are the same. 244 are byte for byte, and 115 differ only in their dates, IDs and XMP UUIDs, which change with each run.
    - The other six come from theories that save every case under one file name, so the case that runs last wins: P3.12's four, `EachProfileIsWritten`, `TheXmlIsByteForByteTheCallers`, `WebAddressesAreWrittenInAscii` and `VeraPdfRejectsAnIncompleteAttachment`, P3.13's fifth, `VeraPdfAcceptsAConformingPage`, and a sixth, `SectionNamesFollowTheRules`.
      - `SectionNamesFollowTheRules` saved its `A-b_c.1` case last on `8d1d418` and its `a` case last on the branch. With the name swapped, and the offsets the name moves blanked, the two files are the same.
    - The four new PDFs are the new tests': two from `ParagraphFeaturesDocumentTests`, and the 2b and 3b cases of `ADocumentWithParagraphFeaturesPasses`.
    - One PDF is only in the throwaway worktree's output: a measurement made there while writing the plan.
  - **The gates:** the ten gate files and the navigation sampler keep their hashes on both.
  - **The guard** on Windows, both runs in one session:

    | Scenario | `8d1d418` | The branch | Change |
    | --- | --- | --- | --- |
    | invoice | 1,225,432 | 1,228,312 | +2,880, +0.24% |
    | report | 142,062,904 | 141,966,464 | -96,440, -0.07% |
    | table | 322,362,808 | 323,363,464 | +1,000,656, +0.31% |
    | catalogue | 617,808,680 | 617,824,640 | +15,960, +0.003% |

    The table uses 92.5% of its ceiling, against 92.2% on `8d1d418`. Each text's node carries three more values, its element two more fields and its `Paragraph` one, which a text that sets none of them pays too.
  - **The records:**
    - this log, with the plan;
    - the release index's rows for #154, and for #153 with #166's merge;
    - #166's CI-record run, in the P3.13 log's table: [49095875734](https://github.com/Maviray/pdf/actions/runs/49095875734), on `5ee2394`, passed on its second attempt, after Maven Central refused the first with HTTP 429. #166 merged on 2026-12-13 as `8d1d418`.
  - **The suite:** 3,236 of 3,236 in Release, with every validator and none skipped.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `8d1d418..3f44d32`, in three passes.
  - **What it verified,** in a worktree of its own:
    - **RG-01:** in a text that sets nothing, every changed expression gives the same double as before. The fit adds an indent of 0, and the stretch takes one away; `Top + Height` is the old running sum, in the same order; and `Extent` is `Width` at an offset of 0.
    - **Review Focus 1 to 5 hold.** For the first, a Row's Auto item with an indent of 12, spacing of 4 and `MaxLines(2)`, over three paragraphs, gave the same two lines in each alignment, the second ending in the ellipsis.
    - **The rulings** are sound.
    - **Its runs:** the seven changed test classes, 107 of 107, and a probe class of nine cases.
  - **Critical and Important:** none, as the reviewer graded them. One of its minors is graded Important here, by its effect, and fixed by tests that failed first, in `9b30740`:
    - **Blank lines after the limit took an ellipsis.** With `MaxLines(1)`, `"ab\n\n"` drew `ab…`, though nothing a reader misses was dropped. A text ending in CR LF CR LF does that, and the ellipsis on the page says text was cut.
      - **The fix:** a limited line ends in an ellipsis only when a cluster other than a line break or a space is left after it. Blank lines, and lines of spaces or tabs, are dropped without one. The message for a character too wide asks the same question, so it names no ellipsis on such a line.
      - **The proof:** `MaxLinesTests.DroppedBlankLinesGetNoEllipsis` failed for all six of its texts: two LFs, two CR LFs, three LFs, a line holding a space, a line holding a tab, and U+2028 then LF. `ParagraphFeaturesTests.ACharacterBeforeDroppedBlankLinesThrowsAlone` failed on a message that named an ellipsis. Both pass now. `TextAfterBlankLinesGetsTheEllipsis` checks that text after blank lines still takes one.
      - **A ruling:** "text left" means a cluster other than a break or a space, not the drawn cluster the reviewer suggested. A space has a glyph, so a mutant with the reviewer's check fails the space and tab texts, 2 of `MaxLinesTests`' 24.
  - **Rulings on what the reviewer set aside:**
    - **A narrow cell throws with `MaxLines(1)`** where it renders without a limit: `Fixed(18)` holding "Wonderful" at 12 pt. PA-02 keeps at least one cluster, and that cluster and the ellipsis are 20.65 pt wide. The message names the ellipsis.
    - **The ellipsis takes the style, decorations and link of the line's last span as filled,** even when all of that span is dropped. PA-02 says "the line's last span", and ruling 5 "as filled": the ellipsis stands for that span's dropped text.
    - **The table's allocations grew 0.31%,** to 92.5% of its ceiling, as recorded above.
    - **`Extent` takes only an indent to move a left-aligned or justified line.** That holds until inline elements, which P3.15 adds.
    - **Six of RG-01's PDFs differ** because a theory's cases share a file name, as before this branch.
    - **Right-to-left text:** the engine has none, and the spec doesn't ask for it.
  - **Minors, for the maintainer:**
    - **Diagnostics name characters that are never drawn.** A limited text reports its whole text's missing glyphs on its first draw, so `"Kept line\nDropped 中"` with `MaxLines(1)` reports U+4E2D, which no line draws. A fallback font that only the ellipsis uses isn't reported. Where PDF/A refuses missing glyphs, only drawn lines are checked, as before.
    - **A font with neither U+2026 nor a full stop gives no ellipsis,** and the cut line is then built as any line. It can be justified or end in a hyphen, and its width keeps the last cluster's letter spacing, which `Place` takes off. An empty ellipsis would keep the cut line's rules. Found by reading; it takes an icon, symbol or barcode font.
    - **The fill cache's key leaves out the limit.** No container reaches a stale fill today, as each measures at infinity before it draws, or resets. Adding the limit to the key would make that structural.
    - **Nits:**
      - in `KerningTests`, the new test sits between `TwoLetters`' comment and `TwoLetters`;
      - `TextBuilder`'s widow message and `TextNode`'s doc still say "the paragraph";
      - `TooWide` says "a character and the ellipsis after it" for an ellipsis line that keeps no drawn cluster, and "a character is 0 pt wide" for an empty paragraph whose indent is wider than the space;
      - `Ellipsis.Glyphs` has no summary;
      - the kerning test reaches only the fallback that keeps one cluster, not the loop;
      - `TextNode` keeps three values where one `ParagraphFormat?` would do.
- **After the fix:** 3,244 of 3,244 in Release, with every validator and none skipped. The ten gate files and the navigation sampler keep their hashes. The fix reaches only a limited text, and the message for a too-wide line, which in a text without a limit asks what it asked before.
- **The minors:** the maintainer asked for all of them in this PR ("all minors in this pr"). They are fixed in `71b29ee`, and each fix's tests failed first, 13 tests in all.
  - **What a limited text reports.** A text with a line limit reports what its drawn lines hold, page by page as they draw:
    - their missing glyphs;
    - the substituted fallback faces they draw with, the ellipsis's among them;
    - the layout tables those fonts can't read, for text that kerns or ligates.

    A span's first face is still reported at the first draw, and a text without a limit reports as before.
    - **The proof:** `MaxLinesDiagnosticsTests`' five tests. Before the fix:
      - a missing glyph in dropped text was reported;
      - one on page 2 was reported on page 1;
      - a fallback that draws only the ellipsis wasn't named;
      - a fallback that draws only dropped text was named;
      - a font that draws only dropped text named its unreadable GPOS.

      With a second line kept, each test checks that the report still comes.
  - **A font with neither U+2026 nor a full stop** now gets an ellipsis with no glyph, so the cut line just ends. It isn't justified and draws no hyphen, and its last cluster drops its letter spacing, as any line's last cluster does.
    - **The proof:** `MaxLinesTests`' three `WithoutAnEllipsis` tests. Before the fix, the cut line was spread by 5 pt, drew a hyphen, and was 12 pt wide where 11 pt were drawn.
    - **A ruling:** PA-02 names only U+2026 and full stops. A font with neither cuts the line with no mark, and `MaxLines`' doc says so. The cost if wrong: such a line shows nothing where it was cut.
  - **The fill caches** now hold fills of a single limit and are dropped when it changes. A text without a limit never drops them.
    - **The proof:** `ParagraphFeaturesTests.AFillIsntReusedUnderAnotherLimit`. Before the fix, a pass that reached `cc` after one line reused the fill an earlier pass made there after two lines, and drew `cc…` alone where `cc` and `dd…` fit. The test drives the element by hand, since no container does this.
  - **The nits:**
    - `TextBuilder`'s message for fewer than one orphan or widow now begins "A text keeps", and `TextNode`'s doc says "the text". `TextBuilderTests.OrphansAndWidowsBelowOneThrow` failed first.
    - The message for a too-wide line names what the line holds:
      - "the ellipsis is … wide" on a line that keeps no character;
      - "the first-line indent is …" on a line that holds nothing;
      - no ellipsis where the font has none.

      `AnEllipsisAloneWiderThanTheSpaceSaysSo`, `AnIndentAloneWiderThanTheSpaceSaysSo` and `ACharacterWithoutAnEllipsisThrowsAlone` failed first. `PreparedParagraph.Holds` tells the message whether the line keeps text and whether it draws a glyph after it.
    - `Ellipsis.Glyphs` has a summary.
    - The kerning test is now a theory, placed above `TwoLetters`' comment. Its second case, "aaWa bb" at 25 pt, keeps "aa" through the search. That case passed at once, as added coverage does. Mutant m15, the search's width without the kerning give-back, fails it and leaves the first case green.
    - `TextNode` keeps one `ParagraphFormat`, which every text that sets nothing shares. A text that sets each value to its default still has no format (ruling 1).
- **After the minors:**
  - **The suite:** 3,257 of 3,257 in Release, with every validator and none skipped. The ten gate files and the navigation sampler keep their hashes.
  - **RG-01:** all 369 PDFs match the run on `48b8b7a`'s code. 250 match byte for byte, and 119 differ only in their dates, IDs and XMP UUIDs.
  - **The guard,** on Windows, two runs of each in one session:

    | Scenario | `48b8b7a` | After the minors |
    | --- | --- | --- |
    | invoice | 1,228,312 and 1,228,312 | 1,227,736 and 1,227,736 |
    | report | 142,148,216 and 142,002,928 | 142,109,864 and 142,134,568 |
    | table | 323,392,312 and 323,367,880 | 323,189,112 and 323,189,312 |
    | catalogue | 617,827,152 and 617,817,912 | 617,821,304 and 617,827,656 |

    - The invoice drops 576 bytes and the table about 190,000; `TextNode` now holds one value where it held three. The table now uses 92.4% of its ceiling.
    - The report and the catalogue move between runs of the same build by more than they changed.
- **CI** on pull request [#167](https://github.com/Maviray/pdf/pull/167). Fuzz runs only where a parser, its harness or its corpus changes, so Build is the one workflow:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49135871658](https://github.com/Maviray/pdf/actions/runs/49135871658) | `d7c892f` | Build passed, its install taking 12 s from Ubuntu's archive: 3,283 of 3,283, 527 of 527 without ICU, and the allocation guard within its ceilings: invoice 1,227,704 bytes, report 142,135,136, table 323,186,544, catalogue 617,842,312. The table uses 92.4% of its ceiling |
  | [49136273011](https://github.com/Maviray/pdf/actions/runs/49136273011) | `ae151f9` | On the CI record. Its first attempt failed before any test, at "Install veraPDF and Mustang": Maven Central answered HTTP 429, too many requests, to the first try and its three retries. Rerun at the maintainer's request on 2026-12-14, it passed, both jars downloaded and matching their checksums: 3,283 of 3,283, 527 of 527 without ICU, and the allocation guard within its ceilings: invoice 1,227,704 bytes, report 142,027,200, table 323,159,336, catalogue 617,828,424. Merged on 2026-12-14 as `3c16a18`, whose tree is `ae151f9`'s |
