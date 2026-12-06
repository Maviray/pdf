# P3.4 Ligatures: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** when a style asks for them, text forms its font's standard ligatures, and they copy out as their letters. This works through the text engine's preparation, line breaking, drawing and the font's ToUnicode. A damaged GSUB is reported once. The default stays off, so no document changes yet (RG-01).

**Architecture:**
- **Preparation** gains a ligature pass, `Text/GlyphLigatures.cs`. It runs after each code point has its glyphs and its font (TX-04), and before P3.3's kerning, which kerns its result.
- **Where a ligature's glyph goes:** in its first cluster. The other clusters it covers keep their text and draw nothing. A line never ends inside a ligature.
- **How it copies out:** a ligature glyph carries a 2-byte index into its paragraph's ligature texts. The canvas encodes it by glyph and text, and the font's ToUnicode maps its CID to the text's code points (F-07 amended).
- **The public switch** `Ligatures(bool)` resolves into `SpanStyle.Ligatures`.
- **The diagnostic** for GSUB comes from `TextElement.Report`, beside kerning's.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; the existing validators.

**Spec:** [P3 Kerning, ligatures and benchmarks](../specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md):
- KL-01's `Ligatures`;
- KL-02's ligatures and drawing (the ToUnicode change);
- KL-03 and KL-04 as they apply to ligatures;
- RG-01, which keeps the default off.

Work item [#124](https://github.com/Maviray/pdf/issues/124). Branch `feature/124-ligatures`, cut from `develop` at `3d477a2`, in worktree `scratchpad/wt34`. The maintainer approved this plan on 2026-12-06 ("approved. proceed"). The [execution log](../execution-logs/2026-12-06-issue-124-ligatures.md) records how it was built.

## Global Constraints

- **Nothing changes by default.** The built-in default is no ligatures until P3.5 (RG-01).
  - A span without ligatures forms none and allocates nothing more.
  - The nine gate files keep the SHA-256 values that P3.3's log lists.
- **KL-04:** a document whose default style sets `Kerning(false)` and `Ligatures(false)` is 0.6.0's, byte for byte.
- **The text engine's two steps stay** (T-14). Ligatures are made when a paragraph is prepared, and a fill works on cluster widths.
- **The allocation guard** stays within its ceilings, with the report near today's 133.1 MB.
- **The process rules hold:**
  - one type per file, tests first, `TreatWarningsAsErrors`;
  - text tests escape every non-ASCII character, comments included;
  - only the fluent API public, with XML docs on every public member, and `PublicApi.txt` listing them;
  - clean-room.

  Each task ends with one commit, with the subject `#124 <summary>`. The records are the last commit.

## Rulings made while planning

Measured on a throwaway copy of `develop` at `3d477a2`, and with fontTools 4.68.0 reading the fonts' GSUB.

1. **The fonts' `liga` lookups:**
   - **Noto Sans,** all four faces: lookup 41, IgnoreMarks, one subtable, in the font's order `f_f_l`, `f_f_i`, `fi`, `fl`, `f_f`.
     - The glyph IDs are `f_f` 1653, `fi` 1654, `fl` 1655, `f_f_i` 1656 and `f_f_l` 1657.
     - In Regular each ligature is exactly as wide as its letters (`fi` 602 = 344 + 258). In Bold they differ by up to 7 units.
     - U+FB00 to U+FB04 map to the same glyphs, so `fi` ligated and the character U+FB01 share glyph 1654. F-07's amendment is what keeps them apart.
   - **DejaVu Sans:** lookup 18, flags 0, the same five ligatures. `ff` and `ffi` are 31 units (of 2,048) narrower than their letters.
   - **The gates:** the invoice's and text gate's texts hold no `ff`, `fi` or `fl`, so turning ligatures on doesn't change them. The two gates' KL-04 tests therefore check both switches off, and only kerning changes them.
2. **Where a ligature can form** (`GlyphLigatures.Form`):
   - **Runs:** it works on runs of consecutive code points with one span and one font index, in a span whose style has `Ligatures`, letter spacing 0, and a font with `liga` lookups.
   - **Candidates:** within a run, a candidate is a cluster of exactly one glyph that isn't `.notdef`. Neighbouring candidates chain, unless:
     - a break opportunity lies between them (`BreakOpportunities.Find`, computed once in `Prepare` and passed to both passes);
     - or the earlier one holds U+200C.

     A cluster without glyphs (a soft hyphen, U+200C alone, a break character) or with two (`f` and U+0301) ends a chain. So a mark the lookup would skip keeps its letters apart.
   - **Lookups:** each lookup, in order, walks each chain of two or more candidates. At each position, the first ligature `LigatureLookup.TryMatch` gives is formed, and the walk goes on after it. A later lookup sees earlier ligatures as single glyphs, which it may join (OpenType's order).
   - **A ligature is skipped when:**
     - it takes one glyph only;
     - its glyph is `.notdef`;
     - it would cover more than 16 clusters in all (OT-02's bound, across lookups);
     - its paragraph already holds 65,535 distinct ligature texts.
3. **What a ligature leaves in a prepared paragraph:**
   - **The first cluster's glyph** becomes the ligature, with these fields:
     - its advance at the span's size;
     - `CodePoint` stays the first letter's;
     - `Ligature`, its text's index.
   - **The other clusters** keep their text, and draw nothing: no glyph, no width. They *continue* the ligature.
   - **The text** is the code points of the component glyphs, in order: what they copy out as unligated. It is NFC, because the text is, and each component is a whole cluster.
   - **The arrays:** they are rebuilt only when a ligature forms. Otherwise preparation keeps 0.6.0's arrays and allocates nothing more (KL-04).
   - **Kerning** (`GlyphKerning.Measure`) runs on the result, so a ligature kerns as one glyph.
4. **The 2-byte index.** `PreparedGlyph` and `PositionedGlyph` gain `ushort Ligature { get; init; }`: 0 for a glyph that isn't a ligature, else the 1-based index into the paragraph's texts (`PreparedParagraph.LigatureText(ushort)`). Both get `[StructLayout(LayoutKind.Auto)]`, so the field fits in their padding: 16 and 24 bytes, as today.
   - **Measured:** with a `string?` field instead, the guard's report rose from 133.05 MB to 156.2 MB, past its 146.3 MB ceiling. With the index, it is 133.2 MB.
   - **A test** pins the two sizes.
5. **Filling** (KL-02: a line never breaks inside a ligature):
   - **Break opportunities:** there is none inside a ligature by construction (ruling 2).
   - **A cut** (T-09): its shortest line is no longer one cluster. It is the first cluster with the rest of its ligature.
     - **Longer cuts need no change.** A continuing cluster adds no width, so an end inside a ligature is exactly as wide as the end after it, and the scan takes the last end that fits. The whole segment is checked first.
     - **Worked by hand:** `aaffib` at 20 pt and at 15 pt already cuts after `ffi` and before it. Only `ffib` at 3 pt cuts inside today, after one `f`.
   - **A fill from inside a ligature** (`Fill(width, from)`) starts at the ligature's first cluster. `TextElement` never asks for one, since its pages start at line starts.
   - **Line ranges** cover the continuing clusters, so a line's text holds all the ligature's letters.
   - **Decorations** run over the ligature glyph.
   - **Justification:** a continuing cluster isn't drawn, so it is neither a word nor a stretchable space, with no new code.
6. **Copy-out** (KL-02 drawing; F-07 amended):
   - **`EmbeddedFont.Encode(ushort glyphId, string text)`** gives the CID for the glyph drawn for that text, a new one for a new pair.
     - Text of one code point gets the same CID as `Encode(glyphId, codePoint)`.
     - Longer text is kept in a second dictionary, so the one-code-point path allocates nothing new.
     - It refuses empty text, an unpaired surrogate, and text of more than 256 UTF-16 units (a `bfchar` destination is at most 512 bytes).
   - **`ToUnicodeCMap.Build(IReadOnlyList<string> texts)`** replaces the code point list. Each destination is the text's UTF-16 units in hex, run together. One code point writes exactly what it writes today.
   - **The callers:** `PdfCanvas.DrawTextLine` and the tests' `LayoutPainter` encode a ligature glyph by `layout.Source.LigatureText(glyph.Ligature)`.
7. **The public switch** (KL-01): `TextStyle Ligatures(bool value = true)` and `TextSpanBuilder Ligatures(bool value = true)`.
   - It is inherited like any style value, through `TextStyle.IsLigated`, `Over` and `ResolvedTextStyle.Ligatures` (its last positional parameter, with `BuiltIn` false).
   - `SpanStyle` gains `bool ligatures = false` as its last constructor parameter.
   - The `TextStyle` summary's list of defaults says "no kerning and no ligatures".
8. **The diagnostic** (KL-03):
   - **When:** `TextElement.Report` raises `FontFeaturesIgnored` for GSUB, for each span with ligatures and each font it draws with: `{name}'s GSUB table can't be read, so its text has no ligatures.`
   - **GDEF isn't reported for ligatures:** they skip nothing (KL-02), and GDEF only decides whether a lone mark's cluster can start one.
   - `DiagnosticKind.FontFeaturesIgnored`'s summary names GSUB and ligatures.
9. **KL-04's tests** become `ShapingOffKeepsTheInvoiceGate` and `ShapingOffKeepsTheTextGate`, with both switches off.
   - `KerningOffTests.cs` is renamed `ShapingOffTests.cs`.
   - They keep `25c3d2ce…` and `58c1f7f4…`, and kerning on still changes them (ruling 1).
10. **The ligature test font** (`Text/LigatureTestFont.cs`) builds on `LayoutTestFont`:
    - **Glyphs:** `f` 7 (400 units), `i` 8 (200), `l` 9 (200), `ff` 10 (750), `fi` 11 (550), `fl` 12 (550), `ffi` 13 (900) and `ffl` 14 (900). At size 10, `f` is 4 pt, `fi` 5.5 pt and `ffi` 9 pt, and a letter is still 5 pt.
    - **Its GSUB:** one type-4 lookup, flags 0, under `liga` for `latn`: `ffi`, `ffl`, `ff`, `fi` and `fl`, in that order.
    - **Mapping `f`, `i` and `l` anew:** `TestFontBuilder.Map` replaces an earlier mapping of the same code point. Today a second mapping writes overlapping cmap segments.
    - **`Create(byte[]? gsub = …, Action<TestFontBuilder>? change = null)`** takes another GSUB, or none (null).
11. **The fuzz target** (P3.3 plan, ruling 8) shapes its fixed text through the text engine, with kerning and ligatures on, instead of calling the ligature lookups on it directly.
    - Glyphs 0 to 63 still go to each lookup directly, to reach sequences no text maps to.
    - **New finding:** the shaped text, copied out through `LigatureText`, must equal the unshaped text's copy-out, line by line at infinite width.
    - `ExerciseLayout` returns `(int Ligatures, int KernedPairs, double ShapedWidth, double PlainWidth)`, its ligatures counted from the shaped fill.
12. **P3.3's deferred minors.** Five of the seven are in Task 7, as for P3.2's minors in P3.3; strike Task 7 to leave them. The two left:
    - the second-advance give-back is a behaviour call for P3.5's renders;
    - the early-stop bound under a negative kerned advance needs a hostile font.

## Review Focus

1. **A ligated word too wide for its line:** the cut lands after the whole ligature or before it, never inside, and the next line draws the rest (Task 2).
2. **A ligature chained across lookups in a hostile font:** at most 16 letters per ligature, and the copy-out equals the text (Tasks 1 and 6).
3. **Ligatures, kerning and justification together:** a justified, kerned, ligated line still ends at the edge, and a ligated paragraph refilled at its measured width keeps its lines (Task 2).
4. **`fi` ligated and U+FB01 in one document:** two CIDs on one glyph, each copying out as itself (Task 3).
5. **A document with a damaged GSUB** raises one diagnostic with ligatures on, and none with them off or with kerning only (Task 5).

---

### Task 1: Ligatures in a prepared paragraph

**Files:**
- Create: `src/Maviray.Pdf/Text/GlyphLigatures.cs`; `src/Maviray.Pdf/Text/LigatedGlyphs.cs`; `tests/Maviray.Pdf.Tests/Text/LigatureTestFont.cs`; `tests/Maviray.Pdf.Tests/Text/LigatureTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Text/SpanStyle.cs`, `PreparedGlyph.cs`, `PositionedGlyph.cs` and `PreparedParagraph.cs`;
  - `tests/Maviray.Pdf.Tests/Fonts/TestFontBuilder.cs` (`Map`);
  - `tests/Maviray.Pdf.Tests/Text/LayoutTestFont.cs` (`Style`'s `ligatures`).

**Interfaces:**
- Consumes: P3.2's `TrueTypeFont.Layout.LigatureLookups` and `LigatureLookup.TryMatch`; P3.3's `GlyphKerning.Measure`.
- Produces:
  - `SpanStyle(…, bool kerning = false, bool ligatures = false)` and `bool SpanStyle.Ligatures`;
  - `ushort PreparedGlyph.Ligature` and `ushort PositionedGlyph.Ligature`;
  - `internal static LigatedGlyphs? GlyphLigatures.Form(IReadOnlyList<TextSpan> spans, int[] codePointStarts, int[] codePointSpans, int[] codePointFonts, bool[] clusterStarts, LineBreakKind[] breaks, string text, int[] glyphStarts, PreparedGlyph[] glyphs)`, null when none forms;
  - `internal sealed record LigatedGlyphs(int[] GlyphStarts, PreparedGlyph[] Glyphs, bool[] Continues, string[] Texts)`:
    - `Continues` is per code point: whether its cluster continues a ligature;
    - `Texts[n - 1]` is ligature `n`'s text;
  - `string PreparedParagraph.LigatureText(ushort ligature)`, which throws `ArgumentOutOfRangeException` for 0 or an index past the texts.

- [ ] **Step 1: the failing tests,** in `LigatureTests`, at size 10 on `LigatureTestFont` (ruling 10), with ligatures on unless named:
  - **`EachLigatureForms`:** `fi fl ff ffi ffl` gives one glyph per word: 11, 12, 10, 13 and 14. Their `LigatureText`s are `fi`, `fl`, `ff`, `ffi` and `ffl`.
  - **`ALigatureBelongsToItsFirstCluster`:** `afib` gives:
    - the glyphs `Letter` at x 0, 11 at x 5, and `Letter` at x 10.5, with a width of 15.5;
    - `GlyphsAt(1)` is [11], and `GlyphsAt(2)` is empty.
  - **`ALaterLookupJoinsALigature`:** with lookups `[f f]` to 10, then `[10 i]` to 13, `ffi` is glyph 13, with text `ffi`.
  - **`ALigatureTakesAtMostSixteenLetters`** (Review Focus 2), with glyphs 15 to 19 added:
    - **The lookups:** `[f f]` to 15, `[15 15]` to 16, `[16 16]` to 17, `[17 17]` to 18, and `[18 f]` to 19.
    - **The results:** 16 `f`s give glyph 18. 17 give glyph 18 and an `f`.
  - **`NoLigatureForms`,** a theory. Each stays unligated, and no glyph has a `Ligature`:
    - `f­i` and `f‌i` give 2 glyphs;
    - `f́i` and `fí` give 3 glyphs.
  - **`NoLigatureFormsWhereALineCanBreak`:** with a ligature `[-, f]` to 11, `a-f` keeps 3 glyphs. Its break opportunity before `f` is asserted, as a control.
  - **`NoLigatureFormsWithANotdef`:** with a ligature `[f, 0]` to 11, `f中` keeps `f` and `.notdef`.
  - **`NoLigatureFormsAcrossSpansOrFontsOrWithLetterSpacing`:**
    - `f` and `i` in two spans;
    - `fi` with a letter spacing of 0.1;
    - `fi` where the span's own font maps only `f`, with the ligature font as its fallback.

    Each gives 2 glyphs.
  - **`ASpanWithoutLigaturesIsUntouched`:** `office` with ligatures off gives the same glyphs, `X` and width as in the same font without a GSUB, compared exactly.
  - **`ALigatureIsKernedAsOneGlyph`:** with a GPOS that kerns `(11, W)` by −100, `fiW` kerned and ligated gives:
    - glyph 11 with `ExtraAdvance` −1;
    - `W` at x 4.5;
    - a width of 13.5.
  - **`NotoSansMakesItsFiveLigatures`:** `fit flat off office waffle` in Noto Sans Regular has glyphs 1654, 1655, 1653, 1656 and 1657, once each, with their texts.
    - The line is as wide as with ligatures off, within 1e-9 (ruling 1).
  - **`GlyphRecordsKeepTheirSize`:** `Unsafe.SizeOf<PreparedGlyph>()` is 16, and `Unsafe.SizeOf<PositionedGlyph>()` is 24 (ruling 4).
  - **Expected:** a build failure on `ligatures`.
- [ ] **Step 2: implement.**
  - **The pieces:** `GlyphLigatures.Form` as rulings 2 and 3 say, `LigatedGlyphs`, `SpanStyle.Ligatures`, and the two `Ligature` fields with `[StructLayout(LayoutKind.Auto)]`.
  - **In `Prepare`:** `Form` runs between `ResolveCodePoints` and `GlyphKerning.Measure`. Its result replaces the glyph arrays and keeps the texts, and `Place` copies `Ligature` onto each `PositionedGlyph`.
  - **Buffers:** chain buffers are allocated once per paragraph, and only when a chain of two candidates exists in a run that ligates.
- [ ] **Step 3: the tests pass:** `dotnet test --project tests/Maviray.Pdf.Tests --filter-namespace "Maviray.Pdf.Tests.Text"`. The existing text tests still pass, unchanged.
- [ ] **Step 4:** commit `#124 form ligatures in a prepared paragraph`.

### Task 2: Ligatures in line breaking, cuts, justification and fills

**Files:**
- Modify: `src/Maviray.Pdf/Text/PreparedParagraph.cs`; `tests/Maviray.Pdf.Tests/Text/LigatureTests.cs`; `tests/Maviray.Pdf.Tests/Text/RoundTripTests.cs`.

**Interfaces:**
- Consumes: Task 1's `LigatedGlyphs.Continues`, held per cluster in preparation.

- [ ] **Step 1: the failing tests,** on `LigatureTestFont` at size 10:
  - **`ACutTakesAWholeLigatureAtLeast`** (Review Focus 1): `ffib` at width 3 gives `ffi` (9, overflowing), then `b`. Today the first line ends after one `f`, and the next starts at a cluster that draws nothing.
  - **`AFillFromInsideALigatureStartsAtIt`:** in `a ffi`, `Fill(100, 3)` gives one line, starting at 2.
  - **The controls,** which pass before Step 2 by ruling 5's tie, and pin it:
    - **`ALineNeverBreaksInsideALigature`:** `ffiffiffi` at width 20 gives (start, length) (0, 6), width 18, then (6, 3), width 9;
    - **`ACutEndsAfterALigatureThatFits`:** `aaffib` at width 20 gives `aaffi` (19), then `b`;
    - **`ACutFallsBeforeALigatureThatDoesntFit`:** `aaffib` at width 15 gives `aa` (10), then `ffib` (14);
    - **`AnUnderlineRunsUnderALigature`:** underlined `ffi` gives one decoration, at x 0 and 9 wide;
    - **`AJustifiedLineOfKernedLigaturesEndsAtTheEdge`** (Review Focus 3): `ffiWa ffiWa ffiWa ffiWa ffiWa` is kerned, ligated and justified at width 60, with a GPOS that kerns `(13, W)` by −100. Each word is 22 pt, so the lines hold two, two and one words, and the first two end at 60 within 1e-9.
  - **`ShapedTextRoundTripsToo`,** in `RoundTripTests` (Review Focus 3):
    - **The fonts:** the round trip's two fonts become ligature fonts with its kerning GPOS. Its alphabet already has `f`, `i` and `l`.
    - **The spans** have kerning and ligatures on, and half of them letter spacing 0, so ligatures form.
    - **The other round-trip tests** keep their fonts.
  - **Expected:** the first two fail; the controls pass, which the ledger records.
- [ ] **Step 2: implement.**
  - **Continuing clusters,** held per cluster from `LigatedGlyphs.Continues`, in an array that is empty when no ligature formed.
  - **`Cut`:** its shortest line extends to the end of the first cluster's ligature.
  - **`ClusterAt`:** it maps a continuing cluster to its ligature's first cluster.
- [ ] **Step 3: mutants.** Each must turn a test red:
  - "the shortest cut is one cluster";
  - "a fill starts at the cluster it is given".
- [ ] **Step 4: the tests pass:** the text namespace, as in Task 1, with `SEED` unset and then fixed at three values.
- [ ] **Step 5:** commit `#124 never break a line inside a ligature`.

### Task 3: A ligature copies out as its letters

**Files:**
- Modify:
  - `src/Maviray.Pdf/Writer/EmbeddedFont.cs` and `ToUnicodeCMap.cs`;
  - `tests/Maviray.Pdf.Tests/Text/LayoutPainter.cs`;
  - `tests/Maviray.Pdf.Tests/Writer/EmbeddedFontTests.cs`, `ToUnicodeCMapTests.cs` and `EmbeddedFontObjectsTests.cs`;
  - `tests/Maviray.Pdf.Tests/Text/TextLayoutPdfTests.cs`.

**Interfaces:**
- Consumes: Task 1's `PositionedGlyph.Ligature` and `PreparedParagraph.LigatureText`.
- Produces: `ushort EmbeddedFont.Encode(ushort glyphId, string text)` and `byte[] ToUnicodeCMap.Build(IReadOnlyList<string> texts)`.

- [ ] **Step 1: the failing tests:**
  - **`ALigatureGetsACidOfItsOwn`** (Review Focus 4): on Noto Sans Regular, `Encode(1654, "fi")` is 1, `Encode(1654, 0xFB01)` is 2, and `Encode(1654, "fi")` is 1 again. `Encode(g, "a")` equals `Encode(g, 'a')`.
  - **`EncodeRefusesABadText`:**
    - null text throws `ArgumentNullException`;
    - `""`, `"\uD800"` and 257 `a`s throw `ArgumentException`.
  - **`ALigatureMapsToItsLetters`:** `Build(["", "A", "fi", "\U0001F600x"])` holds `<0002> <00660069>` and `<0003> <D83DDE000078>`.
  - **The existing ToUnicode tests** take strings and keep their expected text exactly, so a one-code-point CMap's bytes are unchanged.
  - **`ALigatedParagraphCopiesOutAsItsText`,** in `TextLayoutPdfTests`:
    - **The text:** `fit flat off office waffle` and `ﬁx`, in Noto Sans Regular, ligated, painted by `LayoutPainter`.
    - **The checks:**
      - the file passes qpdf;
      - pdftotext's and PDFium's text equal the source, `ﬁ` included;
      - the font's ToUnicode has a `bfchar` of two or more code points.
  - **Expected:** a build failure on `Encode(ushort, string)`.
- [ ] **Step 2: implement** as ruling 6 says, for `EmbeddedFont`, `ToUnicodeCMap` and `LayoutPainter`. `EmbeddedFont` keeps each CID's text as a string for `ToUnicodeCMap`. `PdfCanvas` follows in Task 4, whose test reaches it.
- [ ] **Step 3: the tests pass:** `dotnet test --project tests/Maviray.Pdf.Tests --filter-namespace "Maviray.Pdf.Tests.Writer"` and the text namespace.
  - Every validator runs, so poppler goes first on `PATH`.
  - If pdftotext folds U+FB01 into `fi`, rule on it in the ledger, and assert U+FB01's own CID in the ToUnicode instead.
- [ ] **Step 4:** commit `#124 copy a ligature out as its letters`.

### Task 4: `Ligatures(bool)`

**Files:**
- Modify:
  - `src/Maviray.Pdf/Fluent/TextStyle.cs` and `TextSpanBuilder.cs`;
  - `src/Maviray.Pdf/Elements/ResolvedTextStyle.cs` and `TextElement.cs`;
  - `src/Maviray.Pdf/Drawing/PdfCanvas.cs`;
  - `src/Maviray.Pdf/PublicApi.txt`;
  - `tests/Maviray.Pdf.Tests/Fluent/TextStyleTests.cs` and `TextBuilderTests.cs`.

**Interfaces:**
- Consumes: Task 1's `SpanStyle.Ligatures`; Task 3's `EmbeddedFont.Encode(ushort, string)`.
- Produces: `TextStyle Ligatures(bool value = true)`, `TextSpanBuilder Ligatures(bool value = true)` and `ResolvedTextStyle.Ligatures`.

- [ ] **Step 1: the failing tests:**
  - **`LigaturesAreInheritedAndUndone`,** as `KerningIsInheritedAndUndone`:
    - inherited `Ligatures()` resolves true;
    - a span's `Ligatures(false)` undoes it;
    - nothing set resolves false;
    - a style with `Ligatures()` isn't `BuiltIn`.
  - **`ALigatedSpanDrawsLigatures`:**
    - `office` at 10 pt in Noto Sans with `Ligatures()` draws 4 glyphs, 1656 the second;
    - without it, 6;
    - `SpanStyle.Ligatures` follows.
  - **`ALigatedSpanCopiesOut`:** a document built through the fluent API, as `TextBuilderTests` builds one, with `office waffle` in a span with `Ligatures()`. pdftotext's text equals the source.
    - Until `PdfCanvas` encodes by text, the ligature copies out as its first letter: `ofce wafe`.
  - **Expected:** a build failure.
- [ ] **Step 2: implement** as ruling 7 says, and `PdfCanvas.DrawTextLine` as ruling 6 says, with XML docs on both methods:
  - **`TextStyle.Ligatures`:** "Standard ligatures, or none to undo inherited ones: `fi`, `fl`, `ff`, `ffi` and `ffl` drawn as one glyph where the font has it, from its OpenType `liga` feature. A font without them draws as before. A ligature copies out, and is found by search, as its letters. None forms across a change of span or font, where a line can break, or with letter spacing."
  - **`PublicApi.txt`** lists both.
- [ ] **Step 3: the tests pass:** `dotnet test --project tests/Maviray.Pdf.Tests --filter-namespace "Maviray.Pdf.Tests.Fluent"`, with every validator.
- [ ] **Step 4:** commit `#124 add Ligatures(bool)`.

### Task 5: The GSUB diagnostic, and KL-04

**Files:**
- Modify:
  - `src/Maviray.Pdf/Elements/TextElement.cs` and `src/Maviray.Pdf/Fluent/DiagnosticKind.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/FontFeaturesIgnoredTests.cs` and `tests/Maviray.Pdf.Tests/Text/TextGateTests.cs`;
  - `tests/Maviray.Pdf.Tests/Text/TextGateText.cs` (`MixedSpans`' `ligatures`).
- Rename: `tests/Maviray.Pdf.Tests/Invoice/KerningOffTests.cs` to `ShapingOffTests.cs`.

**Interfaces:**
- Consumes: Task 4.

- [ ] **Step 1: the failing tests:**
  - **`ADamagedGsubIsReportedWithLigatures`** (Review Focus 5): with ligatures on, it raises one diagnostic over two pages: `TestFont-Regular's GSUB table can't be read, so its text has no ligatures.`
  - **`ADamagedGsubIsSilentWithoutLigatures`:**
    - with ligatures off, nothing is raised;
    - with kerning only, nothing about GSUB.
  - **`ShapingOffKeepsTheInvoiceGate`** and **`ShapingOffKeepsTheTextGate`:** with `Kerning(false)` and `Ligatures(false)`, the invoice keeps `25c3d2ce…` and the text gate `58c1f7f4…`. With kerning on, they differ (ruling 9).
  - **Expected:** the GSUB test fails, and the renamed gate tests pass. They pin KL-04 for P3.5, so the "pass at once" ruling goes in the ledger.
- [ ] **Step 2: implement** ruling 8. `Report`'s loop covers spans that kern or ligate. Each table's effect is given only for a feature the span uses.
- [ ] **Step 3: the suite passes:** `dotnet test --project tests/Maviray.Pdf.Tests`, with every validator.
  - The nine gate files keep their hashes.
  - The guard stays within its ceilings: `dotnet run -c Release --project benchmarks/Maviray.Pdf.Benchmarks -- guard`.
- [ ] **Step 4:** commit `#124 report a damaged GSUB, and pin KL-04 for both switches`.

### Task 6: The fuzz target shapes through the text engine

**Files:**
- Modify: `tests/Maviray.Pdf.Fuzz/FuzzTargets.cs`; `tests/Maviray.Pdf.Tests/Fuzz/FuzzTargetsTests.cs`.

**Interfaces:**
- Consumes: Tasks 1 to 3.

- [ ] **Step 1: the failing tests:**
  - **`TheFontTargetShapesTheFixedText`:** it reads its ligature count from the shaped fill. In Noto Sans it is at least 4: `ffi`, `ffl`, `ff` and `ffl`.
  - **`TheFontTargetFillsTheFixedTextShaped`:** `ShapedWidth` is less than `PlainWidth` minus 1.
  - **Expected:** a build failure on `ShapedWidth`.
- [ ] **Step 2: implement** ruling 11, with the class summary and `ExerciseLayout`'s doc comment wrapped at 120 characters.
- [ ] **Step 3: the tests pass:** `dotnet test --project tests/Maviray.Pdf.Tests --filter-namespace "Maviray.Pdf.Tests.Fuzz"` and `--filter-namespace "Maviray.Pdf.Tests.Fonts"`.
  - The harness builds with no warnings: `dotnet build tests/Maviray.Pdf.Fuzz -c Release`.
  - **The copy-out check's mutant:** "a ligature's text drops its last letter" makes the corpus replay fail, with `InvalidOperationException` from the Noto Sans seeds.
- [ ] **Step 4:** commit `#124 shape the fuzz target's text through the engine`.

### Task 7: P3.3's minors

**Files:**
- Modify:
  - `src/Maviray.Pdf/Text/GlyphKerning.cs` and `src/Maviray.Pdf/Elements/TextElement.cs`;
  - `src/Maviray.Pdf/Layout/DiagnosticSink.cs` (doc line 8);
  - `tests/Maviray.Pdf.Tests/Text/KerningTests.cs`, `tests/Maviray.Pdf.Tests/Text/TextGateTests.cs` (the misplaced comment) and `tests/Maviray.Pdf.Tests/Fluent/FontFeaturesIgnoredTests.cs`.

- [ ] **Step 1: the failing tests:**
  - **`AFallbackRunKernsAcrossASoftHyphen`:**
    - **The setup:** a span whose own font maps only the space, with the kerned font as its fallback.
    - **The check:** `a­W` on one line kerns `a` and `W` by −1 pt.
    - **Why it fails today:** the soft hyphen, without glyphs, resolves to font 0 and ends the fallback's run.
  - **`GdefIsReportedOnlyWhereKerningUsesIt`:**
    - with a damaged GDEF and a GPOS without `kern` lookups, kerning raises nothing;
    - with a `kern` lookup, it raises GDEF's message.

    `EachDamagedTableIsReported` gains a GPOS `kern` lookup, so its GDEF message stays.
  - **`MeasuringAFontWithoutKerningAllocatesNothing`:**
    - **The call:** `GlyphKerning.Measure`, called directly on two glyphs, in a span that kerns, in a font with no lookups and no legacy table.
    - **The checks:** it returns an empty array, and allocates 0 bytes on the thread after a warm-up call.
    - **Why it fails today:** it allocates its units array first.
  - **`MeasuringAllocatesOnlyItsArrays`:** in the kerned font, the same call allocates exactly what an `int[2]` and a `double[2]` allocate, measured the same way. Today the lookups' enumerator adds to it.
  - **Expected:** all four fail.
- [ ] **Step 2: implement.**
  - **Runs:** in `Measure`, a code point without glyphs doesn't end a run, matching P3.3's ruling 2.
  - **Allocations:** a run whose font has no kerning data allocates nothing, and the lookups are walked by index, without an enumerator.
  - **The diagnostic:** `Report` gives GDEF's effect only when the font has `kern` lookups.
  - **The tidying:**
    - the misplaced comment moves to `NoBreakSpacesKeepTheirNeighboursOnOneLine`;
    - `DiagnosticSink`'s doc line 8 is wrapped at 120 characters.
- [ ] **Step 3: the suite passes,** with every validator.
  - The gate files keep their hashes.
  - The guard is run, and its four figures are recorded.
- [ ] **Step 4:** commit `#124 fix P3.3's minors`.

### Task 8: The records

- [ ] Write `docs/releases/0.7.0/execution-logs/2026-12-06-issue-124-ligatures.md`, as P3.3's log is written: each task's red and green, every ruling with its cost, the review, the deferred minors, and the guard's figures.
- [ ] Mark this plan's status in its header, and #124 in review in `docs/releases/0.7.0/README.md`, with #123 merged in #128.
- [ ] Commit `#124 record P3.4`. The CI record follows the PR's first runs, in its own commit.
