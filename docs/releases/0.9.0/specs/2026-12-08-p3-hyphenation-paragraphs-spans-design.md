# P3 Hyphenation, paragraphs and spans: design

**Status:** approved, 2026-12-08, in [#150](https://github.com/Maviray/pdf/pull/150); HY-03 amended 2026-12-12, in [#152](https://github.com/Maviray/pdf/issues/152); IE-01 amended 2026-12-14, in [#155](https://github.com/Maviray/pdf/issues/155). Release 0.9.0. The third spec for phase P3 of the [design document](../../../design/Maviray.Pdf-Design-Document.md), which this spec amends to draft v0.16. It builds on:
- the [P1 text spec](../../0.1.0/specs/2026-11-23-p1-text-design.md), for line breaking, soft hyphens and their copy-out (T-06 to T-11);
- the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), for the Text element and its splitting across pages (L-07);
- the [P2 text, canvas and rendering spec](../../0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md), for justification, widows and orphans, font fallback and the approved renders (TX-02 to TX-04, VR-01 to VR-04);
- the [P3 kerning, ligatures and benchmarks spec](../../0.7.0/specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md), for ligatures that no cut may split (KL-02) and the benchmarks;
- the [P3 links, bookmarks, contents and page numbering spec](../../0.8.0/specs/2026-12-07-p3-navigation-design.md), for the gate files' hashes and the navigation sampler.

## Intent

This spec gives text the typography of a finished document, FR-18, FR-30 and FR-31:
- **hyphenation:** words split at the line's end in German, English, Russian and Turkish, so justified text keeps even spaces;
- **paragraphs:** spacing between the paragraphs of one text, a first-line indent, a limit on the lines with an ellipsis, and elements set in a line as if they were words;
- **spans:** subscript and superscript, a background colour, and underlines and strikethroughs that are dotted, dashed, wavy or double, in colours of their own.

**Who it serves:** letters, contracts, reports and catalogues set in narrow or justified columns, in the four languages the library's users write in. The invoice, the library's driving document, uses none of it, and doesn't change.

**The maintainer's calls, 2026-12-08:**
- **The patterns ship in a package of their own,** `Maviray.Pdf.Hyphenation`, as the default fonts do (approach A below). The core holds the hyphenation algorithm and no pattern data.
- **Registering patterns turns hyphenation on** (approach A below). Text in a registered language hyphenates; `Hyphenate(false)` turns it off.
- **The design below** was played back to the maintainer before it was written, and approved: the language and its fallback, the paragraph and span names, the synthesized superscript and subscript, and the order of the work items. What was settled after that is marked as the author's call.

**The gate** of 0.9.0 is RG-02: a paragraph sampler, in PDF/A-2b, that hyphenates all four languages and uses every paragraph and span feature, checked from the file, with its renders approved.

## Goals, non-goals, anti-goals

**Goals**

1. With the patterns registered, a word in German, English, Russian or Turkish that doesn't fit at a line's end is split at a correct hyphenation point, with a hyphen. A word that fits is never split.
2. A hyphenated word copies out as its letters, as a word split at a soft hyphen does.
3. Inside one text, paragraphs can be spaced apart and their first lines indented. A text can be cut to a number of lines, ending in an ellipsis.
4. Any element can stand in a line as a word does, aligned to the line's baseline, middle or top.
5. A span can be superscript or subscript, have a background, and be underlined or struck through in five styles and its own colour.
6. A document that uses none of this is written as in 0.8.0, byte for byte, with the same passes.
7. A PDF/A-2b or PDF/A-3b document that uses all of it passes veraPDF.

**Non-goals for this spec**

- **Other languages' patterns** in the package. A caller registers patterns of their own, in TeX's format, for any language (HY-02).
- **Optimal line breaking** (Knuth–Plass). Lines stay greedy, as now (T-08); the design document keeps it a later option.
- **Limits on hyphenation:** a maximum of consecutive hyphenated lines, a hyphenation zone, or a minimum word length beyond each language's minimum letters.
- **Hyphenating at an explicit hyphen,** such as `E-Mail`. UAX #14 already allows a break after it, with the hyphen drawn as written.
- **Widows and orphans per paragraph.** They keep counting over the whole text (TX-04).
- **Superscript and subscript glyphs from the font's own `sups` and `subs` features.** They exist for only some characters in only some fonts.
- **Elements inline in a text that split across lines or pages.** An inline element is one unbreakable box.
- **Decorations and backgrounds on inline elements.** An element styles itself.
- **Inline flow,** a container whose items wrap like words (FR-27). It comes in 0.10.0, and can build on SP and IE's line placement.

**Anti-goals.** This work fails, even if every test passes, if:

- a document that uses none of the new names differs from 0.8.0's by a byte, or runs a layout pass it didn't run before;
- a word is split where its language's patterns allow no break, or is split while it would fit whole;
- a hyphenated word copies out with a hyphen in the middle, other than one the source text holds;
- registering the patterns changes a ligature, a kerning value or a line of text in a language the patterns don't cover;
- a line limit cuts inside a ligature, or leaves the ellipsis past the text's width;
- a raised or lowered span, a wavy line or a background overlaps the line above or below;
- a PDF/A file that uses the new features fails veraPDF;
- the same document and settings give different bytes in deterministic mode, on any platform;
- a public name copies one that is distinctive to another library;
- the core package carries pattern data, or the patterns package changes a pattern file.

## Constraints

- **Every earlier constraint holds:**
  - no runtime dependencies, no native code;
  - trimming- and AOT-safe;
  - `net10.0` only;
  - one type per file, and tests first;
  - only the fluent API public, with XML docs on every public member;
  - clean-room.
- **The pattern files' licences,** checked on 2026-12-08 in hyph-utf8:
  - German, `hyph-de-1996.tex`, and British English, `hyph-en-gb.tex`: MIT;
  - American English, `hyph-en-us.tex`: a notice that allows copying and distribution, changed or not, if the copyright and the notice are kept;
  - Russian, `hyph-ru.tex`: LPPL 1.2 or later;
  - Turkish, `hyph-tr.tex`: LPPL 1.0 or later. Its header asks that the file not be changed by hand.

  So the package ships each file unchanged, with its notice in `THIRD-PARTY-NOTICES.md`, and reads it at run time.
- **Line filling stays greedy** (T-08), and justification never moves a break (TX-02).
- **The benchmarks** (BM-01) use none of the new names, so their documents and the allocation guard's ceilings don't change.

## Approaches considered

**Where the patterns live.** The maintainer chose A.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. A package of their own, `Maviray.Pdf.Hyphenation`** | The core keeps no third-party data and stays small: the German file alone is 270 KB. The core takes any patterns a caller registers | **Chosen** |
| B. In the core | Hyphenation works with no package, but every user carries the patterns and their LPPL notices | Rejected |

**What turns hyphenation on.** The maintainer chose A.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Registering a language's patterns** | One line turns it on for a document. `Hyphenate(false)` turns it off where it isn't wanted | **Chosen** |
| B. Registering, and `Hyphenate()` on each style that wants it | Hyphenation only where asked for, but a second switch that is easy to forget | Rejected |

**How superscript and subscript are drawn.** Played back to the maintainer, and approved.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. The span's own glyphs, smaller and shifted,** by the font's `OS/2` superscript and subscript sizes and offsets | Works for every character in every font, as browsers and word processors do | **Chosen** |
| B. The font's `sups` and `subs` features | Better-drawn figures where a font has them, but only for some characters, so a span could mix both kinds | Rejected |

**What ends a paragraph inside one text.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Every forced line break but U+2028,** which breaks a line inside a paragraph | `\n` keeps working as it does in most text, and Unicode's line separator gives a break that keeps the paragraph, for an address in a letter | **Chosen** |
| B. U+2029 alone | Unicode's own paragraph separator, but nobody types it, and `\n` would never get spacing | Rejected |

**Where a hyphenation point may fall.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Between letters that no ligature joins,** found after ligatures form | Registering patterns changes no ligature, so unhyphenated lines draw as before. A point inside `ffi` is lost | **Chosen** |
| B. Every point the patterns give, found before ligatures form | Every point would block a ligature, so `office` would lose its `ffi` in every German or English text, broken or not | Rejected |

## Design

The decisions have ids, so plans and tests can refer to them. NA is the public names, HY hyphenation, PA paragraphs, SP spans, IE inline elements, and RG the release's gate.

### NA-01 Public names

| Concept | Name |
| --- | --- |
| A span's language | `TextStyle.Language(string tag)` and `TextSpanBuilder.Language(string tag)` |
| Hyphenation for a style or span | `TextStyle.Hyphenate(bool value = true)` and `TextSpanBuilder.Hyphenate(bool value = true)` |
| A language's patterns | `HyphenationPatterns`, made by `HyphenationPatterns.FromTex(string language, string content)` or `FromTex(string language, Stream content)` |
| The patterns a document uses | `HyphenationRegistry`, with `Register(HyphenationPatterns patterns)` and `static HyphenationRegistry Default` |
| A document's registry | `SettingsBuilder.Hyphenation(HyphenationRegistry registry)` |
| The package's patterns | `HyphenationRegistry.RegisterDefaultPatterns()`, an extension method in `Maviray.Pdf.Hyphenation` |
| Space between paragraphs | `TextBuilder.ParagraphSpacing(double spacing)` and `ParagraphSpacing(double spacing, Unit unit)` |
| A first-line indent | `TextBuilder.FirstLineIndent(double indent)` and `FirstLineIndent(double indent, Unit unit)` |
| A line limit | `TextBuilder.MaxLines(int lines)` |
| An element in the text | `IContainer TextBuilder.Inline(InlineAlignment alignment = InlineAlignment.Baseline)` |
| Its alignment | `enum InlineAlignment { Baseline, Middle, Top }` |
| Superscript and subscript | `Superscript(bool value = true)` and `Subscript(bool value = true)`, on `TextStyle` and `TextSpanBuilder` |
| A span's background | `BackgroundColor(Color? color)`, on `TextStyle` and `TextSpanBuilder` |
| A line's style | `enum TextLineStyle { Solid, Double, Dotted, Dashed, Wavy }` |
| Underline and strikethrough styles | `Underline(TextLineStyle style, Color? color = null)` and `Strikethrough(TextLineStyle style, Color? color = null)`, on `TextStyle` and `TextSpanBuilder`, beside today's `Underline(bool)` and `Strikethrough(bool)` |

```csharp
Document.Create(doc =>
{
    doc.Settings(s => s.Fonts(fonts).Hyphenation(new HyphenationRegistry().RegisterDefaultPatterns()));
    doc.Metadata(m => m.Language("de-DE"));                  // German text hyphenates
    doc.Page(page =>
    {
        page.Content().Text(t =>
        {
            t.Justify().ParagraphSpacing(6).FirstLineIndent(12).MaxLines(12);
            t.Span("Die Lieferbedingungen gelten für alle Bestellungen.\n");
            t.Span("Terms of delivery").Language("en-GB").Italic();
            t.Span(" apply to H");
            t.Span("2").Subscript();
            t.Span("O tanks of 10 m");
            t.Span("3").Superscript();
            t.Span(", see ");
            t.Inline().Width(10).Height(10).Image(icon);
            t.Span(" Anhang A").Underline(TextLineStyle.Wavy, Color.FromHex("#C00000"));
            t.Span(" (neu)").BackgroundColor(Color.FromHex("#FFF2A8"));
        });
    });
});
```

Every new style value inherits as today's do (L-08): page, container, span. Each can be undone on a span, as `Italic(false)` undoes an inherited italic: `Hyphenate(false)`, `Superscript(false)`, `BackgroundColor(null)`, `Underline(false)`. *The author's call, after the builder check.* The paragraph values belong to one text, as alignment does, and inherit from nowhere.

### HY-01 Hyphenation

- **A span's language** is its style's `Language(tag)`, inherited as any style value, else the document's metadata language (`MetadataBuilder.Language`). A tag is BCP 47, checked as the metadata's is, and compared without regard to case.
- **Which patterns:** the registry's patterns for the tag, else for its language subtag alone. So `de-DE` and `de-CH` take `de`, `en-US` and `en-AU` take `en`, and `en-GB` takes `en-GB` when it is registered. A span with no language, or no matching patterns, isn't hyphenated.
- **On and off:** a span hyphenates when its patterns are found and its style's `Hyphenate` isn't false. `Hyphenate()` alone changes nothing; it undoes an inherited `Hyphenate(false)`.
- **What is a word:** a longest run of letters (Unicode `L` and `M`) inside one span. Anything else ends it: punctuation, a digit, an apostrophe, U+200C or a hyphen. So `Bestellungen.` is hyphenated as `Bestellungen`, `İstanbul'da` as `İstanbul` and `da`, and `Auf‌lage`, with its U+200C, as `Auf` and `lage`. *The author's call, after the builder check.*
- **Soft hyphens decide** where the author wrote them: a run of letters in text that holds a soft hyphen between the same two break opportunities isn't hyphenated by the patterns.
- **The points:** Liang's algorithm over the word, lowercased by its language's culture (so Turkish `I` becomes `ı`, and `İ` becomes `i`), with the patterns and the exceptions of the file. A point is kept only if:
  - at least the left minimum of letters stands before it, and the right minimum after it, from the file's `hyphenmins`, or 2 and 3 when the file gives none;
  - no ligature joins the letters on either side of it (approach above). The points are found after ligatures form, and none is offered inside one.
- **A point is a break opportunity,** treated as a soft hyphen is today (T-07):
  - the line may end there, with the hyphen drawn at its end: U+2010 from the first font of the span that has it, else U+002D, else nothing;
  - the line is as wide as its text up to the point, plus the hyphen, less the kerning between the two letters;
  - the hyphen copies out as U+00AD, so the word copies out whole in a viewer that drops it;
  - a line that ends at one is justified (TX-02).
- **Greedy filling** takes the last opportunity that fits, as now. So a word is split only when it doesn't fit whole, and as late as it can be.
- **A line cut inside a word** too wide for any line (T-08, KL-02) still draws no hyphen. When a word has hyphenation points, the cut prefers the last point that fits, with its hyphen, to a cut between letters.
- **Where nothing is hyphenated,** nothing changes: the same break opportunities, ligatures, kerning and lines as 0.8.0 writes.

### HY-02 Patterns and the registry

- **`HyphenationPatterns.FromTex(language, content)`** reads a hyph-utf8 pattern file: its `\patterns{…}` and `\hyphenation{…}` blocks, in UTF-8, and its `hyphenmins` from the header's `typesetting:` entry. Comments (`%`) are skipped. A file with no patterns, or a malformed pattern, throws `FormatException`, naming the line. The language tag is checked as HY-01's are.
- **When it is checked:** `FromTex` reads all of its content at the call, copying a stream, and checks it there, so a malformed file fails at the call and never while a document is generated. The structure the patterns are looked up in is built when a document first needs the language, once, and shared by every document and thread. *The author's call, after the builder check.*
- **`HyphenationRegistry`** holds patterns by language. A later `Register` for the same tag replaces the earlier one.
- **`HyphenationRegistry.Default`** is used by a document whose settings don't name a registry, as `FontRegistry.Default` is. It starts empty.

### HY-03 The patterns package

- **`Maviray.Pdf.Hyphenation`** depends on `Maviray.Pdf` at its exact version, as the default fonts package does.
- **It embeds** `hyph-de-1996.tex`, `hyph-en-gb.tex`, `hyph-en-us.tex`, `hyph-ru.tex` and `hyph-tr.tex`, byte for byte as hyph-utf8 publishes them, from one release of hyph-utf8, which the package's notices name by its date and its commit. *Amended 2026-12-12: the newest German patterns are in hyph-utf8's release of 2026-02-21, which has no tag.*
- **`RegisterDefaultPatterns()`** registers them as `de`, `en-GB`, `en`, `ru` and `tr`, and returns the registry.
- **`THIRD-PARTY-NOTICES.md`** gains a section for each file: its copyright lines and licence, quoted from its header, and the LPPL's address for the Russian and Turkish files. A test checks that each file in the package is byte for byte the one named, by SHA-256.

### PA-01 Paragraphs in one text

- **A paragraph** of a text ends at every forced line break but U+2028 (approach above): LF, CR, CR LF, VT, FF, NEL and U+2029. U+2028 breaks the line and keeps the paragraph.
- **`ParagraphSpacing(spacing)`** adds `spacing` below every line that ends a paragraph, but the text's last. The default is 0. Where a page breaks right after such a line, the spacing isn't carried to the next page's top.
- **`FirstLineIndent(indent)`** moves the first line of each paragraph to the right by `indent`, and shortens it by as much. A justified first line is justified in what is left. The default is 0. A line that continues a paragraph on a new page isn't indented.
- **Alignment:** an indent applies to left-aligned and justified text. In centred and right-aligned text it is ignored, as word processors do.
- **Arguments:** a spacing or an indent that is negative or not finite throws `ArgumentOutOfRangeException` at the call. An indent wider than the text's width is the first line's problem, as a word too wide is (T-08).

### PA-02 The line limit

- **`MaxLines(lines)`** keeps the text's first `lines` lines, over all its paragraphs and pages, and drops the rest. `lines` is 1 or more; otherwise `ArgumentOutOfRangeException` at the call.
- **When text is dropped,** the last kept line ends with an ellipsis:
  - U+2026 from the first font of the line's last span that has it, else three full stops from that span's font, drawn in that span's style;
  - the line's clusters are dropped from its end, whole, until its text, with trailing spaces removed, and the ellipsis fit the width. A ligature is dropped whole (KL-02). At least one cluster stays, unless the line is empty;
  - the ellipsis copies out as U+2026, or as the three full stops;
  - that line isn't justified.
- **When nothing is dropped,** the limit changes nothing.
- **Widows and orphans** count the kept lines only.

### SP-01 Superscript and subscript

- **`Superscript()`** draws the span at the font's `OS/2` `ySuperscriptYSize` and raises its baseline by `ySuperscriptYOffset`, each scaled to the span's size. **`Subscript()`** uses `ySubscriptYSize` and lowers it by `ySubscriptYOffset`. A font with no `OS/2` table, or a size of 0, takes 0.65 em, raised by 0.35 em or lowered by 0.15 em. `FontSize` sets the size the shift is made from.
- **One value:** superscript, subscript or neither. A later call replaces an earlier one, and `Superscript(false)` or `Subscript(false)` returns the span to the baseline.
- **The line makes room:** the raised or lowered span's extent counts toward its line's height, so it never overlaps the line above or below.
- **The span is still text:** it is kerned and ligated within itself, falls back, copies out as its characters, and can be a link.

### SP-02 Backgrounds

- **`BackgroundColor(color)`** fills a rectangle behind each run of the span's glyphs on a line, as decorations are measured today, from the span's ascent to its descent at its size, without the leading of `LineHeight`. The run includes the span's spaces and its justification share, and not a space where the line breaks. `BackgroundColor(null)` removes an inherited background.
- **It stays in its line:** where a `LineHeight` makes the line shorter than the span's ascent and descent, the rectangle is cut to the line's top and bottom, so it never covers the line above or below. *The author's call, after the builder check.*
- **It is drawn before the line's text,** so text and decorations stay on top.

### SP-03 Underline and strikethrough styles

- **`Underline(style, color)`** and **`Strikethrough(style, color)`** turn the line on, with that style and colour. With no colour, the line takes the text's colour, as now.
- **`Underline(bool)` and `Strikethrough(bool)`** keep their meaning: they turn the line on or off, and keep the style and colour it inherits. So a span's `Underline(false)` removes a container's wavy red underline, and its `Underline()` brings it back. *The author's call, after the builder check.*
- **A solid line in the text's colour** draws exactly as 0.8.0's does.
- **Each style is drawn from today's rectangle:** its position and thickness `t` come from the font, as now. *The author's call:*
  - **Solid:** the filled rectangle, as now.
  - **Double:** two rectangles of thickness `t`, `t` apart. For an underline, the second is below the first; for a strikethrough, the pair is centred on today's position.
  - **Dotted:** round dots of diameter `t`, `2t` from centre to centre.
  - **Dashed:** dashes `3t` long with `2t` gaps, butt-ended.
  - **Wavy:** a smooth wave of line width `t`, amplitude `t`, and wavelength `6t`, centred on the line's position.

  The pattern of dots, dashes and waves starts at each run's left edge.
- **Room:** a double underline or a wave can reach below a line's descent. Its extent counts toward the line's height, as SP-01's does.

### IE-01 Inline elements

- **`Inline(alignment)`** adds an element to the text where it is called, between the spans before and after it. It returns the element's container.
- **Its box:** the element is measured with an unbounded height, shrunk to fit: at its own width, which it measures with an unbounded width, or at the width of the text's narrowest line where that is less. The narrowest line is a paragraph's first, after its first-line indent, when the indent leaves it room. One that doesn't fit the narrowest line in full is measured at the text's width. Its measured size is the box it takes in the line, and it must measure in full. One that doesn't, or is wider than the text, throws `LayoutException`, naming its path. *Amended 2026-12-14: it was measured at the text's width, so an element whose size follows the width, such as an image without a size, filled the line. In a Row's `Auto` item it then took a line of its own, and at an indented paragraph's start it threw (P3.15's final review, minor 2).*
- **In the line it is a word:** a break is allowed before and after it, and nowhere inside it. Spaces around it are the text's own. It is never hyphenated, and the text's letter spacing doesn't apply to it.
- **Alignment:**
  - `Baseline`: the box's bottom stands on the line's baseline;
  - `Middle`: the box's middle is at the line's baseline less half the x-height of the span before it, or of the text's first span;
  - `Top`: the box's top is at the line's top.

  The box's extent above and below the baseline counts toward the line's height.
- **Justification** treats it as a word, so the spaces around it stretch.
- **Drawing:** the element draws at its box's top-left, on the page its line is drawn on, with that page's context. A line moves to the next page whole, with its elements. *Amended on 2027-01-01, by [#285](https://github.com/Maviray/pdf/issues/285): it is drawn in its box, a bounded height, and not every element that measured in full in an unbounded one fits there. An element that fills a bounded height, such as a turned wrap or a stretched image, takes all of it, and a column or a table with one had no room for what comes below. That was lost, without an error. An element that doesn't fit its box in full is now drawn with the heights it has in an unbounded height: a column, a row, a table and a table's header and footer that don't fit in the height they are given lay their items out in an unbounded one, where what they need there does. In a row that keeps the widths too: a turned picture is wider in a greater height, and the text beside it lost its last words. So a height that is set is still filled. An element that fits its box is drawn as before. One that doesn't fit with those heights either throws `LayoutException`, naming its path, and says that the images and the `AspectRatio` boxes in it need a width.*
- **Copy-out:** nothing of the text stands for it. Text the element draws copies out as its own.
- **Paths:** the element's path is the text's path, then `Inline n`, counted from 1 in the text.

### RG-01 What doesn't change

- **A document that uses none of `Language`, `Hyphenate`, `HyphenationRegistry`, `Hyphenation`, `ParagraphSpacing`, `FirstLineIndent`, `MaxLines`, `Inline`, `Superscript`, `Subscript`, `BackgroundColor` and the styled `Underline` and `Strikethrough`** is written as in 0.8.0, byte for byte, and runs the passes it runs in 0.8.0. A metadata language changes nothing while no patterns are registered.
- **The gate files** use none of them, so they keep the hashes 0.8.0's gate recorded, and their approved renders. Each work item's log records the comparison.
- **The benchmarks:** the scenarios don't change, and the allocation guard keeps its ceilings.

### RG-02 The 0.9.0 gate

**A paragraph sampler,** in PDF/A-2b, with the patterns package registered, covers:
- **Hyphenation:** a justified paragraph in each of German, British English, American English, Russian and Turkish, narrow enough that each splits at least three words. One Turkish word starts with `I`, and one German paragraph holds a word with an author's soft hyphen. A span with `Hyphenate(false)` in a hyphenated paragraph.
- **Paragraphs:** one text of three paragraphs, with spacing, a first-line indent and justification, one of them holding a U+2028. A text cut by `MaxLines`, whose ellipsis line is checked.
- **Inline elements:** an image and a framed box in a line, one of each alignment, and one at a line's start.
- **Spans:** a chemical formula and a footnote mark, a background on a span over a line break, and every line style for underline and strikethrough, in a colour other than the text's.

It passes when:
- qpdf and veraPDF pass it;
- read back from the file:
  - every word the sampler's source holds copies out whole, from pdftotext and PDFium: a hyphenated word as its letters, with at most U+00AD between them;
  - each line that ends in a hyphen splits its word at a point its language's patterns give, and no line ends in a hyphen that the whole word would have fit;
  - the paragraphs' first lines start `indent` to the right of their other lines, within 0.5 pt, and the spacing between paragraphs is `spacing` more than between their lines;
  - the cut text has `MaxLines` lines, its last ends in `…`, and none of its words after the cut appear;
  - each inline element's box stands where its alignment puts it, within 0.5 pt;
- the only diagnostics are those it sets out to raise;
- its renders match the approved ones.

**Also:**
- every other gate document keeps its hash and renders (RG-01);
- the error cases of HY-02, PA-01, PA-02 and IE-01 have tests;
- the viewer check gains the paragraph sampler: copying its hyphenated words, and how each viewer shows its line styles and inline elements, in Acrobat, Chrome and Firefox.

### RG-03 Documentation and delivery

This spec, the release index and the design document's amendments ship in one docs pull request. The amendments (draft v0.16):
- **Public API design:** NA-01's names for text, hyphenation and inline elements.
- **Text pipeline:** step 4, line breaking, gains hyphenation (HY-01), and paragraphs inside one text (PA-01).
- **Packages:** `Maviray.Pdf.Hyphenation`, with the four languages' patterns and their notices (HY-03).
- **Open questions:** hyphenation languages, decided: the four languages' hyph-utf8 files, with their licences.

When 0.9.0 is released, the README's status names hyphenation, the paragraph features and the span features, and its layout lists the patterns package.

## Work items

They run in order. Each later item builds on the one before, and the renders are approved once, in the gate.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P3.11** Hyphenation | NA-01's `Language`, `Hyphenate`, `HyphenationPatterns`, `HyphenationRegistry` and `Hyphenation`; HY-01, HY-02 | Liang's algorithm on known words; exceptions; minimums; Turkish casing; the registry's lookup; points never inside a ligature; the hyphen's width, glyph and copy-out; greedy and justified lines; cuts that prefer a point; nothing changes without patterns | The suite passes, and every gate file keeps its hash |
| **P3.12** The patterns package | HY-03 | The five files byte for byte, by SHA-256; their registration; a sample word per language; the notices in the package | The suite passes, the package packs with its notices, and every gate file keeps its hash |
| **P3.13** Span features | NA-01's `Superscript`, `Subscript`, `BackgroundColor`, `TextLineStyle` and styled lines; SP-01 to SP-03 | Sizes and shifts from `OS/2` and the fallback; line heights; background rectangles across lines; each line style's geometry; PDF/A | The suite passes, and every gate file keeps its hash |
| **P3.14** Paragraph features | NA-01's `ParagraphSpacing`, `FirstLineIndent` and `MaxLines`; PA-01, PA-02 | Paragraph ends, U+2028; spacing at page breaks; indents across pages and alignments; the ellipsis's fallback, fit and copy-out; widows and orphans with a limit | The suite passes, and every gate file keeps its hash |
| **P3.15** Inline elements | NA-01's `Inline` and `InlineAlignment`; IE-01 | Breaks around elements; each alignment; line heights; justification; splitting across pages; paths and errors; page-dependent content inside one | The suite passes, and every gate file keeps its hash |
| **P3.16** 0.9.0 gate | RG-01, RG-02 | The paragraph sampler and its renders | All of RG-02 passes in CI |

## Risks

- **Pattern quality.** hyph-utf8's patterns miss some points and, rarely, allow a wrong one. The gate checks points against the patterns, not against a dictionary, and the anti-goal is a split the patterns don't allow.
- **The German file's size.** It is 270 KB of patterns, checked when it is registered and built into its lookup structure when a document first needs it. Both times are measured in P3.12 and recorded; no benchmark target covers them.
- **The core's text preparation grows.** Hyphenation, paragraphs and inline boxes all enter the line filler, the most tuned code in the library. Each item's log records the benchmarks' allocations against the guard.
- **Viewers differ** on copying text across a hyphenated line end, as they do for soft hyphens today (T-07). The viewer check records what each does.
- **Transformations come in 0.10.0.** A rotated or scaled inline element will need its box transformed then.

## Left to the builder

- Internal type and member names, the trie that holds the patterns, and how hyphenation points join the line filler's prefix sums.
- How inline boxes join the text's caches across pages and passes, within IE-01: each page's lines use the element's size measured on that page.
- The paragraph sampler's content, within RG-02, and the tool that checks hyphenation points against the patterns.
- The exact wording of messages, which plans pin in tests.
