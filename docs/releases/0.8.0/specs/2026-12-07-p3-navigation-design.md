# P3 Links, bookmarks, contents and page numbering: design

**Status:** approved, 2026-12-07, in [#133](https://github.com/Maviray/pdf/pull/133); PN-04 added 2026-12-08, after P3.9's review. Release 0.8.0. The second spec for phase P3 of the [design document](../../../design/Maviray.Pdf-Design-Document.md), which this spec amends to draft v0.15. It builds on:
- the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), for page sets and passes (L-04) and the Text element (L-07);
- the [P2 e-invoices spec](../../0.2.0/specs/2026-11-30-p2-e-invoices-design.md), for PDF/A (E-03, E-04) and the catalog's `/Names` (E-05);
- the [P2 composition spec](../../0.5.0/specs/2026-12-03-p2-composition-design.md), for page components, `PageInfo` and the passes (CO-03, CO-04);
- the [P2 text, canvas and rendering spec](../../0.6.0/specs/2026-12-05-p2-text-canvas-rendering-design.md), for the approved renders (VR-01 to VR-04);
- the [P3 kerning, ligatures and benchmarks spec](../../0.7.0/specs/2026-12-06-p3-kerning-ligatures-benchmarks-design.md), for the benchmarks and the gate files' hashes.

## Intent

This spec gives a long document its navigation, FR-19 and FR-32:
- **links:** any container or span opens a web address, or jumps to a named place in the document;
- **bookmarks:** headings make the outline a viewer shows in its side panel;
- **a contents page:** a ready-made list of the headings, with dot leaders and page numbers, each entry a link;
- **page numbering:** a page set can restart the numbering, in 1, i, I, a or A, and the viewer's page box shows the same labels.

**Who it serves:** reports, manuals, catalogues and contracts, the documents past a few pages that readers move around in. The invoice, the library's driving document, uses none of it, and doesn't change.

**The maintainer's calls, 2026-12-07:**
- 0.8.0 starts while 0.7.0's release waits. 0.7.0's work is merged on `develop`, and whether it ships alone, from `2abf9af`, or with 0.8.0, is decided later.
- **The contents page comes ready-made,** on top of public building blocks (approach B below). A heading is marked once, and makes both its bookmark and its contents entry.
- **The design below** was played back to the maintainer before it was written, and approved: the names in NV-01's example, links on containers and spans, the bookmarks panel, the contents' defaults, and numbering per page set. What was settled after that is marked as the author's call.

**The gate** of 0.8.0 is RG-02: a navigation sampler, in PDF/A-2b, whose links, destinations, bookmarks, contents and page labels are read back from the file and checked, and whose renders are approved.

## Goals, non-goals, anti-goals

**Goals**

1. Any container, and any span, can open a web address or jump to a named place. The jump lands on the place, not just its page.
2. A heading, marked once, makes a bookmark, nested by level, and an entry in any contents page. The viewer opens with its bookmarks panel showing.
3. A contents page lists the headings with dot leaders and page numbers that are right, however its own length moves the pages after it.
4. A page set can restart the page numbers, in another format. The numbers printed on the page and the labels in the viewer's page box agree.
5. A document that uses none of this is written as in 0.7.0, byte for byte, with the same passes.
6. A PDF/A-2b or PDF/A-3b document with links and bookmarks passes veraPDF.

**Non-goals for this spec**

- **Automatic heading numbers,** such as `1.2 Scope`. A caller writes them into the title.
- **Automatic link styling,** such as blue and underlined. A caller styles a link's text as any text.
- **Dot leaders or tab stops in ordinary text.** The leaders are the contents page's own.
- **Lists of anything but headings,** such as a list of figures or tables.
- **Other link targets:** a page by its number, a place in another PDF (`GoToR`), or a file on disk. Never JavaScript or launch actions.
- **Accessibility:** a link's alternate text (`/Contents`), `Link` structure elements, and a heading's role in the structure tree. They come with tagged PDF in P5. The heading mark is where that role will come from, with no change to the API.
- **Bookmark styling:** colours, bold or italic titles, and bookmarks that start closed.
- **Numbering that restarts inside a page set.** A new page set starts a new page, which is where numbering restarts.

**Anti-goals.** This work fails, even if every test passes, if:

- a document that uses none of the new names differs from 0.7.0's by a byte, or runs a layout pass it didn't run before;
- a contents entry, or a `PageNumberOf` span, shows a number other than that of the page its heading or section is drawn on;
- a link's area misses part of its text, or covers text that isn't part of the link;
- an internal link, a bookmark or a contents entry jumps to the wrong page, or to the wrong place on it;
- the number printed on a page and the label in the viewer's page box differ;
- a PDF/A file with links or bookmarks fails veraPDF;
- the same document and settings give different bytes in deterministic mode, on any platform;
- a public name copies one that is distinctive to another library.

## Constraints

- **Every earlier constraint holds:**
  - no runtime dependencies, no native code;
  - trimming- and AOT-safe;
  - `net10.0` only;
  - one type per file, and tests first;
  - only the fluent API public, with XML docs on every public member;
  - clean-room.
- **The writer streams** (D-06). Each page is written when it ends, with its annotations. Named destinations, bookmarks and page labels go into the catalog when the document closes.
- **The passes extend L-04 and CO-04,** and keep their rules: the layout passes draw on the null canvas, write nothing, and stop when one ends with what it was given.
- **The benchmarks** (BM-01) use none of the new names, so their documents and the allocation guard's ceilings don't change.

## Approaches considered

**How a contents page is made.** The maintainer chose B.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| A. Building blocks only: a named place, its page number in text, a link to it | The least to build, and any look. Every caller writes their own contents page, about ten lines | Rejected |
| **B. The building blocks, and a ready-made contents page built from headings** | One mark per heading makes its bookmark and its entry. More to build, the dot leaders above all, and the default look is the library's | **Chosen** |

**Where page numbering restarts.** Played back to the maintainer, and approved.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. At a page set,** with `PageBuilder.PageNumbers` | A page set already starts a new page, and front matter, body and appendix are page sets. PDF's page labels apply to ranges of whole pages, so the viewer's page box can agree | **Chosen** |
| B. At a named section anywhere in the content | A section can start halfway down a page, so its "page 1" shares a page with the section before, and no page label can show it | Rejected |

**How an internal link points at its place.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. By name: each section's name is a named destination,** resolved when the document closes | A link to a later page needs nothing of that page when its own page is written, so a link alone runs no layout pass. A URL can open the file at the place | **Chosen** |
| B. By an explicit destination, the target page's object and position | A link to a later page needs that page's object before it exists, so every document with a link runs layout passes | For headings without a name only (LK-04) |

**A link's area on text.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. One rectangle for each line the span covers** | Covers the link's text and nothing else, across lines and pages | **Chosen** |
| B. One rectangle around the whole span | Simple, but a span over two lines covers the text before and after it on those lines | Rejected |

**A link to a name no section has.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. `LayoutException` when the render pass ends** | No pass is added. `Save(path)` and `ToBytes()` leave nothing behind, as with any error. `Save(Stream)` has written the pages by then, as with any error in the render pass | **Chosen** |
| B. A layout pass for every document with an internal link, to find it before anything is written | Costs every linked document a pass, for an error a caller sees on the first run | Rejected |

**Which web addresses a link may open.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. `http`, `https`, `mailto` and `tel`** | What documents link to. A scheme that runs code or opens a local file can't be put in by mistake, or by a value a caller didn't check. More can be allowed later without breaking anyone | **Chosen** |
| B. Any absolute URI | Lets `javascript:` and `file:` through, which some viewers act on | Rejected |

## Design

The decisions have ids, so plans and tests can refer to them. NV is the public names, LK links and sections, BK headings and bookmarks, TC the contents page, PN page numbering, and RG the release's gate.

### NV-01 Public names

| Concept | Name |
| --- | --- |
| A named place | `IContainer.Section(string name)`, returning the child's container |
| A link to a named place | `IContainer.Link(string name)`, and `TextSpanBuilder.Link(string name)` |
| A link to a web address | `IContainer.Hyperlink(string url)`, and `TextSpanBuilder.Hyperlink(string url)` |
| A heading | `IContainer.Heading(string title, int level = 1)`, returning the child's container |
| A section's page number in text | `TextBuilder.PageNumberOf(string name)`, returning a `TextSpanBuilder` |
| A contents page | `IContainer.TableOfContents()` and `IContainer.TableOfContents(Action<TableOfContentsBuilder> configure)` |
| Its settings | `TableOfContentsBuilder`: `Levels(int count)`; `Indent(double indent)` and `Indent(double indent, Unit unit)`; `Spacing(double spacing)` and `Spacing(double spacing, Unit unit)`; `Level(int level, Func<TextStyle, TextStyle> style)` |
| Restarting the page numbers | `PageBuilder.PageNumbers(NumberFormat format, int start = 1)` |
| The formats | `enum NumberFormat { Decimal, LowerRoman, UpperRoman, LowerLetters, UpperLetters }` |

```csharp
doc.Page(page =>                                    // i, ii, iii
{
    page.PageNumbers(NumberFormat.LowerRoman);
    page.Content().Column(col =>
    {
        col.Item().Heading("Contents").Text("Contents").FontSize(18);
        col.Item().TableOfContents(toc => toc.Level(1, style => style.Bold()));
    });
    page.Footer().AlignCenter().Text(t => t.PageNumber());
});
doc.Page(page =>                                    // 1, 2, 3, and on
{
    page.PageNumbers(NumberFormat.Decimal);
    page.Content().Column(col =>
    {
        col.Item().Section("terms").Heading("Payment terms").Text("Payment terms").FontSize(16);
        col.Item().Text(t =>
        {
            t.Span("See ");
            t.Span("the delivery terms").Link("delivery");
            t.Span(" on page ");
            t.PageNumberOf("delivery").Link("delivery");
            t.Span(", or ");
            t.Span("our website").Hyperlink("https://example.com/terms");
            t.Span(".");
        });
        col.Item().Hyperlink("https://example.com").Image(logo);
        col.Item().PageBreak();
        col.Item().Section("delivery").Heading("Delivery", level: 2).Text("Delivery").FontSize(14);
    });
    page.Footer().AlignCenter().Text(t => { t.Span("Page "); t.PageNumber(); t.Span(" of "); t.PageCount(); });
});
```

`Section`, `Heading`, `Link` and `Hyperlink` add no name to element paths (L-05), as `Tally` adds none. They chain in either order: `Section("terms").Heading("Payment terms")` and `Heading("Payment terms").Section("terms")` mark the same place. The contents page's path is `TableOfContents`, and an entry's `Entry 3`.

### LK-01 Sections

- **A section is a named place:** the top of its child's first drawn part, on the page where that part is drawn. A child that splits across pages is found at its start.
- **A name** is 1 to 127 characters, each an ASCII letter, a digit, `-`, `_` or `.`, so it needs no escaping in a URL. Names compare ordinally. Any other name throws `ArgumentException` at the call.
- **One name, one section.** A second `Section` call with a name already used throws `ArgumentException`, at the call, when the tree is built. A page component's content is built while the document is laid out (CO-03), so a name used there and elsewhere throws `LayoutException`, in the first pass that composes it.
- **A place drawn again is the same section.** A header, a footer, a table's repeated header or footer rows, a layer other than the main one, and a page component composed again on later pages, draw the same section again. The name points at its first drawing.
- **A section that is never drawn,** because a page condition hides its child on every page it is asked on, has no place. A link or a `PageNumberOf` to it is an error (LK-03).

### LK-02 Links

**On a container:**
- The area its child draws on each page is clickable: one rectangle for each page the child draws on, from the child's top-left corner to its bottom-right one on that page.
- A link in a repeated place, such as a footer, is on every page the place is drawn on.

**On a span:**
- Each line the span has text on gets a rectangle: from the left edge of the span's first glyph on the line to the right edge of its last, and from the line's top to its bottom. Spaces inside the span, stretched or not, are covered. A space where the line breaks isn't drawn, and isn't covered.
- A span that runs onto the next page gets its rectangles there too.
- `Link` and `Hyperlink` work on any span: text, `PageNumber`, `PageCount` and `PageNumberOf`. A later call replaces an earlier one on the same span.

**Both:**
- **A link has no border, and doesn't change how anything draws.** Its look is the caller's: a colour and an underline are ordinary span styles.
- **A web address** must be an absolute URI with the scheme `http`, `https`, `mailto` or `tel`. Anything else throws `ArgumentException` at the call.
- **The address is written in ASCII,** as a PDF link's address must be: .NET's `Uri.AbsoluteUri`, which percent-encodes the path, query, fragment and a `mailto` address's user part, with the host replaced by `Uri.IdnHost`, its Punycode form. So `https://bücher.example/straße` is written `https://xn--bcher-kva.example/stra%C3%9Fe`. `AbsoluteUri` alone keeps a non-ASCII host as it is. *The author's call, after the builder check.*
- **Nested links,** such as a span link in a linked container, are both written, the inner one after the outer. Where they overlap, which one a viewer follows is the viewer's. The viewer check records it.
- **An empty area isn't written.** An area of no width or no height, such as an empty span's, gets no annotation.

### LK-03 Names that don't resolve

- **A `Link` or a `PageNumberOf` to a name no drawn section has** throws `LayoutException`, naming the name and the element path of the first element that uses it.
- **When:** in a document that runs layout passes, for any reason (L-04, CO-04, TC-02), after the passes settle, before anything is written. In one that doesn't, when the render pass ends, before the catalog is written. `Save(path)` and `ToBytes()` leave nothing then; `Save(Stream)` has written the pages, as with any error in the render pass (L-04).

### LK-04 How the PDF carries them

- **A link** is a link annotation: `/Subtype /Link`, its rectangle in the page's space, `/Border [0 0 0]`, and `/F 4`, the print flag, which PDF/A needs and no viewer minds. Each annotation is an object of its own, named in its page's `/Annots`, in the order the links are drawn.
  - A web address: a `URI` action.
  - A section: `/Dest`, the section's name, a named destination.
  - A heading without a section, from a contents entry: an explicit destination. How a later page is referenced before it is written is the builder's: a document with a contents page runs layout passes, so its page count is known before the render pass.
- **A destination** is `/XYZ`, with the place's top, and `null` for the left edge and the zoom, so the viewer scrolls the place to the top of its window and keeps its zoom.
- **Named destinations:** each drawn section's name, in the name tree `/Dests` of the catalog's `/Names`, beside `/EmbeddedFiles` when the document has attachments (E-05). The keys are sorted, as a name tree needs. A viewer that opens a named destination from a URL, such as `report.pdf#nameddest=terms`, opens the file at the place. The viewer check records which do.
- **PDF/A** (E-04): the annotations carry the print flag, no appearance stream, which link annotations don't need, and only `URI` actions or destinations.

### BK-01 Headings

- **`Heading(title, level)`** marks its child's place, as a section does (LK-01), with a title and a level from 1 to 6. At the call, a level outside that range throws `ArgumentOutOfRangeException`, and a title that is empty or only white space `ArgumentException`.
- **The title** is the text of its bookmark and its contents entries. A line break in it becomes a space. It is the caller's to make it match the visible text, or shorten it.
- **A heading drawn again,** in the places LK-01 lists, counts once, where it is first drawn. One never drawn has no bookmark and no entry.
- **The order of headings** is the order they are first drawn in: page by page, and on a page, in the order the elements draw.
- **Chained with `Section`,** a heading's place is the section's, and its bookmark and its entries point at the section's named destination.

### BK-02 Bookmarks

- **Every heading makes a bookmark.** A heading nests under the nearest heading before it of a lower level. One with none, whatever its level, is at the top. So levels 1, 3, 2 nest the 3 and the 2 under the 1, side by side.
- **Every bookmark is open,** showing its children.
- **When a document has a bookmark,** the catalog's `/PageMode` is `/UseOutlines`, so the viewer opens with its bookmarks panel showing. A document with none gets no `/Outlines` and no `/PageMode`.
- **The outline** is the catalog's `/Outlines`, with `/First`, `/Last` and `/Count`, and each item's `/Title`, `/Parent`, `/Prev`, `/Next` and `/Dest` (LK-04), written when the document closes.

### TC-01 The contents page

- **What it lists:** every heading of the document down to its depth, in the order of BK-01, including headings drawn before it. The depth is 3 by default; `Levels(count)` sets it, from 1 to 6. Headings deeper than its depth make bookmarks, but no entry.
- **An entry:**
  - the title in the entry's style, indented by the indent times its level less one;
  - a dot leader after the title's last line, then the page number of the heading's page, flush with the right edge;
  - a title too long for its line wraps, within the width less the page number and the leader's least length, and the leader and the number follow its last line.
- **The leader** is full stops in the entry's style, set at a fixed pitch measured from the right edge, so the dots of entries in the same style line up. At least one pitch of space stands before the first dot and after the last.
- **The page number** is the heading's page's, as its numbering shows it (PN-02): `iii` in front matter, `12` in the body.
- **Each entry is a link** to its heading (LK-04), over its whole area.
- **Style:** the text style in effect where the contents stands (L-08), with each level's `Level(level, style)` on top. An entry is ordinary text: it is kerned and ligated, falls back, and raises diagnostics, as any text does.
- **Defaults:** an indent of 12 pt per level, and no spacing between entries. `Spacing` sets the space between entries.
- **Arguments:** a count or a level outside 1 to 6, or an indent or a spacing that is negative or not finite, throws `ArgumentOutOfRangeException` at the call.
- **Across pages:** an entry is never split. The contents splits between entries, so a long one runs onto the next page.
- **No headings:** the contents takes no space and draws nothing.
- **More than one contents element** is allowed, and each lists the same headings, within its own depth.

### TC-02 The passes

- **When passes run:** a document with a contents element or a `PageNumberOf` span runs layout passes, as a `PageCount` span does (L-04, CO-04). A section, a heading, a link or a bookmark alone runs none.
- **What each pass is given:** the first layout pass gives nothing: a contents element lists no entry, and a `PageNumberOf` span shows the number of the page it is drawn on. Each later pass gives what the pass before ended with: each section's page, and each heading's title, level and page.
- **When they settle:** when a pass ends with the values it was given: CO-04's, and every section's and heading's page, and the headings themselves. For a contents page, the first pass finds the headings and the second lists them. That settles in two passes when the list moves no page, and takes a third when it does.
- **When they don't:** after four layout passes that don't settle, the run throws `LayoutException`, as CO-04's does. Its message names the section or heading whose page kept changing, and the pages each pass ended it on, when that is what changed.

### PN-01 Numbering

- **`page.PageNumbers(format, start)`** restarts the numbering at the page set's first page: it is numbered `start`, in `format`. `start` must be 1 or more; otherwise `ArgumentOutOfRangeException`.
- **A page set that doesn't call it** continues the numbering of the set before it, in its format. A first set that doesn't is numbered from 1, in `Decimal`, as now.
- **A run** is the pages from a set that restarts the numbering up to the next one that does.
- **The formats:**
  - `Decimal`: 1, 2, 3, in ASCII digits with no grouping, as now (L-07);
  - `LowerRoman` and `UpperRoman`: i, ii, iii, iv, and I, II, III, IV, for 1 to 3,999. A page whose number in Roman would be past 3,999 throws `LayoutException`;
  - `LowerLetters` and `UpperLetters`: a to z, then aa to zz, then aaa, as PDF's page labels count, and the same in capitals. *2026-12-08: PN-04 ends them at 3,999.*

### PN-02 What a page number shows

- **`PageNumber()`** shows the page's number in its run, in the run's format.
- **`PageCount()`** shows the number of the run's last page, in the run's format. With a run that starts at 1, that is the run's page count. A document that never restarts has one run, so both show what they show now.
- **`PageNumberOf(name)`** and the contents' numbers show the number of the page the section or heading is on, in that page's run's format.
- **`PageInfo.Number` and `PageInfo.Count`** are the same numbers, as integers: a page component formats them itself, or uses the spans. `IsFirst` and `IsLast` stay the page set's (CO-04).
- **Diagnostics and element paths** keep the page's position in the document, counted from 1: `Diagnostic.PageNumber`, and the `Page 3` of a path (L-05), are where a reader of the file finds the page, whatever its label.

### PN-03 Page labels

- **When a page set calls `PageNumbers`,** the catalog gets `/PageLabels`: a number tree with one range for each run, from its first page, with its style, `/D`, `/r`, `/R`, `/a` or `/A`, and `/St` when the start isn't 1. The first range starts at the document's first page; a first set that doesn't restart has a `/D` range of its own.
- **A document whose sets never call it** gets no `/PageLabels`, so its bytes don't change.
- A viewer shows the label in its page box, and goes to a label typed there. A URL's `#page=3` still counts pages from the first.

### PN-04 The letters' limit

Added 2026-12-08, after P3.9's review. It replaces PN-01's letters, which had no limit.

- **Letters end at 3,999,** as Roman numerals do. `LowerLetters` and `UpperLetters` count as PN-01 says, up to 3,999, which is u written 154 times. A page whose number in letters would be past 3,999 throws `LayoutException`, naming the page.
- **Why:** a label in letters gains a letter every 26 numbers. Without a limit, a start near `int.MaxValue` made labels of 82 million letters: generating took 139 s and 85.6 GB before the footer failed to fit one. One limit for both formats that aren't decimal keeps the rule simple.

### RG-01 What doesn't change

- **A document that uses none of `Section`, `Heading`, `Link`, `Hyperlink`, `TableOfContents`, `PageNumberOf` and `PageNumbers`** is written as in 0.7.0, byte for byte, and runs the passes it runs in 0.7.0.
- **The gate files** use none of them, so they keep the hashes 0.7.0's gate recorded, and their approved renders. Each work item's log records the comparison.
- **The benchmarks:** the scenarios don't change, and the allocation guard keeps its ceilings.

### RG-02 The 0.8.0 gate

**A navigation sampler,** in PDF/A-2b, covers:
- **Front matter** numbered `i`, `ii`: a title page, and a contents page under a `Contents` heading, long enough to run onto a second page, with three levels of entries, a title that wraps, and a level-1 style of its own. A level-4 heading in the body makes a bookmark and no entry.
- **The body,** numbered from 1:
  - headings on three levels, one of them chained with a section;
  - span links to sections, before and after them in the document, one across a line break and one across a page break;
  - `PageNumberOf` spans, forward and back, one of them a link;
  - a linked image and a linked table cell;
  - web links with `https` and `mailto`, one with a non-ASCII host or path;
  - a footer with `Page n of N`.
- **An appendix** numbered `A`, `B`, continuing into a second set without a restart.

It passes when:
- qpdf and veraPDF pass it;
- read back from the file:
  - each link's rectangles cover its words, as pdftotext places them, and no other words;
  - each internal link, bookmark and contents entry leads to the page of its target, at the target's top within 1 pt;
  - each web link's address is its source's, in LK-02's ASCII form;
  - the outline's titles, nesting and order are the headings';
  - the page labels are `i`, `ii`, `1`, … and `A`, `B`, and each page's footer shows its label;
- each contents entry's number is its heading's page's label;
- the only diagnostics are those it sets out to raise;
- its renders match the approved ones.

**Also:**
- every other gate document keeps its hash and renders (RG-01);
- the error cases of LK-01, LK-03, PN-01 and PN-04 have tests;
- the viewer check gains the navigation sampler: its links, the bookmarks panel, the page box's labels and a `#nameddest=` URL, in Acrobat, Chrome and Firefox, and which link a viewer follows where two overlap.

### RG-03 Documentation and delivery

This spec, the release index and the design document's amendments ship in one docs pull request. The amendments (draft v0.15):
- **Public API design:** the navigation names of NV-01, and `PageInfo`'s number and count within the page's numbering (PN-02).
- **Layout engine:** the element catalog's row for sections and links becomes NV-01's names, with headings and the contents page; the generation passes say which features run them, and that a link runs none (TC-02, LK-04).
- **Performance:** the same list of features that run the layout pass.
- **Document features and conformance:** how the PDF carries links, named destinations, bookmarks, the contents page and page labels (LK-04, BK-02, PN-03).

PN-01 amends L-04's "page numbers run through the whole document", and CO-04's `Number` and `Count`: they count within the page's run, which is the whole document unless a page set restarts the numbering.

When 0.8.0 is released, the README's status names links, bookmarks, the contents page and page numbering.

## Work items

They run in order. Each later item builds on the one before, and the renders are approved once, in the gate.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P3.6** Links and sections | NV-01's `Section`, `Link` and `Hyperlink`; LK-01 to LK-04 | Each link's rectangles on containers and spans, across lines and pages; named destinations beside attachments; the URI rules; the name rules; duplicates and missing names; PDF/A with links passes veraPDF | The suite passes, and every gate file keeps its hash |
| **P3.7** Headings and bookmarks | NV-01's `Heading`; BK-01, BK-02 | Nesting from levels; order; repeats counted once; `/PageMode`; a heading chained with a section; no outline without headings | The suite passes, and every gate file keeps its hash |
| **P3.8** The contents page | NV-01's `TableOfContents` and `PageNumberOf`; TC-01, TC-02 | Entries, indents, leaders and wrapping; links on entries; the passes settling as the contents grows; the cap and its message; `PageNumberOf` forward and back | The suite passes, and every gate file keeps its hash |
| **P3.9** Page numbering and labels | NV-01's `PageNumbers` and `NumberFormat`; PN-01 to PN-03; the contents' and `PageNumberOf`'s numbers in their page's format | Each format, its edges and its limit; runs across sets; `PageCount` per run; `PageInfo`; the page labels; paths and diagnostics unchanged | The suite passes, and every gate file keeps its hash |
| **P3.10** 0.8.0 gate | RG-01, RG-02 | The navigation sampler and its renders | All of RG-02 passes in CI |

## Risks

- **Passes that don't settle.** A contents page whose length changes the pages it lists, back and forth, hits the cap, and the error names the heading. The sampler's contents runs onto a second page, so the gate exercises a contents page moving the pages after it.
- **Viewers differ** on link areas that overlap, on opening a named destination from a URL, and on `/PageMode`. The viewer check records what each does. None of it changes the file's validity.
- **The cost of a contents page:** at least three layout passes. The benchmarks don't use one, and no target covers it.
- **A heading's title can drift from its visible text,** since a caller writes both. That is what lets a bookmark be shorter than its heading.
- **Transformations come in 0.10.0.** A link inside rotated or scaled content will need its area transformed then. This spec's areas are upright rectangles.

## Left to the builder

- Internal type and member names, and how areas, places and headings are recorded while drawing.
- How a destination on a later page is referenced before that page is written (LK-04).
- The leader's pitch and gaps, within TC-01, pinned in the plan.
- The navigation sampler's content, within RG-02, and the tool that reads links, destinations, the outline and the labels back from the file.
- The exact wording of messages, which plans pin in tests.
