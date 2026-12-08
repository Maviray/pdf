# P3.3 Kerning: execution log

Issue [#123](https://github.com/Maviray/pdf/issues/123). Plan: [2026-12-06-issue-123-kerning.md](../plans/2026-12-06-issue-123-kerning.md).

- **Approval:** the maintainer approved the plan ahead of its writing on 2026-12-06, with P3.2's deferred minors included ("include minors. approved").
- **The branch:** `feature/123-kerning`, cut from `develop` at `becbff1`.
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-06

- **Task 1, kerned glyphs** (`7fe5a7a`):
  - **Red:** a build failure on `SpanStyle`'s `kerning`.
  - **Green:** 9 of 9. The text tests pass 229 of 229, unchanged.
  - **The values:** Noto Sans Regular kerns `AVATAR` 2.2 pt narrower at 10 pt, as fontTools gives.
  - **Ruling:** `ASpanWithoutKerningIsUntouched` compares a font with a GPOS, kerning off, with the same font without layout tables, exactly. A test can't compare with 0.6.0's code; the gate hashes cover that. No cost.
  - **Ruling:** placement already leaves out the kerning after a line's last drawn cluster. The widths' give-back is Task 2's. No cost.
  - **Ruling:** `LayoutTestFont.Style` gains a kerning switch. No cost.
- **Task 2, line ends, justification and fills** (`2bed890`):
  - **Red:** four tests: the give-back at a line's end, the soft hyphen, the cut's give-back, and the greedy word count.
  - **Green:** the text tests pass 237 of 237.
  - **Ruling: the greedy check is hand-computed.** `GreedyLineCheck` measures from the fonts' advances, not kerning. So the plan's check became `EachLineHoldsTheMostKernedWordsThatFit`, kerned words at 131 widths, and `ALineThatNarrowsAsItGrowsIsFound`. No cost.
  - **Ruling: two tests passed before Task 2's code:** `ALineThatNarrowsAsItGrowsIsFound` and the justification tests, since Task 1 already placed kerning. The narrowing test fails under the mutant "the early stop ignores kerning". No cost.
  - **Ruling: the cut stops only when no longer prefix can fit.** It uses the bound a line's fill uses, since the kerned round trip found a prefix narrower than a shorter one. The review's finding 1 limited this to kerned paragraphs (below).
  - **Ruling: the early-stop bounds take a cluster's least give-back,** its letter spacing alone or with its kerning, since a drawn hyphen keeps only the spacing. No cost.
  - **Ruling: `RoundTripTests` gains `KernedTextRoundTripsToo`,** in two kerned fonts with pairs down to −600 units. It passed for ten seeds. No cost.
- **Task 3, `Kerning(bool)`** (`cf8f32a`):
  - **Red:** a build failure.
  - **Green:** the fluent tests pass 461 of 461, with every validator.
  - **Ruling:** `ResolvedTextStyle`'s `Kerning` is its last positional parameter. No cost.
- **Task 4, the diagnostic and KL-04** (`0df285c`):
  - **Red:** a build failure on `FontFeaturesIgnored`.
  - **Green:** 11 of 11. The suite passed 2,732 of 2,732, and the nine gate files keep their hashes.
  - **Ruling:** the text gate's KL-04 test lives in `TextGateTests`, beside the gate's builders. No cost.
- **Task 5, the fuzz target** (`e245552`):
  - **Red:** a build failure on the wider tuple.
  - **Green:** the fuzz and font tests pass 294 of 294, and the harness builds with no warnings.
  - **Ruling:** the target also fills the fixed text at 40 pt, so line breaking and cuts run on fuzzed kerning. The cost: a little more time per fuzzed font.
- **Task 6, P3.2's minors** (`92842ca`):
  - **Red:** three tests.
  - **Green:** the layout tests pass 140 of 140.
  - **Ruling: `FontLayout`'s lists are `ReadOnlyCollection`s,** not arrays, since an array cast to `IList<T>` can still be written. No cost.
  - **Ruling: `PublicationOnly` has no test that fails first.** No test can provoke a bug's exception without a hook in the product. The cost: a regression would go unnoticed by the suite.
- **The allocation fix** (`b7add04`):
  - **Ruling: the kerning arrays are allocated only when a glyph is kerned.** Allocated always, they took the guard's report from 133.0 to 140.0 MB, 96% of its ceiling.
  - **Now:**
    - the report is 133.2 MB;
    - the table is 302.0 MB, 0.5% more, which I attribute, unmeasured, to the new style field over its 25,000 paragraphs;
    - the invoice is 5 KB more.
  - No cost.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, one important and seven minor.
  - **Its probe:** a brute-force greedy check passed 7,838 lines of random kerned paragraphs.
- **Fixed** (`3ab68c0`), each test first:
  - **Finding 1, KL-04 broken:** the cut's new scan also changed unkerned text, under letter spacing more negative than a narrow glyph. It now runs only in a kerned paragraph.
    - **Red, then green:** `ACutWithoutKerningIsAsBefore`.
    - Task 2's cut ruling is superseded.
  - **Finding 2, re-graded from minor to important by its effect:** Task 6's stricter length rule refused a table's only subtable with a wrong length. fontTools reads it, and fonts such as Open Sans and Calibri have one, so their kerning would be lost. An only subtable's length is no longer checked.
    - **Red, then green:** `AnOnlySubtablesLengthIsntChecked`.
    - `ALengthThatFitsNeitherWayIsRefused` now has two subtables, where fontTools fails too.
  - **The checks:**
    - the suite passed 2,740 of 2,740;
    - the benchmark tests passed 26 of 26;
    - the guard is within its ceilings;
    - the nine gate files keep their hashes: `78781de5…`, `90b7fac5…`, `58c1f7f4…`, `25c3d2ce…`, `930f0d7e…`, `a9d5ee43…`, `061ee31c…`, `a3cc5705…` and `f272e754…`.
- **Rulings on what the reviewer set aside:**
  - **A second glyph's advance** (value format 2) stays attached to it, and OpenType's rule that it consumes the second glyph isn't applied. The cost: in a font that sets one, a pair split across lines is off by it.
  - **A fill can turn quadratic** under kerning more negative than the glyphs it follows. That needs a hostile font, as 0.6.0's negative letter spacing does. The cost: such a font fills long paragraphs slowly.
  - **Pairs with .notdef** are kerned like any pair, since the spec excludes .notdef only from ligatures.
  - **Summed font units can wrap.** That needs a hostile font, and the result stays finite.
  - **The diagnostic** is raised for every font a kerning span draws with in the paragraph, on the element's first drawn page, as `MissingGlyph` is.
  - **Exotic flags:** under IgnoreBaseGlyphs or IgnoreLigatures, a first advance after a skipped glyph can land across a line break. Such flags are exotic in kern lookups.
- **Deferred minors:**
  - **Soft hyphens in fallback text:** a code point without glyphs resolves to font 0, so it ends a fallback font's run, against ruling 2's wording.
  - **The early-stop bound** assumes a cluster's kerned advance is at least 0. Only a hostile font breaks that.
  - **A second advance** is given back, or kept, with its glyph rather than its pair at a line's end.
  - **GDEF's diagnostic** also shows when the font has no GPOS kern lookups, where GDEF changes nothing.
  - **A misplaced comment:** `KerningOffKeepsTheTextGate` sits between `NoBreakSpacesKeepTheirNeighboursOnOneLine`'s comment and that test.
  - **A long line:** `DiagnosticSink.cs`'s doc comment line 8 runs to 179 characters.
  - **Before P3.5:**
    - `GlyphKerning.Measure` allocates units for fonts without kerning data;
    - it iterates the lookups through an enumerator for every run.

    The guard has about 13 MB of headroom on the report.
- **P3.2's CI record,** which #127 merged before, is added to its log, and #122 is marked merged.
- **The records** (`fcef9b7`): this log, the plan, P3.2's log and the release index.
- **CI** on pull request [#128](https://github.com/Maviray/pdf/pull/128):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [47673078173](https://github.com/Maviray/pdf/actions/runs/47673078173) | `fcef9b7` | Build passed: 2,766 of 2,766, 350 of 350 without ICU, and the allocation guard within its ceilings, the report at 133,136,152 bytes |
  | [47673078238](https://github.com/Maviray/pdf/actions/runs/47673078238) | `fcef9b7` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 16:26 to 17:27 UTC, with no finding |
