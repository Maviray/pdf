# P3.11 Hyphenation: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a span in a language whose patterns are registered is hyphenated by Liang's algorithm. A word is split only when it doesn't fit, with a hyphen that copies out as U+00AD, and never inside a ligature. Nothing changes where nothing is hyphenated.

**Architecture:**
- **The patterns.** `HyphenationPatterns.FromTex` reads and checks a hyph-utf8 file at the call. The lookup table is built when a document first needs the language, once, and shared.
- **The registry** finds patterns by a span's language, which comes from its style or else the document's metadata. It reaches each `TextElement` through `BuildContext`, as the fonts do.
- **The line filler** turns each hyphenation point into a break opportunity that behaves as a soft hyphen does today. The points are found after ligatures form, so registering patterns changes no ligature.

**Tech Stack:** .NET 10, C#; xUnit v3 on Microsoft.Testing.Platform; poppler and PDFium for the documents' copy-out.

**Spec:** [P3 Hyphenation, paragraphs and spans](../specs/2026-12-08-p3-hyphenation-paragraphs-spans-design.md):
- NA-01's `Language`, `Hyphenate`, `HyphenationPatterns`, `HyphenationRegistry` and `SettingsBuilder.Hyphenation`;
- HY-01 and HY-02;
- RG-01.

Work item [#151](https://github.com/Maviray/pdf/issues/151). Branch `feature/151-hyphenation`, cut from `develop` at `d1057e3`, the merge of the spec in [#150](https://github.com/Maviray/pdf/pull/150). Worktree `scratchpad/w311`.

## Global Constraints

- **Nothing changes for a document that hyphenates nothing** (RG-01). It is written byte for byte as on `d1057e3`, with the same passes, and the allocation guard keeps its ceilings. A metadata language changes nothing while no patterns match it.
- **The ten gate files and the navigation sampler keep their SHA-256 values,** which are 0.8.0's gate's: P3.6's list, and `31658a95…` for the sampler.
- **No ICU** (T-01): the text engine lowercases without culture data. Its tests live in `Maviray.Pdf.Tests.Text.*`, which CI also runs with globalization invariant.
- **The process rules hold:**
  - one type per file;
  - tests first;
  - `TreatWarningsAsErrors`;
  - XML docs on every public member;
  - `PublicApi.txt` lists the public API;
  - a test's source escapes every non-ASCII character;
  - clean-room.

  Each task ends with one commit, `#151 <summary>`, and the records are the last commit.
- **Review minors** go to the maintainer as deferred, with a question. Only critical and important findings enter the fix pass.
- **Tests run** through the scratchpad's `t35.sh`, with `WT` set to this worktree. The baseline on `d1057e3`, in Release, passes 2,991 of 2,991.

## Rulings made while planning

Measured on hyph-utf8's five files, downloaded to the scratchpad for this plan. They aren't committed here; P3.12 brings them in.

1. **What the files hold:**
   - **German** (`de-1996`): 36,709 patterns of up to 12 letters, no exceptions, and `\message{…}` before its patterns and `\endinput` after;
   - **British English:** 8,527 patterns and 8 exceptions;
   - **American English:** 4,938 patterns and 14 exceptions;
   - **Russian:** 7,021 patterns, some holding `-`, and 184 exceptions;
   - **Turkish:** 597 patterns.

   Across all five, the patterns hold no capitals and never two digits in a row. Every header gives `hyphenmins` under `typesetting:` as `left:` and `right:` lines: 2 and 3 for English, 2 and 2 for the rest. German gives `generation:` values too, which are ignored.
2. **The reader's rules,** in `TexPatternReader`:
   - **comments:** `%` starts one, to the line's end;
   - **commands:** `\message{…}` is skipped, `\endinput` ends the file, and `\patterns{…}` and `\hyphenation{…}` are read, each at most once. Any other command throws.
   - **a pattern** is a token of characters and digits. A digit stands between two characters, or before the first or after the last, never next to another digit. A `.` at either end marks the word's edge. Any other character, `-` among them, is a letter of the pattern; one that no word holds simply never matches.
   - **an exception** is a token of characters and `-`, with no digit.
   - **`hyphenmins`** come from the header's `typesetting:` entry, else 2 and 3.
   - **errors:** a file with no `\patterns` block, an empty block, a malformed token or an unknown command throws `FormatException`, beginning `Line n:`.
3. **Liang's algorithm,** checked on the real files with a throwaway implementation:
   - `hy-phen-ation`, `as-so-ciate` and `ta-ble` in American English;
   - `hy-phen-a-tion` and `uni-ver-sity` in British English;
   - `Sil-ben-tren-nung` and `Zah-lungs-be-din-gun-gen` in German;
   - `пе-ре-нос` in Russian;
   - `ki-tap-la-rı-mız` in Turkish.

   The throwaway read the German file in 61 ms, in Python. P3.12 measures the library's time.
4. **The test patterns:** a handmade file, with minimums of 2 and 3, holding the patterns `hy3ph he2n hena4 hen5at 1na n2at 1tio 2io o2n f1f` and the exception `ta-ble`. They give `hy-phen-ation`, `na-tion`, `of-fice` and `ta-ble`. Its text sits in a test helper, `TestHyphenationPatterns`.
5. **The lookup table** is a `Dictionary<string, byte[]>`, from a pattern's characters to its values, with the longest pattern's length. Liang's scan of a word of n letters takes at most n × 13 lookups. It is built through a `Lazy<T>` in thread-safe mode, so concurrent documents build it once.
6. **Lowercasing** is per rune, with `Rune.ToLowerInvariant`. For `tr` and `az`, `I` first becomes `ı` (U+0131) and `İ` (U+0130) becomes `i`. Invariant casing maps every letter the four languages use in both globalization modes; a test pins `Ä`, `Ж` and `İ`.
7. **Where the points join the filler:**
   - they are found in `PreparedParagraph.Prepare` after ligatures form, and before kerning, `FindClusters` and `MeasureSpans`;
   - each kept point sets the break opportunity at its UTF-16 index to `Allowed`, and is marked in a per-cluster array, `_hyphenBefore`. That array stays empty when the paragraph has none, as `_clusterKerning` does;
   - a line ending at a point draws the span's hyphen as a line ending at a soft hyphen does (T-07), with the same width rule. Both rules then use `_lastDrawnBefore[end]` as the cluster before the hyphen, which is today's value for a soft hyphen too;
   - `FitLine` already takes the last segment end that fits, so a word is split only when it doesn't fit whole. A point that fits beats a cut between letters, since a cut happens only when no segment end fits.
8. **A point is kept** when all of these hold:
   - it is inside a run of letters (`L` or `M`) of one span;
   - it is the start of a grapheme cluster;
   - at least the left minimum of the run's code points stands before it, and the right minimum after it;
   - no ligature covers both sides of it;
   - no soft hyphen stands between the break opportunities around the run.
9. **The language reaches the element:**
   - `BuildContext` gains `HyphenationRegistry Hyphenation` and `string? Language`, the metadata's tag;
   - `PageBuilder.Build` takes both from `Document`;
   - `TextNode` passes them to `TextElement`, whose `Prepare` resolves each span's patterns into `SpanStyle`'s new `hyphenation` parameter, a `LiangPatterns?`;
   - `ContentsEntry` builds its texts through the same context, so its titles hyphenate like any text.
10. **The language tag check** moves from `MetadataBuilder` into an internal `LanguageTags.IsValid(string)`, which `MetadataBuilder`, `TextStyle.Language` and `HyphenationPatterns.FromTex` share. Messages stay as `MetadataBuilder` words them.

## Review Focus

1. **A hyphenated line ends a page:** the next page starts with the rest of the word, from the point, and copies out whole (Task 3).
2. **A word in two spans,** a bold prefix and a regular rest: each run is hyphenated on its own, and no line breaks at the span boundary (Task 3).
3. **Turkish `I`, in both globalization modes:** `Istanbul` lowercases to `ıstanbul` (Task 1).
4. **Kerning and letter spacing at a point:** the line's measured width equals its drawn width, hyphen included (Task 3).
5. **Two documents generated at once,** sharing one registry, give the same bytes as one at a time (Task 2).

---

### Task 1: The patterns and Liang's algorithm

**Files:**
- Create:
  - `src/Maviray.Pdf/Fluent/HyphenationPatterns.cs`, `src/Maviray.Pdf/Fluent/LanguageTags.cs`;
  - `src/Maviray.Pdf/Text/Hyphenation/TexPatternReader.cs`, `LiangPatterns.cs`, `HyphenationCase.cs`;
  - `tests/Maviray.Pdf.Tests/Text/Hyphenation/TexPatternReaderTests.cs`, `LiangPatternsTests.cs`, `HyphenationCaseTests.cs`, `TestHyphenationPatterns.cs`.
- Modify: `src/Maviray.Pdf/Fluent/MetadataBuilder.cs`, `src/Maviray.Pdf/PublicApi.txt`.

**Interfaces:**
- Produces:
  - `public sealed class HyphenationPatterns`, with `static HyphenationPatterns FromTex(string language, string content)`, `FromTex(string language, Stream content)` and `string Language { get; }`, plus internal `LiangPatterns Table { get; }`, built lazily;
  - `internal sealed class LiangPatterns`, with `int LeftMin`, `int RightMin` and `IReadOnlyList<int> Points(string lowercased)`, the indices between letters, counted in UTF-16 units of the word;
  - `internal static class HyphenationCase`, with `string Lower(ReadOnlySpan<char> word, string language)`;
  - `internal static class TestHyphenationPatterns`, with `const string Tex` and `static HyphenationPatterns English`.

- [ ] **Step 1: the failing tests:**
  - **`LiangPatternsTests`:** with ruling 4's patterns, `hyphenation`, `nation`, `office` and `table` give the points of `hy-phen-ation`, `na-tion`, `of-fice` and `ta-ble`; `hyph` gives none; the minimums drop a point 1 from either end.
  - **`TexPatternReaderTests`:**
    - a header's `typesetting:` minimums, and 2 and 3 without them;
    - `%` comments, `\message{…}` and `\endinput`;
    - `-` inside a pattern;
    - and `FormatException`, beginning `Line n:`, for each of: no `\patterns`, an empty block, two digits in a row, a digit in an exception, an unknown command, a second `\patterns`.
  - **`HyphenationCaseTests`:** `Istanbul` lowercases as `ıstanbul` in `tr` and `istanbul` in `en`; `İzmir` as `izmir` in `tr`; `Äpfel` as `äpfel`, and `Жук` as `жук`.
  - **`FromTex`:**
    - null arguments throw `ArgumentNullException`;
    - `de DE` throws `ArgumentException` with `MetadataBuilder`'s message;
    - a `Stream` is read in full at the call, so disposing it afterwards changes nothing.
  - **Expected:** the build fails on the missing types.
- [ ] **Step 2: implement** by rulings 2, 5, 6 and 10.
- [ ] **Step 3: the text tests pass,** with globalization invariant too: `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=true`, filtered to `Maviray.Pdf.Tests.Text.*`.
- [ ] **Step 4:** commit `#151 read TeX hyphenation patterns and find Liang's points`.

### Task 2: The registry, the settings and the styles

**Files:**
- Create: `src/Maviray.Pdf/Fluent/HyphenationRegistry.cs`; `tests/Maviray.Pdf.Tests/Fluent/HyphenationRegistryTests.cs`.
- Modify:
  - `src/Maviray.Pdf/Fluent/SettingsBuilder.cs`, `TextStyle.cs` and `TextSpanBuilder.cs`;
  - `src/Maviray.Pdf/Elements/ResolvedTextStyle.cs`;
  - `src/Maviray.Pdf/Fluent/Nodes/BuildContext.cs` and `TextNode.cs`, `PageBuilder.cs` and `Document.cs`;
  - `src/Maviray.Pdf/Elements/TextElement.cs`; `src/Maviray.Pdf/Text/SpanStyle.cs`;
  - `PublicApi.txt`; `tests/Maviray.Pdf.Tests/Fluent/TextStyleTests.cs`.

**Interfaces:**
- Consumes: Task 1's `HyphenationPatterns`.
- Produces:
  - `public sealed class HyphenationRegistry`, with `HyphenationRegistry Register(HyphenationPatterns patterns)`, `static HyphenationRegistry Default { get; }` and `internal HyphenationPatterns? Find(string language)`: the tag, else its first subtag, ignoring case;
  - `SettingsBuilder.Hyphenation(HyphenationRegistry registry)`;
  - `TextStyle.Language(string tag)` and `TextStyle.Hyphenate(bool value = true)`, and the same on `TextSpanBuilder`;
  - `ResolvedTextStyle`'s last two values, `string? Language` and `bool Hyphenate`, whose `BuiltIn` values are null and true;
  - `SpanStyle`'s last parameter, `LiangPatterns? hyphenation = null`.

- [ ] **Step 1: the failing tests:**
  - **`HyphenationRegistryTests`:**
    - `de-DE` and `de-CH` find `de`;
    - `en-GB` finds `en-GB` once it is registered, and `en` before;
    - `EN-us` finds `en`;
    - a later `Register` replaces an earlier one;
    - an unknown language finds null;
    - `Default` starts empty.
  - **`TextStyleTests`:**
    - `TheBuiltInDefault` with the two new values;
    - `LanguageAndHyphenateAreInheritedAndUndone`, as `KerningIsInheritedAndUndone` is written;
    - `Language("de DE")` throws, with `MetadataBuilder`'s message.
  - **`AConcurrentDocumentGivesTheSameBytes`** (Review Focus 5), in `HyphenationRegistryTests`: two documents built in parallel with one registry of the test patterns give the bytes each gives alone.
  - **Expected:** the build fails on the missing members.
- [ ] **Step 2: implement:**
  - the registry, thread-safe as `FontRegistry` is;
  - the style values, inherited by `Over`;
  - the context, by ruling 9;
  - in `TextElement.Prepare`, each span's patterns: `registry.Find(style.Language ?? documentLanguage)` when `style.Hyphenate`, else none.
- [ ] **Step 3: the suite passes,** in Release. The gate files keep their hashes.
- [ ] **Step 4:** commit `#151 add the hyphenation registry, a span's language and Hyphenate`.

### Task 3: Hyphenated lines

**Files:**
- Modify: `src/Maviray.Pdf/Text/PreparedParagraph.cs`.
- Create: `tests/Maviray.Pdf.Tests/Text/HyphenationLayoutTests.cs`; `tests/Maviray.Pdf.Tests/Fluent/HyphenationDocumentTests.cs`.

**Interfaces:**
- Consumes: Task 1's `LiangPatterns` and `HyphenationCase`; Task 2's `SpanStyle.Hyphenation`.

- [ ] **Step 1: the failing tests:**
  - **`HyphenationLayoutTests`,** in Noto Sans at 12 pt, built as `LigatureTests` builds its paragraphs, with the test patterns:
    - **`AWordSplitsOnlyWhenItDoesNotFit`:** `the hyphenation` splits to `the hyphen‐` / `ation` at a width between those of `the hyphen‐` and `the hyphenation`. At the whole width it is one line.
    - **`TheHyphenIsTheSpansAndCopiesOutAsASoftHyphen`:** the line's last glyph is U+2010's glyph, its code point U+00AD.
    - **`ALineAtAPointIsAsWideAsItIsDrawn`** (Review Focus 4): with kerning and a letter spacing of 0.05 em, the measured width equals the hyphen's right edge.
    - **`AJustifiedLineAtAPointIsJustified`.**
    - **`NoPointInsideALigature`:** `office` doesn't split with ligatures on, and splits `of‐` / `fice` with `Ligatures(false)`.
    - **`AnAuthorsSoftHyphenDecides`:** `hy­phenation` splits only at its soft hyphen.
    - **`PunctuationEndsTheRun`:** `(hyphenation),` splits as `(hy‐` / `phenation),`.
    - **`AWordInTwoSpansIsHyphenatedPerSpan`** (Review Focus 2).
    - **`ACutPrefersAPoint`:** at a width narrower than `hyphenation`, the first line is `hyphen‐`, not a cut.
    - **`WithoutPatternsNothingChanges`:** each test text's layout, without patterns, equals the same text's layout with the patterns' span set to `Hyphenate(false)`.
  - **`HyphenationDocumentTests`,** on 300 × 300 pt pages, with the registry of the test patterns:
    - **`TheMetadataLanguageHyphenates`:** pdftotext shows `hyphen‐` at a line's end, and PDFium copies `hyphenation` out whole once U+00AD is dropped.
    - **`ASpanLanguageOverridesTheDocuments`:** an `en` span in a `de` document hyphenates; a `de` span in an `en` document doesn't.
    - **`AHyphenatedLineEndsAPage`** (Review Focus 1).
    - **`NoMatchingPatternsWriteTheSameBytes`** (RG-01): a document in `de` with only English patterns gives the bytes it gives with none.
  - **Expected:** the layout tests fail with one-line or cut layouts, since nothing hyphenates yet.
- [ ] **Step 2: implement** by rulings 7 and 8.
- [ ] **Step 3: mutants,** each restored and touched before the next. Each must turn a test red:
  - "points before ligatures form";
  - "no right minimum";
  - "the hyphen copies out as U+2010".
- [ ] **Step 4: the suite passes,** in Release, with every validator, and the text tests with globalization invariant. The gate files and the sampler keep their hashes.
- [ ] **Step 5:** commit `#151 hyphenate lines at the patterns' points`.

### Task 4: The records

- [ ] **The log:** `docs/releases/0.9.0/execution-logs/2026-12-08-issue-151-hyphenation.md`, as P3.10's is written, with:
  - each task's red and green;
  - the mutants;
  - RG-01's comparison;
  - the review, every ruling, and the deferred minors.
- [ ] **The 0.9.0 index:**
  - the spec's row marks it approved, merged in #150 as `d1057e3`, with its CI-record run;
  - rows for #151 to #156, with #151 in review.
- [ ] **The spec's status line:** approved, 2026-12-08, in #150.
- [ ] **The 0.8.0 index:** #149's CI-record run.
- [ ] **Commit** `#151 record hyphenation`. The CI record follows the pull request's runs.
