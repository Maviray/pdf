# P3 Kerning, ligatures and benchmarks: design

**Status:** approved, 2026-12-06, in [#120](https://github.com/Maviray/pdf/pull/120). Release 0.7.0. The first spec for phase P3 of the [design document](../../../design/Maviray.Pdf-Design-Document.md), which this spec amends to draft v0.13. It builds on:
- the [P1 text spec](../../0.1.0/specs/2026-11-23-p1-text-design.md);
- the [P1 fonts spec](../../0.1.0/specs/2026-11-20-p1-fonts-design.md);
- the [P2 text, canvas and rendering spec](../../0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md).

## Intent

This spec starts P3 with three things:
- **benchmarks:** four scenarios that measure the library against PDFsharp/MigraDoc, a baseline, and a guard against allocations creeping up;
- **kerning** (FR-17): the pair adjustments a font defines, so `AV`, `To` and `Ту` sit as their designer meant;
- **standard ligatures** (FR-17): `fi`, `fl`, `ff`, `ffi` and `ffl` drawn as one glyph where the font has it, and copied out as the letters they stand for.

**Why these come first in P3:**
- **The gate needs a baseline.** P3's gate is "performance targets met on all four benchmark scenarios", and the design document sets the targets after the first benchmark. Measuring before shaping lands shows what shaping costs.
- **Kerning and ligatures move every line.** Every gate file and every approved render changes once. Doing them first means the later P3 releases approve renders against the final glyph positions.

The maintainer chose P3's order on 2026-12-06:

| Release | Scope |
| --- | --- |
| 0.7.0 | Benchmarks and baseline; kerning and ligatures |
| 0.8.0 | Links, bookmarks, table of contents; page numbers per section and in other formats |
| 0.9.0 | Hyphenation; paragraph spacing, indent and line limits; inline elements; subscript, superscript and underline styles |
| 0.10.0 | Transformations, multi-column and inline flow, page layers and growing pages, rounded corners and shadows |
| 0.11.0 | OpenType CFF fonts, fuzzed; the system fonts package; the P3 gate |

On the same day the maintainer made two more calls. PDFsharp/MigraDoc is the only reference, and QuestPDF isn't one. Kerning and ligatures are on by default, with a switch for each.

**The gate** of 0.7.0 is RG-02:
- every gate document matches its approved renders again, approved once in this release;
- a shaping sampler passes its checks;
- the baseline is recorded before and after shaping, and the P3 gate's targets are proposed from it, for the maintainer to approve.

## Goals, non-goals, anti-goals

**Goals**

1. Text is kerned and ligated by default, in every font that has the data, with no call. A style turns either off. The defaults turn on in the release's last item (RG-01).
2. A ligature copies out, and is found by search, as the letters it stands for.
3. Lines, justification, widows and orphans, fallback, decorations and the measured width work as before, on the kerned and ligated glyphs.
4. Four scenarios measure time, allocations and file size, for the library and for PDFsharp/MigraDoc, repeatably. A rise in allocations fails CI.
5. The P3 gate's targets are proposed from measured numbers, and approved by the maintainer.

**Non-goals for this spec**

- **More of OpenType:**
  - contextual and chained lookups (GSUB 5 and 6, GPOS 7 and 8);
  - mark positioning (`mark`, `mkmk`), `ccmp` and `locl`;
  - discretionary, historical and contextual ligatures;
  - other features, such as small capitals or old-style figures.

  They come with P5's shaper, or with a font-features API of their own.
- **Value record fields other than the horizontal advance:** placements, vertical advances and device tables.
- **Language systems:** shaping by language, such as Turkish rules. The library has no language setting for text.
- **Kerning or ligatures across a span or a font change.**
- **Layout tables in CFF fonts.** CFF fonts come in 0.11.0.
- **Timing thresholds in CI.** Shared runners are too noisy for them.
- **QuestPDF as a reference,** at the maintainer's decision.

**Anti-goals.** This work fails, even if every test passes, if:

- a ligature copies out as one character, such as `ﬁ`, or with a letter missing, or a search for `find` misses it;
- a kerned line runs past its width, or a justified line misses the edge;
- a font that loads in 0.6.0 fails to load in 0.7.0;
- a font file with damaged layout tables crashes, hangs or eats memory: it is untrusted input;
- a document whose default style turns kerning and ligatures off isn't 0.6.0's, byte for byte (KL-04);
- with kerning and ligatures on, the 100-page text report takes more than 25% longer than the baseline;
- the same document and settings give different bytes in deterministic mode, on any platform;
- a public name copies one that is distinctive to QuestPDF.

## Constraints

- **Every earlier constraint holds:**
  - no runtime dependencies, no native code;
  - trimming- and AOT-safe;
  - `net10.0` only;
  - one type per file, and tests first;
  - only the fluent API public, with XML docs on every public member;
  - clean-room.
- **The text engine's two steps stay** (T-14). Shaping is part of preparing a paragraph, not of filling a line. A fill works on the clusters' widths, which now include kerning.
- **The parsers read untrusted input** (NFR-10). The font fuzz target exercises the new parsers.
- **Benchmark tools are tooling.** BenchmarkDotNet and PDFsharp/MigraDoc (MIT) live in a benchmark project, and never in a package.

## Approaches considered

**Kerning and ligatures by default.** The maintainer chose A.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. On by default, with a switch for each** | What word processors, browsers and other libraries do. Every document gets the better typography, and every existing document changes once | **Chosen** |
| B. Opt-in | Nothing changes, and most documents never get the better typography | Rejected |

**How much of OpenType is shaped.** The maintainer chose A.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. What FR-17 names:** GPOS pair kerning, the legacy `kern` table, and GSUB standard ligatures | Covers what shows in Latin, Cyrillic and Greek text. Noto Sans's only other kerning rule moves a mark on a dotless ı before a closing bracket | **Chosen** |
| B. HarfBuzz's default set: `ccmp`, `locl`, contextual lookups, mark positioning | Closer to every engine, but several times the work, and most of it serves scripts v1 doesn't cover | P5 |
| C. A port of an existing shaper | Clean-room forbids reading another's source, and a port is still a shaper's size | Rejected |

**Where shaping happens.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Once, when a paragraph is prepared,** on runs of one span and one font | Fills stay cheap, and T-14's two steps stay. A line can't break inside a ligature | **Chosen** |
| B. Again for each line, after it is broken | Exact at every break, as browsers shape. But every fill reshapes, and the width a fill measures depends on where it breaks | Rejected |

**How a ligature copies out.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. The font's ToUnicode maps the ligature's glyph to its letters** | The standard way. Every viewer the library supports copies and searches it as the letters | **Chosen** |
| B. Marked content with `/ActualText` | Heavier, and belongs with tagged PDF (P5) | Not now |

**How benchmarks run.** The maintainer chose A.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. On demand, recorded in reports, with an allocation guard in CI** | Timings come from one quiet machine. Allocations are steady, so CI can guard them | **Chosen** |
| B. Timing thresholds in CI | Shared runners vary by tens of percent, so it would fail at random | Rejected |
| C. No guard in CI | A regression shows only at the next run by hand | Rejected |

**A damaged layout table.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. The font loads, and draws without that table; a diagnostic says why** | No font that loads in 0.6.0 stops loading, and the caller learns why text isn't kerned | **Chosen** |
| B. The font is refused, as with any damaged table | Consistent, but fonts with a slightly broken GPOS are common, and 0.6.0 loads them | Rejected |
| C. The table is ignored silently | Simple, but the caller can't tell why | Rejected |

## Design

The decisions have ids, so plans and tests can refer to them. OT is OpenType's tables, KL kerning and ligatures, BM the benchmarks, and RG the release's gate.

### OT-01 What is read

- **GDEF:** the glyph classes, the mark attachment classes and the mark glyph sets, which the lookup flags need.
- **GSUB:** the lookups of the feature `liga` that are ligature substitutions (type 4), or extensions (type 7) of them. Lookups of other types under `liga` are skipped.
- **GPOS:** the lookups of the feature `kern` that are pair adjustments (type 2, formats 1 and 2), or extensions (type 9) of them. Lookups of other types under `kern` are skipped, such as Noto Sans's chained lookup.
- **`kern`, the legacy table:** version 0, with horizontal format-0 subtables that aren't cross-stream. It is used only when the font's GPOS has no `kern` feature.
- **Which lookups:** those of the feature in the default language systems of the scripts `DFLT`, `latn`, `cyrl` and `grek`, each once, in the order of the lookup list. The library doesn't detect scripts. A lookup of one of these scripts touches only its own glyphs, so one list serves a span in any of them.
- **Lookup flags:** when kerning, a glyph that the flags ignore is skipped when matching: ignore base glyphs, ignore ligatures, ignore marks, the mark attachment type, and the mark filtering set, each with GDEF's classes. `RightToLeft` concerns cursive attachment, and has no effect here. Ligatures skip nothing (KL-02).
- **When:** a font's layout tables are read on first use, and kept with the font, which is shared and immutable (NFR-04). Registration costs no more than in 0.6.0. This extends what the parser reads (F-03).

### OT-02 Reading untrusted tables

- **Every offset, count and range is checked** against its table. Reading never throws anything but `InvalidDataException`, and never reads outside the font.
- **The work is bounded.** An extension lookup holds one subtable of its own type and nests no further. A ligature has at most 16 components. Matching does work linear in the run's length, times the number of lookups.
- **A table that can't be read is ignored as a whole** (KL-03): the font draws without what it gives.
- **Fuzzing:** the font target reads each layout table of the font, and shapes a fixed text with it, so the fuzzer reaches the parsers and the matching.
- **Agreement with fontTools,** for Noto Sans's four faces and DejaVu Sans:
  - each pair's kerning is the same here as in a script that applies KL-02's rule to fontTools' reading of the tables. fontTools has no list of a font's effective pairs;
  - the ligatures `liga` makes are the same.

### KL-01 Public names

| Concept | Name | |
| --- | --- | --- |
| Kerning | `TextStyle.Kerning(bool value = true)`, and the same on `TextSpanBuilder` | |
| Standard ligatures | `TextStyle.Ligatures(bool value = true)`, and the same on `TextSpanBuilder` | |
| The diagnostic of KL-03 | `DiagnosticKind.FontFeaturesIgnored` | |

Both are on unless a style sets them, and are inherited like any style value.

```csharp
page.DefaultTextStyle(style => style.FontFamily("Noto Sans"));

column.Item().Text("Official offer");             // kerned and ligated
column.Item().Text("SKU AV-1000").Kerning(false); // as 0.6.0 set it
column.Item().Text(text =>
{
    text.Span("Kaufhaus");
    text.Span(" Auffahrt").Ligatures(false);    // no ff ligature
});
```

### KL-02 Shaping

Shaping happens when a paragraph is prepared (T-14), after each cluster has its glyphs and its font (TX-04). It works on runs of consecutive clusters with one span and one font. Ligatures are made first, and the result is kerned.

**Ligatures:**
- Each of the lookups (OT-01), in order, goes over the run. At each glyph, the first ligature in the lookup that matches the glyphs from there is used: the longest, by OpenType's order of ligature sets.
- **A ligature forms only over whole clusters of one glyph each, next to each other.** A match that the lookup's flags would make over a skipped glyph, or over part of a cluster, isn't formed. So `f`, U+0301 and `i` stay three glyphs, and so do `f` and an `i` with U+0307. Otherwise OpenType would move the skipped mark after the ligature, and the text would copy out in another order. *The author's call, after the builder check.*
- **No ligature forms:**
  - across a break opportunity: a soft hyphen, U+200C ZERO WIDTH NON-JOINER, or any place a line can break;
  - across a `.notdef`;
  - in a span with letter spacing other than 0, as in CSS;
  - in a span with `Ligatures(false)`.
- **The ligature's glyph belongs to the cluster of its first component.** The other components' clusters keep their place in the text, and draw nothing, with no width. Underline and strikethrough run over the ligature, as over any glyph.
- **A line never breaks inside a ligature.** A word too wide for its line breaks between clusters (T-09), and a break that would fall inside a ligature falls before it instead.
- **It copies out as its components' text,** in NFC, through the font's ToUnicode (KL-02's drawing, below).

**Kerning:**
- **Each of the lookups (OT-01) applies in turn,** as OpenType says, and their values add up. It takes each pair of adjacent glyphs in the run, skipping glyphs its flags ignore.
- **Within one lookup, the first subtable that applies decides:**
  - a format-1 subtable applies when it lists the pair;
  - a format-2 subtable applies when its coverage holds the first glyph, even where its classes give the pair 0.

  The first value record's horizontal advance is added to the first glyph's advance, and the second's to the second glyph's. Other fields are read, and ignored. *The author's call, after the builder check: the draft let the first matching lookup decide, which loses pairs a font splits across lookups.*
- A font with no GPOS `kern` takes the legacy `kern` table's value for the pair, added to the first glyph.
- Values are font units, scaled by the span's size over the font's units per em.
- A pair across a span or a font change isn't kerned. A span with `Kerning(false)` isn't kerned.
- **At a line's end,** the line's width doesn't include the kerning of its last drawn glyph with the glyph after it, which starts the next line. It is given back, as letter spacing is (T-10).
- **Justification** shares a line's extra width on top of the kerned advances (TX-02). A stretchable space keeps its kerning, if the font kerns it.

**Drawing:**
- A glyph's kerning is part of the extra advance after it in the `TJ` array, with letter spacing and justification (T-13). The measured width and the round trip (T-09) hold on the kerned widths.
- **A ligature glyph's CID maps, in the font's ToUnicode, to the text of its components:** a `bfchar` of several code points. `EmbeddedFont` keys its CIDs by glyph and text, not by glyph and character, which amends F-07. So the ligature glyph of `fi` and the character U+FB01 `ﬁ`, if a text holds it, get CIDs of their own.

### KL-03 A damaged layout table

- **What happens:** a GDEF, GSUB, GPOS or `kern` table that can't be read is ignored as a whole.
  - The font still loads and draws.
  - Without GSUB it makes no ligatures. Without GPOS it kerns from the legacy table, if it has one. Without GDEF, the lookup flags ignore nothing.
- **The diagnostic:** the first time in a document that such a font draws, the document's diagnostics get one `FontFeaturesIgnored`, naming the font and the table. For example: `NotoSans-Regular's GPOS table can't be read, so its text isn't kerned.`
- **In PDF/A** it is a diagnostic too, not an error. The file is still valid.

### KL-04 What doesn't change

- **A document whose default style sets `Kerning(false)` and `Ligatures(false)`,** and that no span turns back on, is written as in 0.6.0, byte for byte. The invoice and text gates are built that way in a test, and keep 0.6.0's hashes.

  *Amended 2026-12-28, by [#258](https://github.com/Maviray/pdf/issues/258):* one thing changes in 0.14.0. Under letter spacing more negative than a narrow glyph is wide, a word too wide for its line is cut after the most clusters that fit, as T-09 of the P1 text spec asks and as kerned text always was. 0.6.0 could cut it earlier.
- **Every other document drawn by the text engine changes,** once P3.5 turns the defaults on (RG-01). RG-01 records the gate files' new hashes.
- A font without layout tables draws as before.

### BM-01 The scenarios

The design document's four, each built with the library, and as nearly the same with PDFsharp/MigraDoc:
1. **A one-page invoice:**
   - a header and the two addresses;
   - a table of 12 items;
   - the totals and a footer, in Noto Sans.
2. **A 100-page text report:**
   - headers and footers with `Seite n von N`;
   - justified paragraphs of German prose, about 450 words a page;
   - a running page total from a tally.
3. **A table of 5,000 rows,** five columns, across pages, with its header repeated.
4. **An image-heavy catalogue of 50 pages:** four images a page, from 20 distinct JPEGs and PNGs of about 1 megapixel each, with captions.

Where PDFsharp/MigraDoc has no equal of a feature, such as the tally, the scenario does the nearest thing it can, and its report says so.

### BM-02 What is measured, and where it is kept

- **BenchmarkDotNet,** in Release, on .NET 10, on one machine: the mean time, the allocated bytes, and each file's size.
- **The project:** `benchmarks/Maviray.Pdf.Benchmarks`, run with `dotnet run -c Release --project benchmarks/Maviray.Pdf.Benchmarks`.
- **A run's report:** `docs/qa/reports/YYYY-MM-DD-benchmark-run.md`, with the machine, OS, CPU and versions, and each scenario's numbers for both libraries.
- **A guide:** `docs/qa/guides/benchmarks.md` says how to run the benchmarks and the guard, and how to change a ceiling.

### BM-03 The baseline and the targets

- **The baseline** is measured on 0.6.0's engine, before any shaping: in P3.1, which lands first.
- **The gate** (RG-02) measures again with kerning and ligatures on. The 100-page report may take at most 25% longer than the baseline (an anti-goal).
- **The targets.** From both runs, the gate proposes P3's targets: for each scenario, a time, an allocation figure and a file size. The maintainer approves them in the gate's pull request, and the design document's Performance section records them. PDFsharp/MigraDoc's numbers are context for the targets, not targets themselves.

### BM-04 The allocation guard

- **A step of the build workflow runs each scenario of the library several times,** and compares the bytes allocated by one run, after warm-up, with a ceiling. Exceeding it fails the run.
- **The ceilings live in the repository,** in `benchmarks/allocation-ceilings.json`. Each is the figure CI measured, plus 10%. A pull request that raises one says why in its log.
- **CI only.** Allocations differ a little between platforms and runtimes, so the guard compares in CI. On a developer's machine it prints the figures.

### RG-01 The gate files, and when the defaults turn on

- **Kerning and ligatures are built off by default.** P3.3 and P3.4 add them, and their switches, with the default still off. So no gate document changes before the gate, and CI's render check stays green.
- **The gate item turns both on by default.** In the same pull request, it approves the renders again and updates the tests that pin Noto Sans's positions. *The author's call, after the builder check: it approves the renders once, as RG-01 intends, and lets each item before it pass CI.*
- **What changes:**
  - The text gate, the invoice, the e-invoice, and the composition, typography and canvas samplers change, because the text engine draws their text. That is 68 renders, approved again once. The e-invoice's pages are the invoice's, so git stores them once.
  - Hello world and the fonts gate don't go through the text engine, and the image sampler has no text, so they keep their hashes and renders.
- The gate's log records the new hashes.

### RG-02 The 0.7.0 gate

**A shaping sampler** covers:
- **Kerning:**
  - Latin pairs such as `AV`, `To`, `Ty`, `Wa` and `LT`, Cyrillic pairs such as `ТА`, and Greek pairs, in regular and bold;
  - the same words with `Kerning(false)`.
- **Ligatures:**
  - `fi`, `fl`, `ff`, `ffi` and `ffl`, in regular and bold;
  - words where none may form: across a soft hyphen, a ZERO WIDTH NON-JOINER, a span change, with letter spacing, and with `Ligatures(false)`.
- **Turkish** `fiyat` and `fırın`, with Noto Sans's `fi` keeping the dot on its `i`.
- **A justified paragraph** full of kerned pairs and ligatures.
- **A word too wide for its line** that would break inside a ligature.

It passes when:
- pdftotext's and PDFium's words are the source's;
- the ligature glyphs copy out as their letters;
- a kerned word is narrower than the same word unkerned, by the font's value within 0.01 pt;
- every justified line but the last ends at the edge;
- the only diagnostics are those the sampler sets out to raise;
- its renders match the approved ones.

**Also:**
- every gate document matches its renders, approved again (RG-01);
- the e-invoice passes veraPDF and Mustang, and its ligatures' ToUnicode with it;
- KL-04's documents keep 0.6.0's hashes;
- the benchmark run after shaping is recorded, and the targets proposed (BM-03);
- the viewer check gains the shaping sampler, and its copy check covers the ligatures.

### RG-03 Documentation and delivery

This spec, the release index and the design document's amendments ship in one docs pull request. The amendments (draft v0.13):
- **The text pipeline's step 3:** what 0.7.0 shapes, on by default, and KL-02's rules.
- **Fonts:** the layout tables read (OT-01), on first use; a damaged one ignored with a diagnostic (KL-03).
- **Performance:** PDFsharp/MigraDoc as the only reference, at the maintainer's decision. The benchmark project, the guard, and the targets that 0.7.0 records.
- **The roadmap:** P3's releases as the maintainer ordered them.

When 0.7.0 is released, the README's status names kerning, ligatures and the benchmarks.

## Work items

They run in order. The baseline comes before any shaping, and the renders are approved after the last change to how text draws.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P3.1** Benchmarks | BM-01 to BM-04 | Each scenario's document passes qpdf; the guard fails a run that allocates more than its ceiling | The baseline report is recorded on 0.6.0's engine, and CI runs the guard |
| **P3.2** OpenType layout tables | OT-01, OT-02 | Each table and format read; the lookup flags; extensions; damaged tables, refused with `InvalidDataException`; agreement with fontTools; the fuzz target | The suite passes, the fuzz target runs an hour with no finding, and no output changes |
| **P3.3** Kerning | KL-01's `Kerning`, KL-02's kerning, KL-03, KL-04, with the default still off (RG-01) | Pair values in a run, from every lookup; nothing across spans or fonts; the give-back at a line's end; justification on kerned widths; `Kerning(true)` and `Kerning(false)`; the diagnostic | The suite passes, and every gate file keeps its hash |
| **P3.4** Ligatures | KL-01's `Ligatures`, KL-02's ligatures, the ToUnicode change, with the default still off | Each ligature; each place none forms, the skipped mark among them; no break inside one; copy-out through ToUnicode; `Ligatures(true)` and `Ligatures(false)` | The suite passes, and every gate file keeps its hash |
| **P3.5** 0.7.0 gate | Both defaults on; RG-01, RG-02, BM-03's run after shaping | The shaping sampler; the renders of RG-01's six documents, approved again; KL-04's documents | All of RG-02 passes in CI, and the maintainer approves the targets |

## Risks

- **One large approval.** Six gate documents change, so 68 renders are approved again. The repository grows by roughly 10 MB, since the e-invoice's renders are the invoice's. A later spec can move renders to Git LFS.
- **Damaged layout tables** in fonts users bring. KL-03 keeps the font usable, and says why it isn't kerned.
- **The cost of shaping.** It is measured against the baseline, and the anti-goal caps it for the text report.
- **Copy-out of ligatures** in an old viewer that ignores a ToUnicode of several code points. The viewer check covers the viewers the library supports.
- **Ligatures in Turkish.** Noto Sans's `fi` keeps the dot on its `i`. A font whose `fi` drops it would need `Ligatures(false)` for Turkish text, until a language setting exists.
- **The scenarios differ between libraries.** PDFsharp/MigraDoc can't build each one exactly. The reports say where.
- **Timing noise.** The targets come from one machine. A different machine needs its own baseline before comparing.

## Left to the builder

- Internal type and member names, and how coverage tables, class definitions and pairs are stored and looked up.
- How shaping's results sit in a prepared paragraph's arrays, within KL-02.
- The benchmark project's layout, the scenarios' content within BM-01, and the shape of the guard's step.
- The shaping sampler's content, within RG-02.
- The exact wording of messages, which plans pin in tests.
