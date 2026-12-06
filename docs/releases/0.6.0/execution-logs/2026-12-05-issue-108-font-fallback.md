# P2.20 Font fallback: execution log

Issue [#108](https://github.com/Maviray/pdf/issues/108). Plan: [2026-12-05-issue-108-font-fallback.md](../plans/2026-12-05-issue-108-font-fallback.md).

The maintainer approved the plan on 2026-12-05. The branch `feature/108-font-fallback` is cut from `develop` at `b13b362`, the merge of P2.19. The plan was built in one session, with one fresh reviewer for the whole branch at the end.

## 2026-12-05

- **Task 1, fallback in the text engine** (`04cc66f`):
  - **Red:** a build failure on `SpanStyle`'s fallbacks and `GlyphRun.FontIndex`. Then 7 of 11 tests failed against stubs. The four that held didn't depend on fallback yet.
  - **The engine:**
    - cluster starts are found before glyphs are resolved;
    - each cluster, part by part where it straddles spans, takes the first font that draws all of it;
    - each code point keeps its font's index, which `GlyphRun.FontIndex` carries to drawing, and a run splits where the font changes;
    - `PdfCanvas` embeds the run's own font.
  - **Mutants:** 5 of 5 failed a test:
    - each code point falling back on its own;
    - the fonts tried from the last;
    - line metrics from the last font;
    - the hyphen only from the first font;
    - `UsesFont` always true.
- **Task 2, fallback families** (`73245bc`):
  - **Red:** a build failure on the `FontFamily` overloads and `ResolvedTextStyle.Fallbacks`.
  - **The test font:** DejaVu Sans 2.37, Regular and Bold, with its `LICENSE`, in `tests/Maviray.Pdf.Tests/Fonts/DejaVu/`, with their checksums tested.
  - **The public API grows by exactly** the two `FontFamily(string family, params string[] fallbacks)` overloads, on `TextStyle` and `TextSpanBuilder`.
  - **The document tests** show:
    - ✓ ✗ ≤ ≥ → drawn from DejaVu Sans and copying out;
    - the bold fallback face used;
    - only the fonts that draw embedded;
    - lines with fallback glyphs evenly spaced;
    - a PDF/A-2b document passing veraPDF, and one with U+4E2D refused, naming `NotoSans-Regular`;
    - a span with its own family losing the inherited fallbacks.
  - **Mutants:** 5 of 5 failed a test:
    - `Over` keeping the inherited fallbacks under a child's family;
    - a fallback's substitution reported without `UsesFont`;
    - `TextSpanBuilder` dropping the fallbacks;
    - `PdfCanvas` embedding the first font for every run;
    - a blank fallback accepted.

    The second was first written as `if (false)`, which fails the build on unreachable code, so it was rewritten.
  - **Rulings:**
    - **`ResolvedTextStyle` compares its fallbacks name by name.** A record compares a list member by reference, and two existing tests compare whole resolved styles. No product code compares them.
    - **A substitution travels as an internal record, `FaceSubstitution`,** in place of a tuple, because ruling 9 needs its span and font index.
    - **The DejaVu `LICENSE` is pinned to LF line endings** in `.gitattributes`, as Noto's `OFL.txt` is, so its tested checksum holds on every platform.
    - **`ASpanCanNameItsOwnFallbacks` was added.** The plan's tests set fallbacks only on the page default, so the `TextSpanBuilder` mutant couldn't fail any of them.
  - **The Release suite,** with every validator required, passed 2,478 of 2,478.
- **GT-01:** the seven gate files keep their 0.5.0 SHA-256 values:
  - `HelloWorldPassesEveryValidator.pdf`: `78781de5…`;
  - `FontsGatePassesEveryValidator.pdf`: `90b7fac5…`;
  - `TextGatePassesEveryCheck.pdf`: `58c1f7f4…`;
  - `InvoiceGatePassesEveryCheck.pdf`: `25c3d2ce…`;
  - `EInvoiceGatePassesEveryCheck.pdf`: `930f0d7e…`;
  - the image sampler: `a9d5ee43…`;
  - the composition sampler: `061ee31c…`.
- **Whole-branch review** by a fresh reviewer: ready with fixes, with no critical finding, one important and six minor.
  - **It confirmed** the Release suite, GT-01's hashes, and the five Review Focus items, by probes of its own:
    - a cluster across spans, both ways round;
    - a justified line of fallback glyphs ending within 0.004 pt of the margin;
    - a family named twice, embedded once;
    - a span's own family dropping the inherited fallbacks;
    - PDF/A through veraPDF, in both directions.
- **Fixed** (`2d47e38`):
  - **The soft hyphen's hyphen** came from the first font with U+2010, searching every font before any for U+002D. So a first font with U+002D alone drew a fallback's hyphen, and embedded the fallback for it. TX-04 says the first font that has either. The plan's ruling 5 is amended.
    - **Red, then green:** `TheFirstFontWithEitherHyphenDrawsTheSoftHyphen`. Font 1 was drawn where font 0 should be.
  - **The Release suite** passed 2,479 of 2,479, with the gate hashes unchanged.
- **Ruling on cost:** preparation is about 10% slower in the common case. That is about 2 ms for a 207,000-character paragraph, the reviewer measured. TX-04 says a covered cluster costs what it cost before. The work and the allocations are the same; the cost is a second pass and a call for each cluster. It is far below filling and writing, and the P3 benchmarks will measure it. A fast path for spans with one font would take it back.
- **Rulings on what the reviewer set aside:**
  - **A cluster's base and mark can come from different fonts across spans,** the cost the plan's ruling 2 states.
  - **Missing glyphs and substitutions are judged for the whole paragraph,** as L-14 judges missing glyphs.
  - **The first family's substitution is reported** even when it draws nothing in the span, as in 0.5.0.
  - **An unregistered fallback fails even if it would draw nothing,** as TX-04 says. Its message is the family's, as TX-04 asks, hint included.
  - **A family listed twice is tried twice** for a cluster the first misses, with no effect on the file.
  - **A tall fallback glyph can reach outside the first font's line box,** because TX-04 takes the metrics from the first font.
  - **PDF/A's error names the first font,** which is right, because only it draws `.notdef`.
  - **The overloads take `params string[]`,** as TX-01 fixes.
  - **One font file registered under two family names is embedded twice,** as the registry already does.
- **Deferred minors:**
  - `UsesFont` ignores the soft hyphen's hyphen, so a fallback that draws only a hyphen doesn't report its substituted face. After the fix, that happens only when the first font has neither hyphen;
  - `TextSpanBuilder.FontFamily(string)`'s XML doc doesn't say it drops inherited fallbacks, as `TextStyle`'s does;
  - `PreparedParagraph.Missing`'s summary still speaks of the span's font;
  - the line-spacing document test can't catch a bug that takes the tallest font, because DejaVu's extent is smaller than Noto's. The test of a cluster across spans asserts nothing about the mark, and lacks the reverse case;
  - `TestFonts.DejaVuSans(string)` is unused.
- **Pull request** [#113](https://github.com/Maviray/pdf/pull/113) into `develop`.
  - **CI** run [47578741528](https://github.com/Maviray/pdf/actions/runs/47578741528), on `0e1edd1`, passed 2,479 of 2,479, and the text tests without ICU 330 of 330. Its seven gate files have the 0.5.0 SHA-256 values on Linux too.
