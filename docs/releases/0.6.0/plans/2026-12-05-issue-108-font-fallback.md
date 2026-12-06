# P2.20 Font fallback: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a style names fallback families, and each grapheme cluster its family lacks comes from the first of them that has it, with line spacing unchanged.

**Architecture:**
- **The text engine resolves glyphs per grapheme cluster.** A span's style carries its fonts in order. Each cluster takes the first font whose T-07 rules draw all of it, and the font it took travels with its glyphs into the glyph runs. A run splits where the font changes.
- **The first font alone gives a span's line metrics and decorations,** so the parts of the engine that measure lines don't change.
- **The PDF canvas embeds each run's own font.** A fallback that draws nothing is never embedded.
- **`TextStyle` and `TextSpanBuilder`** gain `FontFamily(family, params fallbacks)`, inherited as one value. The Text element resolves each family as it resolves the first, and reports a fallback's substituted face only when that fallback draws.

**Tech Stack:** .NET 10, C#, xUnit v3 on Microsoft.Testing.Platform; qpdf, poppler and veraPDF in the document tests.

**Spec:** [P2 Text, canvas and rendering checks](../specs/2026-12-05-p2-text-canvas-rendering-design.md), decision TX-04, TX-01's `FontFamily` overloads, and GT-01. Work item [#108](https://github.com/Maviray/pdf/issues/108). Branch `feature/108-font-fallback`, cut from `develop` at `b13b362`, the merge of P2.19 (#112).

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, no partial classes, tests first, only the fluent API public, XML docs on every public member, clean-room.
- **The public API grows by exactly** `TextStyle FontFamily(string family, params string[] fallbacks)` and `TextSpanBuilder FontFamily(string family, params string[] fallbacks)`. `PublicApi.txt` lists them.
- **GT-01:** a document that uses no fallback is written as in 0.5.0, byte for byte. The log compares the seven gate files with the [0.5.0 index](../../0.5.0/README.md).
- **The test font ships in no package** (spec, Constraints). It lives in the test project, with its licence beside it.
- **Each task ends with one commit,** subject `#108 <summary>`. The records are the last commit.
- **Worktree names** have at most 4 characters.

## Rulings made while planning

1. **`SpanStyle`** gains an optional `IReadOnlyList<TrueTypeFont>? fallbacks`, refusing a null entry with `ArgumentException`. Its new `Fonts` list holds `Font` first, then the fallbacks. `Font` stays the first font, and every metric that comes from it stays as it is: line height, ascent and descent, underline and strikethrough.
2. **Resolution per cluster.** Cluster starts are found before glyphs are resolved. Then, for each cluster:
   - its code points are resolved with T-07's rules in the first font of their span;
   - if any is `.notdef`, they are resolved again with each next font of the list, in order;
   - the first font that draws none of them as `.notdef` keeps them;
   - if no font does, the first font draws them, with its `.notdef`s reported as missing, as now.

   A cluster that straddles two spans, a base in one and a mark in the next, is resolved part by part: each part with its own span's list. Glyph runs are per span already, and a run has one size. Cost if wrong: such a cluster could draw its mark from another font than its base.
3. **Covered by every font.** Break characters, tabs, soft hyphens, default ignorables and controls never make a font fail a cluster, so they stay with whichever font the cluster takes. A tab draws the space of that font, or nothing.
4. **The font travels by index.**
   - Preparation keeps each code point's index into its span's `Fonts`.
   - `GlyphRun` gains `int FontIndex`, 0 by default, and `Place` starts a new run where the span or the font index changes.
   - `PositionedGlyph` and `PreparedGlyph` don't change.
5. **The soft hyphen's hyphen** comes from the first font of the span's list that has U+2010, else the first that has U+002D (TX-04). Its glyph run carries that font's index.
   - *Amended 2026-12-05, in P2.20's review:* it comes from the first font that has U+2010 or U+002D: that font's U+2010 if it has one, else its U+002D, as TX-04 and T-07 say. The first wording searched every font for U+2010 before any for U+002D, so a primary with U+002D alone drew a fallback's hyphen.
6. **`PreparedParagraph.UsesFont(int span, int fontIndex)`** says whether any glyph of that span comes from that font, so the Text element reports a fallback's substitution only when the fallback draws (TX-04).
7. **`PdfCanvas.DrawTextLine`** embeds `style.Fonts[run.FontIndex]`, and sets it at the span's size. The writer already embeds each font once, keyed by the font object, so a family named twice is embedded once.
8. **Fluent:**
   - **`TextStyle`** keeps the fallbacks beside `Family` and sets both in each `FontFamily` call: `FontFamily(string)` sets an empty list.
   - **`Over`** takes both from the parent only when the child sets no family, so the list is inherited as one value (TX-04).
   - **`ResolvedTextStyle`** gains `IReadOnlyList<string> Fallbacks`, empty for the built-in style.
   - **The checks:** a null array throws `ArgumentNullException`, and a null or blank entry throws `ArgumentException`, both with the parameter name `fallbacks`.
9. **The Text element** matches each fallback family as it matches the first.
   - An unregistered fallback throws the unregistered family's message, with that family's name.
   - A fallback's substituted face is kept with its span and index, and reported in the same words as the first family's, only when `UsesFont` says it draws.
10. **The test font is DejaVu Sans 2.37,** from the `dejavu-fonts-ttf-2.37.zip` asset of the `version_2_37` release of `dejavu-fonts/dejavu-fonts` on GitHub (SHA-256 `7576310b…908b0a`).
    - **`DejaVuSans.ttf`** (SHA-256 `7da195a74c55bef988d0d48f9508bd5d849425c1770dba5d7bfc6ce9ed848954`) and **`DejaVuSans-Bold.ttf`** (`e6476c1b80502924294eed40894c5b18e06c181444ca953e5334262df9c27724`) go, unmodified, in `tests/Maviray.Pdf.Tests/Fonts/DejaVu/`, with the release's `LICENSE` (`7a083b13…958a93`).
    - Both faces map ✓ ✗ ≤ ≥ → and U+0301, which Noto Sans lacks, and set `fsType` 0.
    - `TestFonts` finds them as it finds Noto Sans, and `TestFontsTests` checks their checksums.
    - F-12 lists DejaVu for the wider corpus.

## Review Focus

1. **A cluster split across two spans with different lists,** such as a base letter in one span and a combining mark in a span with another family: it lays out and draws without throwing, each part from its own span's fonts (Task 1).
2. **A justified line holding fallback glyphs:** the line still ends at the right edge, because the widths come from each glyph's own font (Task 1).
3. **The same family named as the family and a fallback,** or twice among the fallbacks: one embedded font, and no change to the glyphs (Task 2).
4. **A span that sets its own family under a page default with fallbacks:** it loses them, as in CSS, and a character only a fallback had is reported missing, not silently dropped (Task 2).
5. **PDF/A with fallback:** a character the fallback covers passes veraPDF, and one no font covers is still refused with E-04's error, naming the first font (Task 2).

---

### Task 1: Fallback in the text engine

**Files:**
- Create: `tests/Maviray.Pdf.Tests/Text/FallbackTests.cs`, `tests/Maviray.Pdf.Tests/Text/SymbolTestFont.cs`
- Modify: `src/Maviray.Pdf/Text/SpanStyle.cs`, `src/Maviray.Pdf/Text/PreparedParagraph.cs`, `src/Maviray.Pdf/Text/GlyphRun.cs`, `src/Maviray.Pdf/Drawing/PdfCanvas.cs`

**Interfaces, produced:**
- `SpanStyle(..., IReadOnlyList<TrueTypeFont>? fallbacks = null)` and `SpanStyle.Fonts`;
- `GlyphRun.FontIndex`;
- `PreparedParagraph.UsesFont(int span, int fontIndex)`.

- [ ] **Step 1: the test font.** `SymbolTestFont`, built with `TestFontBuilder`:
  - glyph 0, `.notdef`, 500 wide;
  - U+2713 to a 700-wide glyph;
  - `a` to a 600-wide glyph;
  - U+0301 to a 0-wide glyph;
  - ascender 1500 and descender −500, so its lines would be taller than the layout test font's.

  `SymbolTestFont.Create(int checkAdvance = 700)` lets a test make a second one.
- [ ] **Step 2: the failing tests,** in `FallbackTests`. The primary is the layout test font at size 10, where a letter is 5 pt and a line 10 pt; the fallback is `SymbolTestFont`.
  - **`AClusterTheFirstFontCoversStaysInIt`:** `"a✓a"`. The runs are `a` (font 0, 5 pt), `✓` (font 1, 7 pt), `a` (font 0).
  - **`TheFirstFontThatCoversAClusterDrawsIt`:** with fallbacks [symbol, a second symbol font of advance 800], `✓` is font 1 and 7 pt wide.
  - **`AClusterIsNeverSplitAcrossFonts`:** `"✓\u0301"`. The primary maps U+0301 but not ✓, so both glyphs are font 1.
  - **`AClusterNoFontCoversDrawsNotdefFromTheFirstFont`:** `"a\u2605"`. U+2605 is glyph 0 in font 0, and `Missing` is [(U+2605, span 0)].
  - **`TabsAndIgnorablesStayWithTheFirstFont`:** in `"\t✓"`, the tab is drawn as the primary's space, in font 0, although ✓ is font 1.
  - **`LineMetricsComeFromTheFirstFont`:** `"a✓"` and `"aa"` give the same line height (10) and baseline (8).
  - **`ASoftHyphenTakesItsHyphenFromTheFirstFontThatHasOne`:**
    - **Setup:** a primary built without U+2010 or U+002D, and the layout test font as its fallback.
    - **Expected:** a line that ends at a soft hyphen draws `LayoutTestFont.Hyphen` in font 1.
  - **`UsesFontTellsWhichFontsDraw`:** `UsesFont(0, 1)` is true for `"a✓"`, and false for `"aa"`.
  - **`AJustifiedLineWithFallbackGlyphsEndsAtTheEdge`:** `"aa ✓✓ bb cc dd"` justified at 40. Line 1's last glyph ends at 40.
  - **`ASpanStyleRefusesANullFallback`.**
  - **`AClusterAcrossSpansTakesEachSpansFonts`:**
    - **Setup:** span 1 `"a"` with no fallback, span 2 `"\u0301✓"` with the symbol font.
    - **Expected:** it lays out without throwing.
  - **Expected:** a build failure on `SpanStyle`'s fallbacks, then failures on fonts and widths.
- [ ] **Step 3: implement rulings 1 to 7.**
- [ ] **Step 4: the tests pass,** and so do the text tests and the whole suite.
- [ ] **Step 5: mutants,** each failing a test:
  - each code point falling back on its own, not the cluster;
  - the fonts tried from the last;
  - line metrics from the font a glyph comes from;
  - the hyphen only from the first font;
  - `UsesFont` always true.
- [ ] **Step 6:** commit `#108 fall back per grapheme cluster in the text engine`.

### Task 2: Fallback families in the fluent API and the Text element

**Files:**
- Create:
  - `tests/Maviray.Pdf.Tests/Fonts/DejaVu/DejaVuSans.ttf`, `DejaVuSans-Bold.ttf` and `LICENSE`;
  - `tests/Maviray.Pdf.Tests/Elements/FallbackTextTests.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/FontFallbackDocumentTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fluent/TextStyle.cs`, `src/Maviray.Pdf/Fluent/TextSpanBuilder.cs` and `src/Maviray.Pdf/PublicApi.txt`;
  - `src/Maviray.Pdf/Elements/ResolvedTextStyle.cs`, `src/Maviray.Pdf/Elements/TextElement.cs` and `src/Maviray.Pdf/Elements/PreparedText.cs`;
  - `tests/Maviray.Pdf.Tests/Fonts/TestFonts.cs` and `tests/Maviray.Pdf.Tests/Fonts/TestFontsTests.cs`;
  - `tests/Maviray.Pdf.Tests/Fluent/TextStyleTests.cs`.

**Interfaces, consumed:** Task 1's `SpanStyle` fallbacks and `PreparedParagraph.UsesFont`.

- [ ] **Step 1: the test font.** Copy the two faces and `LICENSE` from the release (ruling 10).
  - `TestFonts.DejaVuSans(string style)` and `DejaVuSansPath(string style)` take `Regular` or `Bold`.
  - `TestFontsTests` checks both checksums.
- [ ] **Step 2: the failing tests.**
  - **In `TextStyleTests`:**
    - `FontFamily("A", "B", "C")` resolves to family `A` with fallbacks [`B`, `C`];
    - a span's `FontFamily("X")` over an inherited `FontFamily("A", "B")` resolves with no fallbacks;
    - a style that sets no family inherits both;
    - a null array, a null entry and a blank entry throw ruling 8's exceptions.
  - **In `FallbackTextTests`,** on the recording canvas, with Noto Sans and DejaVu Sans registered:
    - **`AnUnregisteredFallbackFailsLikeAnUnregisteredFamily`:** `LayoutException`, with the message naming `'Nope'`.
    - **`AFallbacksSubstitutedFaceIsReportedOnlyWhenItDraws`:**
      - **Setup:** a family `Symbols` registered as DejaVu Sans Regular only, under bold text.
      - **Expected:** `"fett ✓"` reports `FontFaceSubstituted` for `Symbols`, and `"fett"` doesn't.
    - **`ACharacterNoFontHasIsMissingFromTheFirstFont`:** U+4E2D, which neither Noto Sans nor DejaVu Sans maps, reports `MissingGlyph`, naming `NotoSans-Regular`. DejaVu Sans has U+2605, so ★ doesn't serve here.
    - **`AFamilyNamedTwiceDrawsAsOnce`:** `FontFamily("Noto Sans", "Noto Sans", "DejaVu Sans")` draws ✓ from font index 2.
  - **In `FontFallbackDocumentTests`,** on A4 with Noto Sans at 10 pt and DejaVu Sans as its fallback:
    - **`SymbolsComeFromTheFallbackAndCopyOut`:**
      - **Setup:** `"Lieferung ✓ Montage ✗ Zahlung ≤ 30 Tage, Rabatt ≥ 2 % → Seite 2"`.
      - **Expected:** `pdftotext` gives it back. `pdffonts` lists a Noto Sans subset and a DejaVu Sans subset.
    - **`ABoldFallbackUsesItsBoldFace`:** `pdffonts` lists `DejaVuSans-Bold`, and no diagnostic is raised.
    - **`OnlyFontsThatDrawAreEmbedded`:** a text without symbols lists Noto Sans alone.
    - **`LinesWithFallbackGlyphsAreAsFarApartAsOthers`:**
      - **Setup:** five lines, `Zeile n`, with ✓ on lines 1, 3 and 5.
      - **Expected:** by `Poppler.Words`, the `Zeile` boxes are evenly spaced, to within 0.01 pt.
    - **`APdfADocumentWithFallbackPassesVeraPdf`:** the symbols line as PDF/A-2b passes veraPDF. With U+4E2D added, it throws E-04's error, naming `NotoSans-Regular`.
    - **`ASpanWithItsOwnFamilyLosesTheInheritedFallbacks`:** a span `FontFamily("Noto Sans")` holding ✓, under a page default with DejaVu as fallback. It reports `MissingGlyph` for U+2713.
  - **Expected:** a build failure on the overloads.
- [ ] **Step 3: implement rulings 8 and 9.**
  - XML docs on both overloads: the order, the fallback for each character, metrics from the first family, inheritance as one value, and the checks.
  - Add the overloads to `PublicApi.txt`: run with `MAVIRAY_PDF_WRITE_PUBLIC_API=true` and review the diff.
- [ ] **Step 4: the tests pass, and so does the whole suite,** in Release with every validator required. Compute the SHA-256 of the seven gate files, and compare them with the 0.5.0 index (GT-01).
- [ ] **Step 5: mutants,** each failing a test:
  - `Over` keeping the inherited fallbacks under a child's family;
  - a fallback's substitution reported without `UsesFont`;
  - `TextSpanBuilder` dropping the fallbacks;
  - `PdfCanvas` embedding `style.Font` for every run;
  - the blank check skipped.
- [ ] **Step 6:** commit `#108 add fallback families to text styles`.

### Task 3: Records

**Files:**
- Create: `docs/releases/0.6.0/execution-logs/<date>-issue-108-font-fallback.md`
- Modify: `docs/releases/0.6.0/README.md`

- [ ] **The index:**
  - #107 merged, 2026-12-05, in [#112](https://github.com/Maviray/pdf/pull/112);
  - #108 in review, with its plan and log.
- [ ] **The log** records:
  - the commits, every ruling with its cost, and the mutants;
  - the gate hashes against the 0.5.0 index;
  - the review.
- [ ] **Commit** `#108 record P2.20`, with the plan. Open the pull request into `develop`, record its CI run in a commit, and push that commit before the merge.
