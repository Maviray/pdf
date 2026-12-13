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
