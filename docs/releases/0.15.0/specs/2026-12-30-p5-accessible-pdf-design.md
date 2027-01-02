# P5 accessible PDF: design

**Status:** approved, 2026-12-30. Release 0.15.0. The first spec for phase P5 of the [design document](../../../design/Maviray.Pdf-Design-Document.md), which this spec amends to draft v0.23. It builds on:
- the [P0 foundations spec](../../0.1.0/specs/2026-11-19-p0-foundations-design.md), for the writer, its memory and its number formats (D-05, D-06, D-08);
- the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), for the element protocol, the page loop, the diagnostics, the metadata and the public API listing (L-03, L-04, L-10, L-12 to L-16);
- the [P2 e-invoices spec](../../0.2.0/specs/2026-11-30-p2-e-invoices-design.md), for PDF/A, the XMP metadata and what a conformance refuses (E-02 to E-06, E-08);
- the [P2 tables and keep-together spec](../../0.3.0/specs/2026-12-02-p2-tables-design.md), for the table's grid and its repeated rows (TB-01 to TB-06);
- the [P2 images spec](../../0.4.0/specs/2026-12-03-p2-images-design.md), for how a PNG is written, which IM-13 changes (IM-06);
- the [P3 links, bookmarks, contents and page numbering spec](../../0.8.0/specs/2026-12-07-p3-navigation-design.md), for links, headings and the contents page (LK-01 to LK-04, BK-01, BK-02, TC-01);
- the [P3 hyphenation, paragraphs and spans spec](../../0.9.0/specs/2026-12-08-p3-hyphenation-paragraphs-spans-design.md), for a span's language, soft hyphens and inline elements (HY-01, IE-01);
- the [P4 object streams, colour profiles and CMYK spec](../../0.12.0/specs/2026-12-21-p4-object-streams-colour-design.md), for object streams (OS-01, OS-02).

## Intent

A PDF from this library is a picture of a document. A screen reader finds letters in it, but not which of them are a heading, which belong to a table and under which column, or what a picture shows. This spec lets a caller switch that on. The file then carries tags that say what each part is and in which order to read it, and it conforms to PDF/UA-1 (ISO 14289-1:2014), the standard for accessible PDF.

**Who it serves:**
- people who read an invoice, a letter or a report with a screen reader;
- companies that send documents to consumers. The European Accessibility Act asks for accessible documents. It doesn't name PDF/UA, but PDF/UA is a common way to get there;
- senders of e-invoices: Factur-X 1.09.2 recommends level 3a of PDF/A, for blind and visually impaired readers. The library writes level 3b.

No customer has asked for it yet. The maintainer took it as P5's first release on the author's recommendation, because every later feature adds more that needs tags.

**The driving document** is the invoice again, made accessible, with letters and reports beside it. It is read with a screen reader on Windows.

**The maintainer's calls, 2026-12-30:**
- **0.15.0** is accessible PDF, with the fix for the dark line around transparent PNGs ([#264](https://github.com/Maviray/pdf/issues/264)), always on.
- **The library works out what it can, and asks the caller for the rest** ("lets go with a"). It is a setting for each document. What is missing is refused.
- **The behaviour below** was played back and approved ("yes"): page headers and footers read once; a table over several pages read as one table, without its repeated headings, its subtotals and the page numbers; decoration skipped; `Description`, `Decoration`, `RowHeader` and a list element; PDF/A-3a for e-invoices; what saving refuses, and what only raises a diagnostic; PDF/UA-1 and not PDF/UA-2; and a listening test by the maintainer.

What was settled after that is marked as the author's call.

**The gate:** RG-02, an accessible sampler and an accessible invoice that pass veraPDF as PDF/UA-1, whose tags read back as they should, that look as they do without tags, and that the maintainer has listened to.

## Where the library stands

Measured on 2026-12-30 with veraPDF 1.28.2 on the PDFs that 0.14.0's CI run wrote:
- **The invoice breaks four of PDF/UA-1's rules,** all for want of tags: no content is marked, and there is no structure tree, no `MarkInfo` and no PDF/UA identification.
- **1,884 test PDFs** break only rules about tags, titles, languages and links. No font or character that the library writes breaks a rule. The exceptions are files that tests damage on purpose, and hello world's font, which isn't embedded and which the public API can't ask for.
- **The design document is ahead of the code.** It says that elements keep a semantic role since P1. Headings, links, table headers and the document's language are there, but no element has a role, and the canvas can't mark content.

## Goals, non-goals, anti-goals

**Goals**

1. One setting makes a document accessible. Its text, tables, links, lists, headings and contents page need no other change.
2. A file that says it is PDF/UA-1 passes every check of the standard that a program can make. Otherwise saving fails, and says what is missing and where.
3. A screen reader reads everything that a sighted reader learns from the page, once, in the order of the document's code.
4. An accessible file looks as it does without the setting, pixel for pixel.
5. An accessible document can also be PDF/A-2a or PDF/A-3a, and an accessible e-invoice is.
6. A document without the setting is written as in 0.14.0, byte for byte, unless it holds a PNG with hidden colours (IM-13).
7. Memory stays bounded by the page: the tags of finished pages are written, not kept.

**Non-goals for this spec**

- **PDF/UA-2.** It needs PDF 2.0, which PDF/A-3, and so an e-invoice, can't use.
- **Tags by hand,** such as a call that sets any tag on any container.
- **Forms, footnotes, formulas and abbreviations,** which the library doesn't have as such.
- **Tables whose cells need a list of their headers.** A header cell heads its column or its row, as `Scope` says.
- **A table used for layout.** It is read as a table. `Row` and `Column` are for layout.
- **Colour contrast,** and meaning that is given only by a colour or by a line through the text. A person has to judge those.
- **Reading or repairing** PDFs that other programs made.

**Anti-goals.** This work fails, even if every test passes, if:

- a file says it is accessible and isn't, by a rule that a program can check;
- a screen reader's user misses something that a sighted reader sees, and the caller wasn't told, other than what repeats, page numbers and sums carried over (TG-02, TG-05);
- things are read in another order than the document's code has them, or twice, or words run together;
- a document without the setting changes, but for IM-13;
- the look of a page changes with the setting;
- the caller has to tag a table, a paragraph or a link by hand;
- a public name copies one that is distinctive to another library.

## Constraints

- **Every earlier constraint holds:** no runtime dependencies and no native code (NFR-01); trimming- and AOT-safe (NFR-02); `net10.0` only; one type per file, and tests first; only the fluent API and the registries public, with XML docs on every public member; clean-room.
- **The specifications** are ISO 14289-1:2014, the tags of ISO 32000-1:2008 (14.6 to 14.9), and the Matterhorn Protocol 1.1, which lists 136 ways to fail, 47 of which need a person to judge.
- **The element protocol doesn't change** (L-03). Tags are recorded as elements are drawn, in the render pass only, as link annotations and bookmarks are.
- **Memory** (NFR-05): of the tags, the document holds only the elements that are still open and a reference for each finished child of those.
- **Deterministic mode** covers the tags: the same document gives the same bytes on every platform.

## Approaches considered

**Who says what a thing is.** The maintainer chose A, the author's recommendation.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. The library works out what it can, and the caller adds what only they know.** On for each document, and what is missing is refused | An existing document needs a few added calls. A file that says it is accessible has passed every rule that a program can check | **Chosen** |
| B. The caller tags every row, cell and paragraph | Full control over odd layouts, but much code for every document, and easy to forget one | Rejected |
| C. Every PDF is tagged as well as it can be, and nothing is refused | Old documents improve by themselves, but no file can promise anything, every file grows, and every approved file changes | Rejected |

**What to do with a page header or footer.** The maintainer approved A as it was played back.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Read once, and skipped where it repeats** | The invoice's number, its seller and its bank details are read. Most of it is a real header only from the second page on | **Chosen** |
| B. Skipped on every page, as many writers do | Simple, but whoever listens to the invoice never hears whose it is | Rejected |
| C. Read on every page | Nothing is missed, but a table over ten pages is interrupted ten times | Rejected |

**The size of the tags.** *The author's call.* Measured on the ten-page invoice of 385 items, 57 KB without tags, by adding a table's tags to it:

| Approach | Size | Outcome |
| --- | --- | --- |
| **A. Object streams on, and a cell that holds one text holds it directly** | About 109 KB | **Chosen** |
| B. Object streams on, and a paragraph's tag in every cell | About 143 KB | Rejected |
| C. Object streams off, with A's cells | About 417 KB | Rejected as the default. A caller can still ask for it |

**Where the tags come from.** *The author's call.*

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Each element tells the canvas what it is as it is drawn,** as headings and links do | One walk, and the tags follow paging, columns, page components and `ShowWhen` by themselves | **Chosen** |
| B. A tree of meaning is built from the document's code first, and matched with what is drawn | The tree could be checked before anything is written, but content that a page component composes, or `ShowWhen` hides, is known only when it is drawn | Rejected |

## Decisions

### UA-01 The setting

```csharp
document.Settings(settings => settings.Accessible());
document.Metadata(metadata => metadata.Title("Invoice 2026-0042").Language("en-GB"));
```

- **`SettingsBuilder Accessible(bool value = true)`,** off unless set.
- **The file** carries the tags of TG-01 to TG-07, `/MarkInfo` with `/Marked true`, the PDF/UA identification (part 1) in its XMP metadata, `/Tabs /S` on each page with a link, and `/Contents` on each link.
- **With a PDF/A conformance,** the file is written at level A instead of B: `PdfA2b` gives PDF/A-2a, and `PdfA3b` or an e-invoice gives PDF/A-3a. A file of level A meets level B too. The XMP then also holds the extension schema that PDF/A asks for. *The author's call: `PdfConformance` gains no values for level A, so there is one way to ask for it.*
- **Object streams** are on in an accessible document, unless `ObjectStreams(false)` is called, before or after. *The author's call: the maintainer kept them off for other documents so that old readers open every file and no file's bytes change. An accessible document is a new choice, and without them its size is several times larger.*

### UA-02 What saving refuses

In an accessible document, and only there, saving fails for:

| What is wrong | Found | Exception |
| --- | --- | --- |
| No title, or no language, in the metadata | Before anything is written | `InvalidOperationException` |
| A picture or a drawing without `Description` or `Decoration` (AL-01), except in a page's background or foreground layer | On the page that draws it | `LayoutException` |
| A first heading that isn't level 1, or a heading more than one level deeper than the one before it (TG-04) | As soon as the heading before it is known, at the latest when its page set ends | `LayoutException` |
| A heading that holds a table, a list, a contents page or another heading (TG-04) | On the page that draws it | `LayoutException` |
| A link inside a `Decoration`, or in a page's background or foreground layer (TG-03) | On the page that draws it | `LayoutException` |
| A character that its font doesn't have, as in PDF/A | On the page that draws it | `LayoutException` |
| A character from Unicode's private use areas, such as an icon font's, outside a `Description` or a `Decoration` | On the page that draws it | `LayoutException` |

- **Each message** names the element by its path, and the page that draws it, and says which call puts it right.
- **An error from a page** can come after earlier pages were written, as PDF/A's do today.
- **With PDF/A,** a description longer than 32,767 bytes as a PDF string is refused too, as an attachment's is.
- *The author's call:* private use characters are refused, although PDF/UA-1 lets them pass. A screen reader has nothing to say for them, and PDF/A's level A refuses them.

### UA-03 What raises a diagnostic

These need a person's judgement, so the file is written. Both are raised only in an accessible document:
- **`TableWithoutHeader`:** a table of more than one column that has neither header rows nor a row header. Raised once for each table, on its first page.
- **`ContentNotRead`:** something that a sighted reader sees and a screen reader skips, though the caller may not mean it to. Raised once for each, on the first page that draws it:
  - a text, a picture or a drawing in a page's background or foreground layer, outside a `Decoration`, such as a letterhead with the sender's address;
  - a text in a page header, a page footer or a repeated layer that has a page number, and beside it a number or more than two words of its own, such as "Invoice 2026-0042, page 1 of 3" (TG-02). "Page 1 of 3" raises nothing.

### TG-01 The tags

The structure tree has one `Document` at its root. Below it, tags nest as the calls in the document's code nest, and containers that only place or decorate their content, such as `Column`, `Row`, `Padding`, `Border` or `KeepTogether`, add none.

| Content | Tags |
| --- | --- |
| `Text` | `P`. With `ParagraphSpacing` or `FirstLineIndent`, one for each of its paragraphs. A span in another language than what is around it is a `Span` with its `/Lang` |
| `Heading` | `H1` to `H6`, by its level (TG-04) |
| `Link`, `Hyperlink`, and spans with a link | `Link`, with the link's annotation (TG-03) |
| `Description` | `Figure`, with the description as `/Alt` and its box as `/BBox` (AL-01) |
| `Table` | `Table`, `THead`, `TBody`, `TFoot`, `TR`, `TH`, `TD` (TG-05) |
| `List` | `L`, `LI`, `Lbl`, `LBody` (LS-02) |
| `TableOfContents` | `TOC`, `TOCI`, `Reference`, `Link` (TG-06) |
| Lines, borders, backgrounds, shadows, the page's colour, underlines, strikethroughs, a contents page's dots, and `Decoration` | None. They are marked as artifacts, which readers skip |
| The page's background and foreground layers | None. They are artifacts (UA-03) |

- **The order** is the order in which the document's code gives the content: a row's items from left to right, columns one after the other, and `Layers` from the bottom up. Where the items of a row, or the cells of a table's row, go on over a page break, each is read whole before the next, although each page draws a part of all of them. Each page set follows the one before it: its page header, its content, its page footer (TG-02).
- **What goes on across pages** is one tag: a paragraph, a cell or a list item that a page break splits is read without a break.
- **A text of one paragraph that is all that a link, a table cell or a list item holds,** through containers that hold one child, is that tag's own content, without a `P`. In a heading, no text has a `P`, whatever it holds.
- **An inline element** in a text (IE-01) is tagged inside the paragraph, in its place. A text inside another text is a `Span`.
- **What draws nothing** has no tag, and neither does what `ShowWhen` hides. An empty table cell is the exception (TG-05).

### TG-02 Page headers, page footers and layers

- **Each block** in a page set's header or footer, which is a text, a picture, a list, a table or a contents page, is read where it is first drawn, and is an artifact on every later page of the set. So what only the first page's header shows is read, and so is what only the later ones show.
- **A page component** is the exception, since it is composed again for each page, and nothing tells what is new in it. It is read on the first page on which it draws anything to read. What it shows on later pages, such as a sum carried over, isn't read, and the XML docs of `IPageComponent` say so.
- **In the tree,** the header's tags come before all of the set's content, and the footer's after it, whichever page draws them first.
- **A text with a page number or a page count** is never read there. *The author's call:* so an invoice's number needs a text of its own, apart from "page 1 of 3". The XML docs of `Header` and `Footer` say so, and `ContentNotRead` tells the caller who missed it (UA-03).
- **In `Layers` over several pages,** every layer but the main one is drawn again on each page (CO-07). Its blocks follow the same rules, so a watermark is read once, in its place. *The author's call.*
- What repeats is an artifact of the type `Pagination`, in a header or footer with the subtype `Header` or `Footer`.

### TG-03 Links

- **A link** is a `Link` tag around what it covers, with a reference to its annotation. One that spans several lines or pages has several annotations and one tag.
- **`/Contents`,** which a reader can speak in place of the link, is the text that the link covers, with descriptions for pictures: for a span all of it, and for a container what it draws on the annotation's page. Where that is empty, it is the web address, or the section's name. After 1,000 characters it is cut at a word, with an ellipsis. *The author's call.*
- **Where a link repeats,** in a page header or footer, a layer, or a table's header or footer rows, each page keeps its annotation, so the link works with a mouse. The annotation joins the tag of the link to the same target in the same header, footer, layers or table, and the text isn't read again.
- **A link whose text is never read** gets a tag of its own, which holds only its annotations, so a reader says its `/Contents` once. Examples are a link beside a page number, and one in a footer row that the table's last page doesn't show. The tag comes right after the header's or footer's other tags, or right after the table or the layers. *The author's call.*
- *Checked by experiment: veraPDF accepts both as PDF/UA-1 and as PDF/A-3a.*
- **A link that nobody can reach by listening** is refused (UA-02): one inside a `Decoration` or in a page layer.

### TG-04 Headings

- **`Heading`** keeps what it does today, the bookmark and the entry in the contents page, and is now a heading's tag as well. What is read is its visible content, not its title.
- **The levels** are checked in the order of the tree: the first heading of the document is level 1, and each later one is at most one level deeper than the one before it. Going back up by any number of levels is fine. In the tree, a heading can stand before others that were drawn earlier, when a page header first shows it on a later page or a row's items go on over a page break. So the check waits until the heading before it is known (UA-02).
- **A heading holds a line or two of text,** or a picture. BK-01 lets it hold a whole chapter, and so existing code may do that. In an accessible document that is refused where the chapter holds a table, a list, a contents page or a heading, since the reader would announce all of it as a heading. The message says to put `Heading` around the title only.
- **A heading that is drawn again** is tagged once, as it is one bookmark (BK-01).
- **Inside a `Description` or a `Decoration`,** a heading keeps its bookmark and has no tag.

### TG-05 Tables

- **A header row's cells** are `TH` with the scope `Column`. A cell made with `RowHeader` is `TH` with the scope `Row`, or `Both` in a header row. Every other cell is `TD`.
- **`IContainer RowHeader(int columnSpan = 1, int rowSpan = 1)`,** on `TableBuilder` and `TableSectionBuilder`, is `Cell` for a cell that names its row. It looks as `Cell` does, with and without the setting.
- **Header rows** are read as the table's first page draws them. On later pages they are artifacts, whatever they show there.
- **Footer rows** are read as the page draws them on which the table ends. On earlier pages they are artifacts. So a total is read once, after the last row, and the subtotals at the page breaks aren't read.
- **A header or footer row in which nothing was drawn to read,** such as the invoice's carry-over row on its first page, has no tag, unless a cell spans into it or out of it.
- **Every row is complete:** a place without a cell gets an empty `TD`, and the spans written are the ones the grid gave, not the ones asked for. *Checked by experiment: veraPDF refuses rows of different lengths.*

### TG-06 The contents page

- **Each entry** is a `TOCI` with a `Reference`, which holds the entry's `Link` over its title and its page number, with a space between them (TG-07). The dots are an artifact.
- **Deeper entries** are in a `TOC` inside the one above them.

### TG-07 How the tags are written

- **Marked content:** everything a page paints is inside a marked sequence, either one with an MCID, which belongs to a tag, or an artifact. Neither is ever inside the other. Neighbouring content of the same tag shares one sequence.
- **Structure elements** are written with the page on which they end, and the parent tree's entry for a page with that page. The tag of a link that can repeat ends with its page set, its layers or its table.
- **Spaces:** a reader puts together the texts that share a tag, so words run into one another where the library draws no space. An accessible document draws one:
  - at the end of a line, where the text has a space or a line feed there, as between the lines of an address;
  - between two texts or paragraphs that share a tag, such as a heading's number and its title in a row.

  It can't be seen, and it moves nothing. A word that is split keeps its soft hyphen (HY-01), which readers already join.
- **Replacement text:** private use characters inside a `Description` are marked with the description as `/ActualText`, and inside a `Decoration` with an empty one, as PDF/A's level A asks.

### AL-01 Description and Decoration

```csharp
row.Fixed(120).Description("Maviray logo").Image(logo);
column.Item().Decoration().Image(ornament);
text.Inline().Description("Telephone").Text("\uE001").FontFamily("Icons");
```

- **`IContainer Description(this IContainer container, string text)`:** what a reader says in place of the content. The content is one figure, whatever it holds: a picture, a canvas, or a chart built from rows and texts. Nothing inside it is read by itself, but links stay links.
- **`IContainer Decoration(this IContainer container)`:** the content means nothing, and readers skip it, texts included.
- **An empty description** is refused at the call, with an `ArgumentException` that names `Decoration`.
- **Of nested ones,** the outermost counts.
- **Without `Accessible()`** both do nothing: the file is the same without them. So a shared component can describe its pictures whether or not the document is accessible.
- **Neither** adds a name to element paths, or changes the layout.

### LS-01 The list element

```csharp
column.Item().List(list =>
{
    list.Numbered();
    list.Spacing(4);
    list.Item().Text("Open the invoice.");
    list.Item().Column(item =>
    {
        item.Item().Text("Check the address:");
        item.Item().List(inner => { inner.Item().Text("street"); inner.Item().Text("town"); });
    });
});
```

- **`void List(this IContainer container, Action<ListBuilder> compose)`,** in any document, accessible or not.
- **`ListBuilder`:**
  - `IContainer Item()`: the next item;
  - `Bullet(string marker)`: the marker of every item, a bullet (U+2022) unless set;
  - `Numbered(NumberFormat format = NumberFormat.Decimal, int start = 1)`: numbers or letters in place of the bullet, each with a full stop after it;
  - `Spacing(double)`: the space between items, 0 unless set;
  - `Indent(double)`: the distance from the list's left edge to its items. Unless set, it is the width of the widest marker and half the font size;
  - `MarkerStyle(Func<TextStyle, TextStyle>)`: the markers' style, on top of the style where the list stands.
- **Lengths** have the overload with a `Unit` that every length has.
- **Markers** are at the top of their items. Bullets are flush left, and numbers flush right against the gap, so their full stops line up. *The author's call.*
- **An item that takes no height,** such as an empty one or one that `ShowWhen` hides, has no marker and takes no spacing, as in a column. The next item gets its number. *The author's call.* Every other item is at least as high as its marker.
- **Across pages,** a list splits between its items, and inside an item as the item's content does. A marker is always on the page where its item starts, beside its first line.
- **A nested list** is a list inside an item. It indents by itself.
- **In paths** it is `List`, and its items `Item 1`, `Item 2`. An empty list takes no space.
- *Settled 2026-12-31, in [P5.2's plan](../plans/2026-12-31-issue-268-list-element.md):* an indent that the widest marker doesn't fit in counts as unset, so a list that grows neither fails nor prints its numbers over its items. An empty marker is refused at the call. A number past 3,999 in Roman numerals or letters is refused when the document is laid out, as a page's is (PN-01).

### LS-02 A list's tags

- **`L`** holds an `LI` for each item, with the marker as `Lbl` and the content as `LBody`.
- **`ListNumbering`** is `Disc` for the default bullet, `None` for another one, and the number format's own value otherwise.

### IM-13 The hidden colours of a PNG

It changes how IM-06 writes a PNG with transparency, in every document.

- **Each pixel that is fully transparent** takes the colour of the visible pixel nearest to it, before the image is written, as the formats of `Maviray.Pdf.Images` do since 0.14.0 (IF-03), by the same code: more than about 80 pixels from every visible one, any visible colour will do. Viewers that scale the colours apart from the mask then mix nothing foreign into the visible edge.
- **It covers** PNGs with an alpha channel and with `tRNS`, at every bit depth. A PNG with neither, without a fully transparent pixel, or without a visible one, is written as before.
- **No visible pixel changes.** A palette is written whole, as before, so a hidden colour can stay in it unused.
- **There is no setting for it,** by the maintainer's call.
- **The file can grow or shrink.** Colours that vary compress less well than one hidden colour did. A flat drawing with smooth edges and large hidden areas can take twice its bytes: one of 1,500 by 1,500 pixels took 59 KB in place of 30 KB. A photo's cut-out took 2 percent more, and the invoice, with its logo, shrank by 78 bytes.
- **Approved files change:** the downsampling sampler and its PDF/A-2b version, which [#264](https://github.com/Maviray/pdf/issues/264) names, and five more, which it doesn't: the invoice and the e-invoice, whose logo hides magenta, and the image, navigation and paragraph samplers. So do their copies with object streams. Each is compared with its approved render, and approved again where only the edges of transparent pictures differ. *Corrected 2026-12-31, during P5.1: the colour sampler was named here too, but its PNGs have no transparency, so it doesn't change.*

### RG-01 What doesn't change

- **A document without `Accessible()`** is written as in 0.14.0, byte for byte, but for IM-13, and runs the passes it ran.
- **Every other gate file** keeps its hash and its approved renders, with and without object streams.
- **The benchmarks:** the scenarios don't change, and the allocation guard keeps its ceilings.

### RG-02 The 0.15.0 gate

**Four files:**
- **an accessible sampler** in German with an English quotation, over several pages and two page sets, that holds every row of TG-01's table: headings; paragraphs that wrap, hyphenate and split between pages; an address with line feeds; a row whose items go on over a page break; links in the content, in the page header and over a picture; pictures, a canvas, a chart of rows and texts, and an icon character; a table over a page break, with row headers, spans, an empty place, and header and footer rows that change from page to page; lists, numbered and nested; a contents page; columns; page layers; `Layers` over a page break; and a page component in the page header;
- **its PDF/A-2a version;**
- **the invoice** of L-17, accessible;
- **the e-invoice** of E-10, accessible, as PDF/A-3a.

**They pass when:**
- veraPDF passes all four as PDF/UA-1, the second as PDF/A-2a, and the fourth as PDF/A-3a; qpdf passes all four; and Mustang passes the fourth;
- **their tags, read back** by poppler's `pdfinfo -struct-text`, are the ones that the plan writes out by hand from this spec, tag for tag and text for text;
- **each looks as the same document without the setting,** pixel for pixel, in poppler's and PDFium's renders;
- their text copies out as before, but for the spaces that TG-07 adds, and the icon character, which copies out as its description;
- each file's SHA-256 is the same on Windows and Linux;
- they raise no diagnostic;
- the log records each one's size and time beside those of the same document without the setting.

**Also:**
- each refusal of UA-02 and each diagnostic of UA-03 has a test for its message, its element and its page;
- every page of every existing gate document that UA-02 doesn't refuse is also written with `Accessible()`, a title and a language, and passes veraPDF as PDF/UA-1. The plan lists the ones that are refused, and why;
- a document of 2,000 pages shows that memory doesn't grow with the finished pages' tags beyond a reference for each;
- IM-13's PNGs are compared with their files, visible pixel for visible pixel, at every bit depth and kind of transparency.

**The listening test,** by the maintainer, joins the viewer check: the accessible sampler and the accessible invoice, in Acrobat Reader on Windows with the free screen reader NVDA. The checklist says what should be heard, and how to move by headings, tables, lists and links. The release waits for it.

### RG-03 Documentation and delivery

This spec, the release index and the design document's amendments ship in one docs pull request. The amendments (draft v0.23):
- **P5 in several releases,** accessible PDF first, by the maintainer's call. The author proposes AES-256 next, then SVG, right-to-left and complex scripts, colour fonts, and the previewer. The maintainer settles each when its release starts.
- **Output features:** what tagged PDF covers, and that PDF/A's level A comes with it. The paragraph that says the elements have kept their roles since P1 is corrected.
- **Elements:** `List`, `Description` and `Decoration`.
- **Public API design:** the setting, `RowHeader`, and the two diagnostics.
- **Testing and validation:** veraPDF's PDF/UA-1 profile, the tags read back, and the listening test.

The images spec's IM-06 gains a dated line that points to IM-13. Issue #264 gains a comment with the files that change. When 0.15.0 is released, the README shows how to make a document accessible.

## Work items

They run in order. P5.1 and P5.2 don't depend on the others.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P5.1** The dark line around transparent PNGs ([#264](https://github.com/Maviray/pdf/issues/264)) | IM-13 | Each bit depth and kind of transparency; a PNG without a visible pixel; downsampling; the PNGs that don't change | The suite passes, and the changed gate files are approved again |
| **P5.2** The list element | LS-01 | Markers and their alignment; formats and starts; nesting; splits between and inside items; hidden and empty items; an empty list; paths | The suite passes, and every gate file keeps its hash |
| **P5.3** Tags for text and pages | UA-01, UA-02 and UA-03 as far as they concern text; TG-01, TG-02 and TG-07; `Decoration`; PDF/A's level A | The tree of each kind of text; the order, also of a row's items over pages; splits; page headers and footers over several page sets; `Layers`; page components; spaces; the metadata; object streams | As above, and text documents pass veraPDF as PDF/UA-1. Until P5.5, `Accessible()` refuses the elements that have no tags yet |
| **P5.4** Pictures, headings, links and contents | `Description`; TG-03, TG-04, TG-06 | Figures and what they hold; levels; what a heading refuses; links over lines, pages and pictures, where they repeat, and where their text isn't read; nested entries | As above |
| **P5.5** Tables and lists | TG-05, `RowHeader`, LS-02 | Scopes; spans; empty places; repeated and changing rows; split rows; nested tables; nested lists | As above, and nothing is refused any more for want of tags |
| **P5.6** The 0.15.0 gate | RG-01, RG-02; the listening test's checklist | The four files, their tags and their renders | All of RG-02 passes in CI |

## Risks

- **Screen readers differ.** The standard says how a file is built, not how a program reads it. What NVDA makes of a repeated link, or of a header's tags on a later page, is known only after the listening test. If something reads badly, the fix may change a decision here.
- **Reading a page header once.** A strict auditor can say that a page header is always an artifact (Matterhorn 18-001, which a person judges). This spec takes the first one as content, because it is where the invoice says what it is.
- **Strictness.** An existing document may be refused several times over before every picture is described, since saving stops at the first one. If that annoys, listing them all is a later addition.
- **Size and time.** A table's tags are most of an accessible file. The gate records both. If the accessible invoice takes more than one and a half times as long as the plain one, the maintainer hears of it before the release.
- **A passed check isn't a readable document.** A description can be wrong, and an order can be odd. The XML docs and the README say what the library can't judge.

## Left to the builder

- Internal type and member names, and how the canvas is told of tags.
- How structure elements are numbered and written before their parents are finished.
- How the first drawing of a block that repeats is told from the later ones, within TG-02, and how the tree keeps a place for what is drawn later and read earlier, within TG-01.
- The messages' exact wording, which plans pin in tests.
- The sampler's content, within RG-02.
- What happens to the space at a line's end in a font that has none, as long as no font is asked for a character it doesn't have.
