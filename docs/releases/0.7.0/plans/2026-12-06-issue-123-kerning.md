# P3.3 Kerning: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** text is kerned by its font's pair adjustments when a style asks for it, through the text engine's preparation, widths, line ends, justification and drawing. A damaged table is reported once. The default stays off, so no document changes yet (RG-01). P3.2's five deferred minors are fixed too.

**Architecture:**
- **Preparation** gains a kerning pass, `Text/GlyphKerning.cs`. It runs after each code point has its glyphs and its font (TX-04), and gives every glyph the kerning after it, in points, from P3.2's `FontLayout`.
- **Clusters:**
  - **Between clusters:** the kerning after a cluster's last glyph is held as that cluster's kerning. Like letter spacing, it is given back at a line's end.
  - **Inside a cluster:** kerning after any other glyph is part of the cluster's width.
- **Placement** adds kerning to each glyph's extra advance, which the writer already draws in `TJ` (T-13).
- **The public switch** `Kerning(bool)` resolves into `SpanStyle.Kerning`.
- **The diagnostic** comes from `TextElement.Report`.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; the existing validators.

**Spec:** [P3 Kerning, ligatures and benchmarks](../specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md):
- KL-01's `Kerning`;
- KL-02's kerning and drawing;
- KL-03 and KL-04;
- RG-01, which keeps the default off.

Work item [#123](https://github.com/Maviray/pdf/issues/123). Branch `feature/123-kerning`, cut from `develop` at `becbff1`. The maintainer approved this plan ahead of writing it ("include minors. approved", 2026-12-06).

## Global Constraints

- **Nothing changes by default.** The built-in default is no kerning until P3.5 (RG-01).
  - A span that doesn't kern reads no layout table, and the numbers it adds are exactly those of 0.6.0.
  - The nine gate files keep the SHA-256 values that P3.1's log lists.
- **KL-04:** a document whose default style sets `Kerning(false)` is 0.6.0's, byte for byte.
- **The text engine's two steps stay** (T-14). Kerning is part of preparing a paragraph, and a fill works on cluster widths that include it.
- **The process rules hold:**
  - one type per file, tests first, `TreatWarningsAsErrors`;
  - only the fluent API public, with XML docs on every public member, and `PublicApi.txt` listing them;
  - clean-room.

  Each task ends with one commit, with the subject `#123 <summary>`. The records are the last commit.

## Rulings made while planning

1. **Noto Sans Regular's kerning, from fontTools** (P3.2's agreement script), in units of 1,000 per em:

   | Pair | `AV` | `To` | `Wa` | `Ty` | `LT` | `Yo` | `ТА` | `Τα` |
   | --- | --- | --- | --- | --- | --- | --- | --- | --- |
   | Units | −40 | −70 | −20 | −20 | −20 | −50 | −70 | −70 |

   - **`AVATAR`'s pairs** are −40, −40, −70, −70 and 0: −220 units, or −2.2 pt at 10 pt.
   - **First use:** reading Noto's layout costs about 17 ms once per font.
2. **`GlyphKerning.Measure`** (`Text/GlyphKerning.cs`) gives a `double[]`, one value per glyph: the points added after that glyph.
   - **Runs:** it works on runs of consecutive code points with one span and one font index, in a span whose style kerns. A run's glyphs are taken in order. Code points without glyphs, such as a soft hyphen, a break character or U+200C, don't end a run: their neighbours pair.
   - **Lookups:** each of the font's `KerningLookups` walks the run in turn, skipping the glyphs its `Filter` ignores. For each pair (p, q) that `TryGetAdjustment` applies to:
     - the first advance goes after the glyph just before q, which is p unless glyphs were skipped between them;
     - the second advance goes after q.

     So a mark stays over its base: the library positions no marks.
   - **The legacy table:** without lookups, `LegacyKerning.Adjustment` of each pair of adjacent glyphs goes after the first.
   - **Units:** they are summed per glyph, then scaled once by the span's size over the font's units per em.
3. **Where kerning enters the widths:**
   - **Between clusters:** the kerning after a cluster's last glyph is the cluster's kerning, beside its letter spacing in its width. A line's last drawn cluster gives both back (T-10, KL-02).
   - **Before a drawn hyphen:** the cluster before a hyphen drawn at a soft hyphen keeps its letter spacing, but not its kerning, whose pair is on the next line. The drawn hyphen itself isn't kerned.
   - **Inside a cluster:** the kerning after any other glyph is part of the cluster's width.
   - **The bound** that lets a fill stop early counts negative kerning, as it counts negative letter spacing.
   - **Zero kerning adds nothing,** so a span without kerning gives 0.6.0's numbers bit for bit.
4. **Placement:** a glyph's `ExtraAdvance` adds its kerning to what it has today:
   - its cluster's letter spacing;
   - a stretched space's share (TX-02), which goes on top of the kerned advances.

   A stretchable space keeps its kerning.
5. **The public switch** (KL-01): `TextStyle Kerning(bool value = true)` and `TextSpanBuilder Kerning(bool value = true)`.
   - It is inherited like any style value, through `TextStyle.IsKerned`, `Over` and `ResolvedTextStyle.Kerning`.
   - `BuiltIn` is false until P3.5.
   - `SpanStyle` gains `bool kerning = false` as its last constructor parameter, and `TextElement` passes it.
6. **The diagnostic** (KL-03):
   - **The type:** `DiagnosticKind.FontFeaturesIgnored = 3`, raised by `DiagnosticSink.FontFeaturesIgnored(TrueTypeFont font, string table, string path, int page, string message)`, once per font and table per document.
   - **When:** `TextElement.Report` raises it for each span that kerns, for each font the span draws with (`UsesFont`), and for each of `GDEF`, `GPOS` and `kern` in that font's `Layout.IgnoredTables`. GSUB's comes with ligatures, in P3.4.
   - **The messages:**
     - `{name}'s GPOS table can't be read, so its text isn't kerned.`
     - `{name}'s GPOS table can't be read, so its text is kerned by its kern table.` when `LegacyKerning` is read;
     - `{name}'s kern table can't be read, so its text isn't kerned.`
     - `{name}'s GDEF table can't be read, so its kerning skips no marks.`
   - **PDF/A:** it is a diagnostic there too, never an error.
   - **Without kerning:** a span that doesn't kern reads no layout, so a font with damaged tables says nothing.
7. **KL-04's test:** the invoice and text gates, built with kerning explicitly off, keep `25c3d2ce…` and `58c1f7f4…`. With kerning on, they differ. P3.5 keeps this test when the default changes.
8. **The fuzz target** (P3.2's ruling 15) also prepares and fills the fixed text with kerning on, through the text engine. Each line's width must be finite. The ligature lookups stay exercised directly until P3.4.
9. **P3.2's deferred minors:**
   - **Arrays:** `FontLayout` keeps arrays, not lists that a caller could cast back.
   - **No kept exception:** `TrueTypeFont.Layout` becomes `LazyThreadSafetyMode.PublicationOnly`, so an exception isn't kept. Threads that read it together may each read it, and all get the one published.
   - **The legacy table's extent:** a format-0 subtable is stepped over by its length when the length is at least 14 + 6n. It is stepped over by 14 + 6n when the length equals that modulo 65,536. Any other length is damage.
   - **A long line:** `FuzzTargets.cs`'s doc comment is wrapped.
   - **Missing summaries:** `FontLayout.Read`, `GlyphDefinitionTable.Read`, `PairAdjustmentLookup.Filter` and `LigatureLookup.Filter` get them.
10. **P3.2's CI record,** which #127 merged before, is added to its log in this branch's records, with #122 marked merged.

## Review Focus

1. **A mark between a kerned pair** (`V`, U+0301, `A`, under a lookup that ignores marks): the pair is kerned, and the kerning goes after the mark, so the mark stays over `V` (Task 1).
2. **A line that ends at a soft hyphen between a kerned pair:** the drawn hyphen follows the first letter with its letter spacing, but without the pair's kerning (Task 2).
3. **Large negative kerning:** every line is still the longest that fits, as `GreedyLineCheck` defines it, and a kerned line refilled at its own width keeps its breaks (T-09) (Task 2).
4. **Kerning with letter spacing and justification together:** each glyph's extra advance is their sum, and a justified line still ends at the edge (Task 2).
5. **A document with a damaged GPOS and no kerning** raises no diagnostic. With kerning, it raises one per table, however many pages draw the font (Task 4).

---

### Task 1: Kerned glyphs in a prepared paragraph

**Files:**
- Create: `src/Maviray.Pdf/Text/GlyphKerning.cs`; `tests/Maviray.Pdf.Tests/Text/KerningTests.cs`.
- Modify: `src/Maviray.Pdf/Text/SpanStyle.cs`, which gains `Kerning`, and `src/Maviray.Pdf/Text/PreparedParagraph.cs`.

**Interfaces:**
- Consumes: P3.2's `TrueTypeFont.Layout`, `PairAdjustmentLookup.TryGetAdjustment`, `LookupFilter.Ignores` and `LegacyKerningTable.Adjustment`.
- Produces:
  - `SpanStyle(…, IReadOnlyList<TrueTypeFont>? fallbacks = null, bool kerning = false)`, and `bool SpanStyle.Kerning`;
  - `internal static double[] GlyphKerning.Measure(IReadOnlyList<TextSpan> spans, int[] codePointSpans, int[] codePointFonts, int[] glyphStarts, PreparedGlyph[] glyphs)`.

- [ ] **Step 1: the failing tests,** in `KerningTests`. The layout test font gets a GPOS through `LayoutTestFont.Create` (P3.2's `TestLayoutTable` and `TestLayoutBytes`). The pairs are: letter (2) then W (6) −100 units, W then letter −50, at size 10, so −1 pt and −0.5 pt.
  - **`APairIsKernedAfterItsFirstGlyph`:** `aW` on one line gives `ExtraAdvance` −1 on `a`, `W` at x 4, and the line's width 13. Without kerning, `W` sits at x 5, and the width is 14.
  - **`EveryLookupAdds`:** two lookups giving the pair −100 and −30 make −1.3 pt.
  - **`TheLegacyTableKernsWithoutGpos`:** a `kern` table with the pair at −100 gives the same as the GPOS.
  - **`ASecondAdvanceGoesAfterTheSecondGlyph`:** value format 2 with an XAdvance of 20 adds 0.2 pt after `W`.
  - **`AMarkTheLookupIgnoresIsSkipped`** (Review Focus 1): with flag 0x0008 and a GDEF that makes the acute a mark, `a`, U+0301, `W` kerns −1 pt. The kerning is on the acute, so `a` keeps an extra of 0.
  - **`NothingIsKernedAcrossSpansOrFonts`:**
    - `a` and `W` in two spans with kerning on are not kerned;
    - a cluster that falls back to another font isn't kerned with its neighbours.
  - **`ASpanWithoutKerningIsUntouched`:** a span without kerning gives the same `X`, `ExtraAdvance` and width as 0.6.0, compared exactly.
  - **`NotoSansKernsAvatar`:** `AVATAR` in Noto Sans Regular at 10 pt is 2.2 pt narrower kerned than not, within 0.01 pt.
  - **Expected:** a build failure on `Kerning`.
- [ ] **Step 2:** implement `GlyphKerning`, `SpanStyle.Kerning`, and preparation's per-glyph kerning, as rulings 2 to 4 say, for an unbroken line.
- [ ] **Step 3: the tests pass:** `dotnet test --project tests/Maviray.Pdf.Tests --filter-namespace "Maviray.Pdf.Tests.Text"`. The existing text tests still pass, unchanged.
- [ ] **Step 4:** commit `#123 kern a prepared paragraph's glyphs`.

### Task 2: Kerning at line ends, in justification and in fills

**Files:**
- Modify: `src/Maviray.Pdf/Text/PreparedParagraph.cs`; `tests/Maviray.Pdf.Tests/Text/KerningTests.cs`.

**Interfaces:**
- Consumes: Task 1.

- [ ] **Step 1: the failing tests,** with the pairs of Task 1:
  - **`ALineGivesBackItsLastKerning`:** `aW aW` filled at a width that ends the first line after `aW`. The line is `aW`, 13 wide, and `W` has no extra. `aWa` at the width of `aW` breaks after `W`, with `W`'s −0.5 pt given back.
  - **`ASoftHyphenBetweenAPairDropsItsKerning`** (Review Focus 2): `a`, U+00AD, `W`, with letter spacing 1, broken at the soft hyphen. The hyphen follows `a` at `a`'s advance plus 1. Unbroken, `a`'s extra is 1 − 1 = 0.
  - **`JustificationSharesTheWidthOnTopOfKerning`** (Review Focus 4):
    - a justified line of kerned words ends at the width;
    - each stretched space's extra is its kerning plus its share;
    - with letter spacing 0.5, the extras are the sums.
  - **`FillsStayGreedyWithNegativeKerning`** (Review Focus 3): with a pair of −400 units, every line `GreedyLineCheck` checks is the longest that fits, at widths from 10 to 60 in steps of 0.5.
  - **`AKernedLineRefilledAtItsWidthKeepsItsBreaks`:** at each line's own width, the round trip of `RoundTripTests` holds with kerning on.
  - **`ACutLineGivesBackItsKerning`:** a word wider than its line, cut between clusters, has no kerning after its line's last cluster.
  - **Expected:** each fails on its kerning numbers.
- [ ] **Step 2:** implement ruling 3:
  - the cluster's kerning in `_prefixWidth`;
  - the give-back in `PlainWidth`;
  - the dropped kerning in `LineWidth` and `Place` at a drawn hyphen;
  - the negative bound in `LowestWidthFrom` and `_negativeAfter`.
- [ ] **Step 3: the text tests pass,** with Task 1's command.
- [ ] **Step 4:** commit `#123 give kerning back at line ends, and justify on kerned widths`.

### Task 3: `Kerning(bool)`

**Files:**
- Modify:
  - `src/Maviray.Pdf/Fluent/TextStyle.cs` and `Fluent/TextSpanBuilder.cs`;
  - `src/Maviray.Pdf/Elements/ResolvedTextStyle.cs` and `Elements/TextElement.cs`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - the tests' `Fluent/TextStyleTests.cs` and `Fluent/TextBuilderTests.cs`.

**Interfaces:**
- Consumes: Task 1's `SpanStyle.Kerning`.
- Produces: `TextStyle.Kerning(bool value = true)`, `TextSpanBuilder.Kerning(bool value = true)`, `ResolvedTextStyle.Kerning`, and `internal bool? TextStyle.IsKerned`.

- [ ] **Step 1: the failing tests:**
  - **Inheritance:** `Kerning()` is inherited, a span's `Kerning(false)` undoes it, and nothing set resolves to false.
  - **`AKernedSpanDrawsNarrower`:** in a document, `Text("AVATAR").Kerning()` lays out 2.2 pt narrower at 10 pt than `Text("AVATAR")`, as the element measures it.
  - **`PublicApiTests`** fails until `PublicApi.txt` lists both methods.
  - **Expected:** a build failure.
- [ ] **Step 2:** implement ruling 5. The XML docs say that kerning sets pairs such as `AV` and `To` as the font spaces them, from its GPOS `kern` feature or its `kern` table, and that `false` undoes an inherited one. `TextStyle`'s summary lists "no kerning" in the built-in default.
- [ ] **Step 3: the tests pass:** `dotnet test --project tests/Maviray.Pdf.Tests --filter-namespace "Maviray.Pdf.Tests.Fluent"`.
- [ ] **Step 4:** commit `#123 add Kerning to text styles and spans`.

### Task 4: The diagnostic, and KL-04

**Files:**
- Modify:
  - `src/Maviray.Pdf/Fluent/DiagnosticKind.cs`, `Layout/DiagnosticSink.cs` and `Elements/TextElement.cs`;
  - `PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Invoice/InvoiceDocument.cs`, which gains an optional `Func<TextStyle, TextStyle>? textStyle`, applied to its page default style;
  - `Text/TextGateTests.cs`, whose spans can kern.
- Create: `tests/Maviray.Pdf.Tests/Fluent/FontFeaturesIgnoredTests.cs`; `tests/Maviray.Pdf.Tests/Invoice/KerningOffTests.cs`.

**Interfaces:**
- Consumes: Task 3, and P3.2's `FontLayout.IgnoredTables` and `LegacyKerning`.
- Produces: `DiagnosticKind.FontFeaturesIgnored`.

- [ ] **Step 1: the failing tests.** The fonts are built ones registered under a family, with a damaged GPOS (version 2.0), with or without a `kern` table.
  - **`ADamagedGposIsReportedOnce`:** two pages draw kerned text in the font. One diagnostic, with the message `TestFont-Regular's GPOS table can't be read, so its text isn't kerned.`
  - **`TheLegacyTableIsNamedWhenItKerns`:** with a `kern` table, the message is `… so its text is kerned by its kern table.`
  - **`EachDamagedTableIsReported`:** a damaged GDEF and a damaged GPOS give two diagnostics, GDEF's message `… GDEF table can't be read, so its kerning skips no marks.`
  - **`WithoutKerningNothingIsReported`** (Review Focus 5): the same document, without `Kerning()`, raises none.
  - **`PdfAReportsIt`:** a PDF/A document raises it as a diagnostic, and is written.
  - **KL-04, `KerningOffKeepsTheGates`:**
    - the invoice built with `s => s.Kerning(false)` has SHA-256 `25c3d2ce92a107cde2f1707e8d22e01f6e969b2d8b4326ce8b48abf188ee9733`;
    - the text gate's paragraphs with kerning off write `58c1f7f4b82760c92aeda6cd3513fa64e4f7d8ca7a95ca17cabbd0fb3577c4c9`;
    - both differ with kerning on.
  - **Expected:** a build failure on `FontFeaturesIgnored`.
- [ ] **Step 2:** implement ruling 6, and add `FontFeaturesIgnored = 3` to `PublicApi.txt`, with its XML doc.
- [ ] **Step 3: the whole suite passes,** in Release, with the validators required, and the nine gate files keep their hashes.
- [ ] **Step 4:** commit `#123 report a font's unreadable layout tables, and keep 0.6.0's bytes without kerning`.

### Task 5: The fuzz target kerns through the text engine

**Files:**
- Modify: `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs` and `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs`.

- [ ] **Step 1: the failing test:** `TheFontTargetFillsTheFixedTextKerned`. For Noto Sans Regular, `ExerciseLayout` reports the fixed text's kerned width, which is narrower than its unkerned width.
  - **Expected:** a build failure on the new return value.
- [ ] **Step 2:** implement ruling 8. `ExerciseLayout` returns `(int Ligatures, int KernedPairs, double KernedWidth, double PlainWidth)`, from two fills at infinite width.
- [ ] **Step 3:** run `dotnet build tests/Maviray.Pdf.Fuzz -c Release`, which must build with no warnings. Then the fuzz and font tests pass, with the corpus replay and the damage sweeps.
- [ ] **Step 4:** commit `#123 fuzz kerning through the text engine`.

### Task 6: P3.2's deferred minors

**Files:**
- Modify:
  - `src/Maviray.Pdf/Fonts/Layout/FontLayout.cs`, `LegacyKerningTable.cs`, `GlyphDefinitionTable.cs`, `PairAdjustmentLookup.cs` and `LigatureLookup.cs`;
  - `src/Maviray.Pdf/Fonts/TrueTypeFont.cs`;
  - `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`;
  - the tests' `Fonts/Layout/LegacyKerningTableTests.cs` and `FontLayoutTests.cs`.

- [ ] **Step 1: the failing tests:**
  - **`APaddedSubtableIsSteppedOverByItsLength`:** a format-0 subtable whose length is 4 more than its pairs need, followed by another subtable. Both are read.
  - **`ALengthThatFitsNeitherWayIsRefused`:** a length below 14 + 6n that isn't its value modulo 65,536 is refused.
  - **`TheLayoutsListsAreArrays`:** each of `FontLayout`'s lists is an array.
  - **Expected:** the first and third fail. The second fails too, unless today's reading already refuses it.
- [ ] **Step 2:** implement ruling 9: the extent rule, the arrays, `PublicationOnly` with its doc comment, the wrapped line, and the four summaries.
- [ ] **Step 3: the layout tests pass,** and `ThreadsReadingTheLayoutTogetherShareIt` still does.
- [ ] **Step 4:** commit `#123 fix P3.2's deferred minors`.

### Task 7: Records

**Files:**
- Create: `docs/releases/0.7.0/execution-logs/<date>-issue-123-kerning.md`.
- Modify:
  - `docs/releases/0.7.0/README.md`: #122 merged in #127, and #123 in review;
  - P3.2's log, which gains its CI record, from `scratchpad/p32-ci-record.md`, the fuzz run filled in.

- [ ] **Nothing draws differently:** the nine gate files keep their hashes. `PublicApi.txt` changes by the two `Kerning` methods and the enum member only.
- [ ] **The log** records:
  - the commits, every ruling with its cost, and the mutants;
  - the review;
  - the CI runs, with the fuzz workflow's hour per target.
- [ ] **Commit** `#123 record P3.3`, with this plan. Open the pull request into `develop`, and record its CI runs.
