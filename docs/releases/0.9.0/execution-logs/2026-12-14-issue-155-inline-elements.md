# #155 P3.15 Inline elements: execution log

Issue [#155](https://github.com/Maviray/pdf/issues/155). Plan: [2026-12-14-issue-155-inline-elements.md](../plans/2026-12-14-issue-155-inline-elements.md).

- **Approval:** the maintainer approved the plan on 2026-12-14 ("approved. go ahead").
- **The branch:** `feature/155-inline-elements`, cut from `develop` at `77b081c`, the merge of [#169](https://github.com/Maviray/pdf/pull/169).
- **How it was built:** in one session, with one fresh reviewer for the whole branch at the end. Review minors go to the maintainer, with a question.
- **The baseline** on `77b081c`, in Release: 3,257 of 3,257.

## 2026-12-14

- **Task 1, a box in a text's line** (`1afa004`):
  - **Red:** the build failed on `InlineSpan`.
  - **What was built:**
    - `InlineAlignment`, public: `Baseline`, `Middle` and `Top`.
    - `InlineSpan`, a `TextSpan` of one U+FFFC that holds its element's index, its alignment and its box's size. `TextSpan` is unsealed for it.
    - Preparation starts a cluster at each inline span's start and end, so a mark after U+FFFC is a cluster of its own. The span has no glyphs, so nothing is missing, kerned, ligated or hyphenated in it.
    - The fill gives its cluster a new kind, `ClusterKind.Inline`, as wide as the box. It has no letter spacing or kerning, and it is a word, not a stretchable space, in justification.
    - On a line it is a `GlyphRun` of its span with no glyphs, at the box's left edge. Its extent, for now, stands on the baseline.
  - **Three rulings:**
    - **`ASpaceAfterABoxAtALinesStartStretches` was added beyond the plan.** The plan's stretch mutant also made the box a stretchable space, and its "not a word" half was hidden by the line that sets a word. A mutant that only stops the box being a word now fails it.
    - **`InlineSpan` checks its arguments:** an index of 0 or more, a defined alignment, and a finite width and height of 0 or more. The plan named none.
    - **An inline span never draws a decoration, link area or background,** whatever its style, and its hyphen and stroke metrics aren't measured. IE-01 says an element styles itself; the Text element gives it a plain style anyway.
  - **Green:** 11 of 11, with `InlineBoxTests`.
  - **The mutants,** each restored and touched before the next:

    | Mutant | Tests that failed |
    | --- | --- |
    | The box 0 wide | 8 |
    | The box letter-spaced | 1 |
    | No cluster start after the box | 1 |
    | The box a stretchable space | 1 |
    | The box not a word | 1 |

  - **The suite:** 3,268 of 3,268 in Release. The ten gate files and the navigation sampler keep their hashes.
- **Task 2, the box's alignment** (`578707b`):
  - **Red:** the build failed on `XHeight` and `TopIn`.
  - **What was built:**
    - `TrueTypeFont.XHeight`, from `OS/2.sxHeight`, in tables of version 2 and later; else null.
    - `InlineSpan.XHeight`, the font's at the span's size, else half an em, and `TopIn(line)`, the box's top in its line.
    - A box's extent by its alignment, with `h` its height and `x` the x-height: `Baseline` takes `h` above the baseline and 0 below; `Middle` takes `h/2 + x/2` above and `h/2 - x/2` below.
    - A `Top` box hangs from its line's top: once the line's other extents are known, the line's depth below its baseline becomes at least `h` less its height above it. A line with nothing else on it has a height above its baseline of 0.
  - **Two rulings:**
    - **A `Top` box's extent is stored as negative infinity** in the span arrays, which `BuildLine` skips and then hangs with `HangBoxes`. That is the plan's "applied after the line's other extents", with no new field; a font's extents are always finite.
    - **`TheXHeightIsTheSpansAtItsSize` is a theory with a superscript case,** at the engine's level. The plan's glyph-size mutant can't be seen through a plain style, whose glyph size is its size.
  - **Green:** 72 of 72, with `InlineAlignmentTests`, `TrueTypeFontTests` and `InlineBoxTests`.
  - **The mutants,** each restored and touched before the next:

    | Mutant | Tests that failed |
    | --- | --- |
    | `Middle` centred on the baseline | 1 |
    | A `Top` box hung below its whole height | 3 |
    | The x-height at the span's size, not its glyph size | 1 |
    | A missing x-height taken as 0 | 2 |

  - **The suite:** 3,283 of 3,283 in Release. The ten gate files and the navigation sampler keep their hashes.
- **Task 3, elements in a text's lines** (`a179bfe`):
  - **Red:** the build failed on `TextInline`.
  - **What was built:**
    - `TextBuilder.Inline(alignment)`, which returns the container of an element set in the text's line, between the spans before and after it.
    - The text's node keeps each element with the number of spans before it, and inserts an inline run for each when it builds. The element checks that its inline runs and its elements match in number, and adopts each element as `Inline n`.
    - Each layout measures the elements from the cursor on at the text's width and an unbounded height. An element before the cursor keeps the size it was drawn at. An answer other than `Full` throws, naming the element's path, the space and what it needs. `LayoutEngine`'s `Needs` moved to `LayoutErrors` for it.
    - The prepared text is prepared again when an element's size changes. The inline span's style is the span's before it, else the text's first span's, else the text's own: its fonts and size, with nothing else.
    - The element draws each element of a line it draws at the box's top-left, after the line's text and links. `Reset` resets them, and a text shows the page count when one of its elements does.
  - **Five rulings:**
    - **`AHeadersElementsDrawOnEveryPage` also holds an inline text,** and checks that it draws on every page. `PageProbe`'s `Reset` does nothing, so the planned `Reset` mutant survived the probe alone; a text's cursor needs the reset.
    - **The text's node keeps (spans before, slot, alignment) for each element** and inserts the inline runs when it builds. The element checks that the two match in number.
    - **The tests build the messages they expect with `LayoutErrors.Size`,** so their sources stay ASCII without the space's multiplication and infinity signs. A change to `LayoutErrors.Size` would pass them unnoticed; its own tests pin it.
    - **A box that a line limit drops still counts toward its line's height,** as every dropped cluster's span does: P3.14 gives the ellipsis line the line's height as filled.
    - **Elements in text a line limit drops are still measured,** and one that can't fit throws. Measuring comes before the fill knows which lines the limit keeps.
  - **Green:** 59 of 59, with `InlineElementTests`, `TextBuilderTests` and `PublicApiTests`.
  - **The mutants,** each restored and touched before the next:

    | Mutant | Tests that failed |
    | --- | --- |
    | Elements measured at the available height | 3 |
    | A `Partial` answer accepted | 1 |
    | `Reset` leaving the elements | 1 |
    | No new preparation when a size changes | 1 |

  - **The suite:** 3,306 of 3,306 in Release. The ten gate files and the navigation sampler keep their hashes.
- **Task 4, the documents, RG-01 and the records:**
  - **The tests:** `InlineElementDocumentTests`, with four tests, and `ConformanceVeraPdfTests.ADocumentWithInlineElementsPasses`, for PDF/A-2b and 3b. They check Tasks 1 to 3 from the file, so they passed at once. Three mutants show they can fail:

    | Mutant | Tests that failed |
    | --- | --- |
    | A `Baseline` box 1 pt lower | 1 |
    | `Middle` centred on the whole x-height | 1 |
    | The elements not drawn | 3 |

    - **`ABaselineImageStandsOnTheBaseline`:** `ab`, the image, `cd`. The image's bottom is the runs' baseline, and `cd` starts at its right edge.
    - **`AMiddleImageIsCentredOnHalfTheXHeight`:** the image's centre is 3.216 pt above the baseline: half of Noto Sans' x-height, 536 units, at 12 pt.
    - **`NothingCopiesOutForAnElement`:** pdftotext and PDFium both copy `Price each`, with no U+FFFC.
    - **`TextInAnElementCopiesOutAsItsOwn`:** both copy `see note here`.
    - **`ADocumentWithInlineElementsPasses`:** a justified text 200 wide over seven lines, with the image at its start, a framed text and an image hung from its line's top. veraPDF accepts both flavours.
  - **Two rulings:**
    - **The image is set 12 by 12 with `ImageFit.Stretch`.** `rgb.jpg` is 48 by 32, so a width and a height alone would fit it inside the box.
    - **The framed `note` is `Middle`-aligned,** so its baseline lies 1.44 pt below the line's, and both readers keep it on the line.
  - **RG-01's comparison:** the Release suite ran on `77b081c` too, 3,257 of 3,257, in a throwaway worktree, and each PDF both runs write was compared.
    - 365 of the 369 are the same. 247 are byte for byte, and 118 differ only in their dates, IDs and XMP UUIDs, which change with each run.
    - The other four come from theories that save every case under one file name, so the case that runs last wins, and each file holds a different case on each side: `TheXmlIsByteForByteTheCallers` an attachment of 1,065 bytes against 1,056, `WebAddressesAreWrittenInAscii` another address, `SectionNamesFollowTheRules` the name `a` against `A-b_c.1`, and `VeraPdfAcceptsAConformingPage` PDF/A part 3 against 2.
    - The six new PDFs are the new tests': four from `InlineElementDocumentTests`, and the 2b and 3b cases of `ADocumentWithInlineElementsPasses`.
  - **The gates:** the ten gate files and the navigation sampler keep their hashes on both.
  - **The guard** on Windows, two runs of each in one session:

    | Scenario | `77b081c` | The branch | Change |
    | --- | --- | --- | --- |
    | invoice | 1,227,736 and 1,227,736 | 1,228,888 and 1,228,888 | +1,152, +0.09% |
    | report | 142,163,688 and 142,044,624 | 141,943,432 and 142,155,816 | none beyond the runs' own spread |
    | table | 323,189,128 and 323,189,136 | 323,589,680 and 323,587,160 | about +399,000, +0.12% |
    | catalogue | 617,831,872 and 617,826,656 | 617,819,520 and 617,824,520 | none beyond the runs' own spread |

    The table uses 92.5% of its ceiling, against 92.4% on `77b081c`, as ruling 1 measured. The two null references account for all of it: with only them added to `77b081c`, two runs gave the invoice 1,228,888 bytes and the table 323,565,824 and 323,587,104. Together they cost about 47,000 bytes more than the 352,000 ruling 1 measured for each alone.
  - **The records:**
    - this log, with the plan;
    - the release index's rows for #155, for #154 with #167's merge, and for #168 with #169's merge, the runs on its CI record and the first run of the cache workflow on `develop`;
    - #167's CI-record run, in the P3.14 log's table: [49136273011](https://github.com/Maviray/pdf/actions/runs/49136273011), on `ae151f9`, passed on its second attempt, after Maven Central refused the first with HTTP 429. #167 merged on 2026-12-14 as `3c16a18`.
  - **The suite:** 3,312 of 3,312 in Release, with every validator and none skipped.
- **The review:** one fresh reviewer, on Opus, read the whole branch, `77b081c..3c89a48`, in two passes.
  - **What it verified,** in a worktree of its own:
    - the Release suite, 3,312 of 3,312, and the ten gate files and the navigation sampler by their hashes;
    - kerning and ligatures can't cross a box: a kerning run needs one span, and a cluster without glyphs ends a ligature chain;
    - a text without elements holds nothing new but the two null references;
    - inline page numbers and page counts in a header read right on all 12 pages of a document, and a text in a table that splits over three pages draws all 40 of its inline images;
    - Review Focus 1 to 5 hold, apart from what minor 2 below says of the first.
  - **Critical:** none.
  - **Important, fixed by tests that failed first, in `95360f3`:**
    - **Text in an element copied out of order in PDFium,** the engine of Chrome's and Edge's viewers, in the default alignment. Each line drew its elements after all its text, and a `Baseline` framed text stands 4.5 pt above the line's baseline, so PDFium read it as a line of its own after the line's text: `see here note`, not `see note here`. pdftotext read it in its place.
      - **Task 4's ruling hid it:** the copy-out test's note was made `Middle`-aligned, where PDFium keeps it on the line. The plan named no alignment, so it meant the default, and a failure there was a finding for Task 3.
      - **The fix:** a line that holds a box is drawn in reading order: the runs before each box, then its element, then the runs after it. `ICanvas.DrawTextLine` takes a range of runs, all of them by default, and draws the line's decorations only with the part that ends the line. A line without a box is drawn whole, as before, so RG-01 is untouched.
      - **The proof:**
        - `TextInAnElementCopiesOutAsItsOwn` is a theory over all three alignments, each case saved under its own name. Its `Baseline` case failed in PDFium, `see here note`, and passes now.
        - `TextInAnElementCopiesOutInItsLine`, a note in a wrapped text's second line, failed, copying `holds a in its middle, note and`, and passes now.
        - `InlineElementTests.ALineDrawsItsTextAndElementsInReadingOrder` failed, as the line was drawn whole, and passes now.
        - `PdfCanvasTests.APartOfALineDrawsItsRunsAndTheLastPartTheDecorations` failed to build without the range, and passes now.
        - Two mutants turned them red: the decorations drawn with every part, and a part drawn from the line's first run.
        - Two `TextBuilderTests` that took a line to be one call now say it is drawn in two parts.
      - **The suite:** 3,317 of 3,317 in Release, with every validator and none skipped. The gate files and the sampler keep their hashes, and the 369 PDFs both runs write compare with `77b081c`'s as before; the nine new ones are the new tests'.
  - **Two rulings:**
    - **A line that holds a box adds its link areas after its parts and elements are drawn,** where before they came between its text and its elements. An inline element's own links now come before its line's in the page's annotation order.
    - **The behaviours the reviewer set aside stand,** each by IE-01 or the plan's rulings: an inline text's baseline is the box's bottom; it takes none of the outer span's style; a width-dependent element prepares the text again at each width a Row measures; an ellipsis after a box takes the box's plain style; no face substitution is reported for an inline span; a text of elements alone needs its family registered; sections, headings and contents entries inside an element draw through its offset like any child.
  - **Minors, for the maintainer:**
    - **A box that a line limit drops still sets the cut line's height.** On the test font, `ab`, a `Top` box 20 by 50, then `cd ef`, a line feed and `gh`, with `MaxLines(1)` at width 40, draw `ab...` on a line 50 pt high, against 10 without the box. A dropped glyph span does the same, by P3.14's rule, but a box can be as tall as it likes.
    - **An element whose size follows the width,** such as an image without one, fills the text's width, as IE-01 says. In a Row's Auto item, `ab `, an unsized image and ` cd` give one line at the natural measure, and three lines at the width it gave, the image 81.5 by 54.3 on its own; after a first-line indent at a paragraph's start it throws. `Inline`'s doc could say to give images a size.
    - **Docs:** `Element`'s class doc still says the spaces it is measured in are finite but for a Row's Auto width, and `InlineAlignment.Middle`'s doesn't say that a text with no spans takes its own style's x-height.
- **CI** on pull request [#170](https://github.com/Maviray/pdf/pull/170). The branch reads the x-height from `OS/2`, in `src/Maviray.Pdf/Fonts`, so Fuzz runs with Build:

  | Run | Commit | Result |
  | --- | --- | --- |
  | [49270429016](https://github.com/Maviray/pdf/actions/runs/49270429016) | `c4e637b` | Build passed: 3,343 of 3,343, 551 of 551 without ICU, and the allocation guard within its ceilings: invoice 1,225,816 bytes, report 141,896,888, table 322,535,368, catalogue 617,822,424. The table uses 92.2% of its ceiling. It restored veraPDF and Mustang from `develop`'s cache, which the cache workflow filled on `77b081c`, and downloaded nothing: the first pull request to do so |
  | [49270429072](https://github.com/Maviray/pdf/actions/runs/49270429072) | `c4e637b` | Fuzz passed: `font`, `jpeg` and `png` each an hour, from 10:57 to 11:58 UTC, with no finding |
  | [49281340404](https://github.com/Maviray/pdf/actions/runs/49281340404) | `384eb52` | On the CI record. Build passed, restoring veraPDF and Mustang from `develop`'s cache and downloading nothing: 3,343 of 3,343, 551 of 551 without ICU, and the allocation guard within its ceilings: invoice 1,225,816 bytes, report 141,744,928, table 322,523,248, catalogue 617,843,384 |
  | [49281340505](https://github.com/Maviray/pdf/actions/runs/49281340505) | `384eb52` | On the CI record. Fuzz passed: `font`, `jpeg` and `png` each an hour, from 12:00 to 13:01 UTC, with no finding |
  | [49298297372](https://github.com/Maviray/pdf/actions/runs/49298297372) | `719e362` | After the minors. Build passed, restoring veraPDF and Mustang from `develop`'s cache and downloading nothing: 3,352 of 3,352, 555 of 555 without ICU, nine and four more than before, the minors' tests, and the allocation guard within its ceilings: invoice 1,225,816 bytes, report 141,746,880, table 322,268,280, catalogue 617,831,024 |
  | [49298297284](https://github.com/Maviray/pdf/actions/runs/49298297284) | `719e362` | After the minors. Fuzz passed: `font`, `jpeg` and `png` each an hour, from 13:33 to 14:34 UTC, with no finding |
  | [49310694876](https://github.com/Maviray/pdf/actions/runs/49310694876) | `fa1a41a` | On the CI record. Build passed, restoring veraPDF and Mustang from `develop`'s cache and downloading nothing: 3,352 of 3,352, 555 of 555 without ICU, and the allocation guard within its ceilings: invoice 1,225,816 bytes, report 141,809,656, table 322,538,920, catalogue 617,835,416 |
  | [49310694842](https://github.com/Maviray/pdf/actions/runs/49310694842) | `fa1a41a` | On the CI record. Fuzz passed: `font`, `jpeg` and `png` each an hour, from 14:35 to 15:36 UTC, with no finding. Merged on 2026-12-14 as `31e2d70`, whose tree is `fa1a41a`'s |
- **The minors,** fixed in this pull request at the maintainer's request of 2026-12-14. For the second, the maintainer chose, of three fixes put to them, the one that shrinks an element to fit, which amends IE-01:
  - **A box that a line limit drops no longer sets the cut line's height** (minor 1). `BuildLine` skips a box after the clusters the line keeps, and hangs only the `Top` boxes it keeps.
    - **Red:** `InlineBoxTests.ABoxALimitDropsLeavesItsLinesHeight`, a theory over the three alignments of `ab`, a box 20 by 50 and `cd ef`, a line feed and `gh`, filled at 40 pt to one line. The line `ab...` was 52 pt high on `Baseline`, 50 on `Middle` and 50 on `Top`, where its text is 10. It passes now.
    - `OnlyTheTopBoxesALineKeepsHang`, a line that keeps a `Top` box 6 high and drops one 50 high, pins the second change.
    - **Mutants,** each red: the skip turned off, failing the `Baseline` and `Middle` cases, and the hanging over the whole line as filled, failing the second test. A dropped `Top` box sets nothing on its own, since the skip keeps it from asking for a hang.
  - **An element is shrunk to fit** (minor 2). It is measured at an unbounded width for its own, then at that width, or at the narrowest line's where that is less: a paragraph's first, after its first-line indent, when the indent leaves it room. One that can't fit the narrowest line in full is measured at the text's width. IE-01, `TextBuilder.Inline`'s doc and `TextElement`'s are amended.
    - **Red:**
      - `AnImageTakesItsOwnSize`: an image of 48 by 32 pt filled the 200 pt text, 133 pt high, and orphan control kept the text from a space 100 high;
      - `AnImageAtAnIndentedParagraphsStartShrinksToItsLine` threw `Inline 1 is 200 pt wide after a first-line indent of 20 pt, and the space is 200 pt.`;
      - `AnAutoItemsImageKeepsItsLine`: at the width its natural measure gave, the text was 76.7 pt high, on three lines, against 34.1 on one;
      - `AnElementIsMeasuredUnboundedThenAtItsOwnWidth`, which replaces `AnElementIsMeasuredAtTheTextsWidth`, saw two measures at 200.
    - `AnImageWiderThanTheTextShrinksToIt` and `AFixedElementTooWideForTheFirstLineTakesTheNext` passed before the change and pin what it keeps: an image of 400 pt is 200 wide, and a block of a fixed 190 pt, after `ab ` in a text indented 20, takes the second line.
    - **Mutants,** each red: the fallback to the text's width removed, failing the fixed block and `AnElementOverflowingAnIndentThrows`, and the indent left out of the narrowest line, failing the indented image.
  - **The docs** (minor 3): `Element`'s contract names the spaces a text measures its elements in, and `InlineAlignment.Middle` says that a text with no spans takes its own style's x-height.
  - **Rulings:**
    - **An element that can't fit the narrowest line in full is measured at the text's width.** Measured at the narrowest line alone, a block of a fixed 190 pt in a text 200 wide and indented 20 would throw wherever it stood, though every line but a paragraph's first holds it. Cost if wrong: such a block at an indented paragraph's start still throws, as before, naming the indent.
    - **An indent that leaves the first line no room changes nothing in the measuring,** since the text throws for the indent anyway. Cost: none.
    - **A dropped glyph span still counts toward the cut line's height,** by P3.14's rule; only boxes don't. Cost if wrong: as before, a dropped span of a larger size makes the cut line taller than what it shows.
    - **An element is measured twice in each layout, three times on the fallback,** where it was once. Cost: time, for texts with elements only.
    - **IE-01 is amended in place, with a dated note,** as HY-03 was, since 0.9.0 hasn't shipped.
  - **The suite:** 3,326 of 3,326 in Release, with every validator and none skipped. The gate files and the sampler keep their hashes, and the 369 PDFs both runs write compare with `77b081c`'s as before; the nine new ones are the branch's tests'. The allocation guard is CI's to check: a text without elements runs no new code but one comparison per span on a line.
