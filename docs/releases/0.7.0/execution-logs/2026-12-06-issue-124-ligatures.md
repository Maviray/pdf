# P3.4 Ligatures: execution log

Issue [#124](https://github.com/Maviray/pdf/issues/124). Plan: [2026-12-06-issue-124-ligatures.md](../plans/2026-12-06-issue-124-ligatures.md).

- **Approval:** the maintainer approved the plan on 2026-12-06 ("approved. proceed").
- **The branch:** `feature/124-ligatures`, cut from `develop` at `3d477a2`.
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end.
- **The test runs:** with poppler first on `PATH`, since Git Bash's xpdf `pdftotext` fails the text gate, and with every validator required.

## 2026-12-06

- **Task 1, ligatures in a prepared paragraph** (`3eb4d8d`):
  - **Red:** a build failure on `SpanStyle`'s `ligatures`, `PositionedGlyph.Ligature` and `LigatureText`.
  - **Green:** the text tests pass 255 of 255.
  - **Mutants,** each turning a test red:
    - the break opportunity, U+200C, a `.notdef` component, a `.notdef` ligature, a one-glyph ligature and the 16-letter cap, each ignored;
    - a change of span or font, or letter spacing, ignored;
    - a cluster of two glyphs taken as a candidate;
    - the glyph records without automatic layout.
  - **Ruling:** `LigatureTestFont.Create`'s GSUB has no default, since a `byte[]` default can't be one; `Font` holds the standard GSUB. No cost.
  - **Ruling: the `.notdef` test uses U+03B1, not the plan's U+4E2D.** A line may break before an ideograph, so the plan's text tested the break rule, and its mutant survived. The test also covers a ligature whose glyph is `.notdef`. No cost.
  - **Ruling: two tests were added:** `ALigatureOfOneGlyphDoesntForm` and `LigatureTextRefusesAnIndexItDoesntHave`, for rules no planned test pinned. No cost.
  - **Ruling: the fallback case's own font gets a GSUB** joining its `f` with glyph 8. Without one, the font-change check went untested. No cost.
  - **Ruling: the 65,535-text cap has no test,** on the premise that reaching it needs a font of 65,536 ligatures. The review showed the premise wrong (below).
  - **Ruling: `GlyphRecordsKeepTheirSize` passes before the field exists,** as a guard. The mutant "no automatic layout" turns it red. No cost.
  - **Ruling: the chain's object is made at a paragraph's first candidate that ligates.** Its cost was understated, as the review found; the fix pass trimmed it (below).
- **Task 2, line breaking** (`3579081`):
  - **Red:** `ACutTakesAWholeLigatureAtLeast`, which cut after one `f`, and `AFillFromInsideALigatureStartsAtIt`, which started inside.
  - **The controls,** which passed before the code as ruling 5 predicted: five tests and `ShapedTextRoundTripsToo`.
  - **Green:** the text tests pass 263 of 263, and the round trip passes at three fixed seeds.
  - **Mutants:** "the shortest cut is one cluster" and "a fill starts at the cluster it is given" each turn a test red.
- **Task 3, copy-out** (`269e127`):
  - **Red:** a build failure on `Encode(ushort, string)` and the CMap's texts.
  - **Green:** the writer and text tests pass 760 of 760. The text gate keeps `58c1f7f4…`, so a one-code-point ToUnicode is unchanged byte for byte.
  - **Ruling: PDFium folds U+FB01 into `fi`** when it copies, as it does for any file; pdftotext copies it exactly. The test takes PDFium's words with it folded, and asserts U+FB01's own `bfchar` beside the `ffi` ligature's, as the plan's fallback provides. The cost: Chrome copies U+FB01 as `fi`, which is PDFium's choice.
  - **Ruling:** the encoding tests also pin a lone low surrogate, 256 units, and a supplementary code point as text and as a code point. No cost.
- **Task 4, `Ligatures(bool)`** (`197a370`):
  - **Red:** a build failure. Then, with the switch in place and `PdfCanvas` unchanged, the copy-out test read `ofce wafe`, as the plan predicted.
  - **Green:** the fluent tests pass 469 of 469, `PublicApiTests` among them.
- **Task 5, the GSUB diagnostic and KL-04** (`9787f71`):
  - **Red:** `ADamagedGsubIsReportedWithLigatures`.
  - **At once, as planned:** the renamed KL-04 tests, `ShapingOffKeepsTheInvoiceGate` and `ShapingOffKeepsTheTextGate`, and the silence without ligatures. They pin KL-04 for P3.5.
  - **Green:** the suite passes 2,771 of 2,771. Three tests skip in a Debug build and run in Release.
  - **A commit corrected before any push:** the first commit held only the rename, because `git add` named the moved file and failed. It was soft-reset and committed whole.
- **Task 6, the fuzz target** (`fe56fe4`):
  - **Red:** a build failure on `ShapedWidth`.
  - **Green:** the fuzz and font tests pass 294 of 294, and the harness builds with no warnings.
  - **The copy-out check's mutant:** "a ligature's text drops its last letter" fails the corpus replay for all five font seeds.
  - **Ruling:** the planned copy-out test was folded into the corpus replay, which runs the check on Noto Sans's four faces and DejaVu Sans. No cost.
- **Task 7, P3.3's minors** (`9928264`):
  - **Red, in Release:** the fallback kerning across a soft hyphen (0, not −1 pt), GDEF's diagnostic without `kern` lookups, and the two allocation tests (32 and 112 bytes, not 0 and 72).
  - **Green:** the suite passes 2,778 of 2,778 in Release, nothing skipped.
  - **Ruling: `EachDamagedTableIsReported` now pairs a damaged GDEF with a GPOS `kern` lookup and a damaged GSUB.** A damaged GPOS can't also hold the lookup the plan said to add, and `ADamagedGposIsReportedOnce` covers GPOS. No cost.
  - **Ruling: the allocation tests skip in Debug,** as `NfcTextAllocatesNothing` does; CI runs them in Release. The cost: a Debug-only run doesn't check them.
- **Ruling: the records come after the review,** since they report it. No cost.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with one critical finding, one important and four minor.
- **Fixed** (`17670b6`), each test first:
  - **Critical 1, matching in a hostile GSUB:** lookups that shared one large ligature subtable passed the read budget, then matching scanned the whole set at every glyph, in every lookup. The reviewer's 124 KB font took 1.7 s for `ff`.
    - **The fix:** each lookup that shares a subtable pays its ligature count to the budget, so such a font is refused (KL-03), and matching stays linear in the table's size.
    - **Red, then green:** `LookupsSharingASubtablePayForItsLigaturesEachTime` and `AGsubThatWouldMatchSlowlyIsIgnored`.
    - **Ruling: the budget, not a trie over each set.** With each reference paying, the work at a glyph is bounded by the table's budget, as OT-02's bound already allows for kerning. The cost: a hostile font within its budget can still spend about four steps per table byte at each glyph.
  - **Important 1, allocations:** ligatures allocated six buffers the size of each paragraph, and built their result in a list, then copied it.
    - **The fix:** the buffers grow from 16 clusters with the longest chain, and the result is written once.
    - **Red, then green:** `ParagraphsWithoutLigaturesCostLittleMore` (220,296 bytes, now under 2,048) and `ALigatureCostsOnlyTheArraysItChanges` (601,328, now the arrays it changes and under 2,048 more).
  - **The checks:**
    - the suite passed 2,782 of 2,782 in Release;
    - the nine gate files keep their hashes: `78781de5…`, `90b7fac5…`, `58c1f7f4…`, `25c3d2ce…`, `930f0d7e…`, `a9d5ee43…`, `061ee31c…`, `a3cc5705…` and `f272e754…`.
- **The allocation guard,** on the maintainer's machine:

  | Scenarios' default style | Invoice | Report | Table | Catalogue |
  | --- | --- | --- | --- | --- |
  | As shipped: neither | 1,158,784 | 133,364,464 | 302,962,400 | 617,694,040 |
  | Kerning only | 1,171,464 | 141,717,864 | 306,456,552 | 617,741,984 |
  | Ligatures only | 1,207,816 | 141,164,464 | 314,707,880 | 617,902,184 |
  | Both, as P3.5 will ship | 1,220,024 | **149,708,704** | 318,275,496 | 617,950,120 |
  | Ceilings | 1,262,554 | 146,338,034 | 330,283,563 | 679,321,034 |

  The last three rows were measured on a throwaway copy whose scenarios set kerning and ligatures by an environment variable, for P3.5 to start from.
  - **Ligatures alone** now add 7.8 MB to the report, where they added 21.2 MB before the fix pass. What is left is the arrays a paragraph rebuilds when a ligature forms in it.
  - **With both on,** the report passes its ceiling by 3.4 MB. P3.5 either trims further, or raises the ceiling and says why in its log, as BM-04 allows.
- **Rulings on what the reviewer set aside:**
  - **Matching is linear in the run times the lookups.** OT-02 accepts it, and kerning has the same. The cost: a font with many `liga` lookups shapes proportionally slower.
  - **German compound boundaries, as in `Auflage`, ligate.** This is the spec's call; `Ligatures(false)` or U+200C opts out. The cost: with the default on in P3.5, German text ligates across compound boundaries.
  - **A default-ignorable in its own cluster, such as U+2060, blocks a ligature,** where HarfBuzz skips it, by KL-02's "whole clusters next to each other". The cost: rare text with one between `f` and `i` stays unligated.
  - **A ligature ending in a space, tab or U+00A0** keeps that space from stretching or hanging. No standard `liga` does it. The cost: in such a font, justification and line ends treat the space as part of the ligature.
  - **The GSUB diagnostic is raised for a ligating span with letter spacing,** where none forms anyway. The message stays true. The cost: one diagnostic about a feature the span can't use.
  - **A first match over 16 letters, or of one glyph, blocks shorter matches in its set,** by OpenType's "first ligature decides". The cost: hostile fonts only.
  - **CIDs can run out** through many distinct ligature texts, at F-07's existing limit of 65,534. Real fonts don't reach it.
  - **A damaged GDEF's effect on ligature flags isn't reported** (ruling 8). The cost: such a font ligates slightly differently, silently.
  - **`EmbeddedFont` makes a string for each new CID,** per font and document. The bytes are unchanged.
- **Deferred minors:**
  - **A detached comment:** `TextStyleTests`' kerning comment sits above `LigaturesAreInheritedAndUndone`.
  - **The 65,535-text cap is testable:** 256 code points mapped to `f` and 256 to `i`, with 65,536 two-letter words, prepare in 161 ms. Task 1's ruling was wrong.
  - **`Record`'s allocations:** a string for each letter, and one for each ligature even when its text is indexed.
  - **Public docs:**
    - `TextStyle`'s first summary sentence names kerning but not ligatures;
    - `Ligatures`' doc should say "such as `fi`, `fl`…", and that U+200C keeps two letters apart.
- **The records:** this log, the plan, and the release index.
- **CI** on pull request [#129](https://github.com/Maviray/pdf/pull/129):

  | Run | Commit | Result |
  | --- | --- | --- |
  | [47701467172](https://github.com/Maviray/pdf/actions/runs/47701467172) | `7c80493` | Build passed: 2,808 of 2,808, 382 of 382 without ICU, and the allocation guard within its ceilings, the report at 133,140,208 bytes |
  | [47701467055](https://github.com/Maviray/pdf/actions/runs/47701467055) | `7c80493` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 21:03 to 22:04 UTC, with no finding |
