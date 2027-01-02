# P2 Composition: design

**Status:** approved, 2026-12-03, in [#94](https://github.com/Maviray/pdf/pull/94). Release 0.5.0. The fourth spec for phase P2 of the [design document](../../../design/Maviray.Pdf-Design-Document.md) (draft v0.10). It builds on the [P1 layout spec](../../0.1.0/specs/2026-11-23-p1-layout-design.md), the [P2 e-invoices spec](../../0.2.0/specs/2026-11-30-p2-e-invoices-design.md), the [P2 tables spec](../../0.3.0/specs/2026-12-02-p2-tables-design.md) and the [P2 images spec](../../0.4.0/specs/2026-12-03-p2-images-design.md).

## Intent

This spec makes content aware of the page it lands on:
- **components:** reusable blocks, and blocks composed again for every page they stand on (FR-14);
- **page conditions:** content shown only on the pages a condition picks, such as the first or the last (the rest of FR-13);
- **tallies:** amounts that content carries to its page, which a block on that page or a later one can print. A running subtotal is one;
- **layers:** content stacked over or under other content, such as a watermark or a background (FR-06's Layers).

A business document needs these as soon as it runs over several pages. A German invoice of ten pages ends each page with the subtotal so far, and starts the next with it, as "Übertrag". A letter has its full letterhead on page 1 only. A copy carries a "KOPIE" stamp. The tables spec left the running subtotal out because it needs content that changes from page to page.

These come before the vector canvas, justified text and font fallback because they are the last part of P2 that reaches into the paging loop. The others plug into the canvas and the text engine. The maintainer chose this scope on 2026-12-03.

**Gate:** the driving invoice carries its subtotal from page to page (CO-11):
- every page but the last ends its line items with the subtotal so far, and every page but the first starts them with the one carried over;
- each subtotal is the sum of the line items above it, on its page and the pages before;
- every check of L-17, E-10, TB-10 and IM-11 still holds;
- the hello-world, fonts and text gate files are byte for byte those of 0.4.0.

## Goals, non-goals, anti-goals

**Goals**

1. A reusable block is a class with one method, used like any other content.
2. A block that changes from page to page is composed again for each page, from what it is told about that page: its number, the page count, whether it is the first or last of its page set, and the tallies.
3. Any content can be limited to the pages a condition picks.
4. A running subtotal takes one call on each amount and one block that prints it. The library adds up what landed on each page.
5. A watermark or a background stacks with content, and pages with it.

**Non-goals for this spec**

- **Conditions on an element's own first appearance,** such as "only on the first page this table is on". Conditions are about the page.
- **A page component that splits across pages.** Its content is kept on one page (CO-03).
- **Layers for the whole page,** under or over the margins. Layers stack inside the space their container gives them. A page-wide watermark stands in the content slot.
- **Tallies of anything but `decimal` amounts,** such as counts of items or of lines.
- **Named sections, links and a table of contents.** They are P3's (FR-19), although they use the same passes.
- **The rest of P2:** the vector canvas, justified text and font fallback.

**Anti-goals.** This work fails, even if every test passes, if:

- content is lost, or drawn twice, because of a condition or a page component;
- a subtotal prints an amount other than the sum of the amounts on its pages;
- a layout that keeps changing with its own values loops forever, or fails without saying which value keeps changing;
- a document that uses none of this comes out different from 0.4.0 by a byte;
- a public name copies one that is distinctive to another library, such as `DynamicComponent`, `IDynamicComponent`, `ShowOnce`, `SkipOnce`, `ShowIf` or `PrimaryLayer` (L-02);
- the same document and settings give different bytes in deterministic mode, on any platform.

## Constraints

- Every earlier constraint holds: no runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first, only the fluent API public, XML docs on every public member, clean-room.
- **The element protocol is L-03's, unchanged.** Components, conditions, tallies and layers become elements like the others. The passes of L-04 settle more values (CO-04).
- **Memory** stays the tree, the fonts and the current page (NFR-05). A page component's content lives only while its page is laid out.
- **Each save runs the compose callback again,** possibly on several threads at once (L-11). So does each page component, in every pass.

## Approaches considered

**What 0.5.0 carries.** The maintainer chose A.

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Page-aware composition:** components, page conditions, tallies and layers | The last P2 work in the paging loop, and the riskiest. It gives the invoice its running subtotal | **Chosen,** by the maintainer |
| B. Justified text and font fallback | Smaller, and inside the text engine. The invoice gains nothing, because Noto Sans covers its scripts | Later in P2 |
| C. The vector canvas | Rounded corners, dashes, paths, opacity and clipping. Opacity needs graphics states that veraPDF must accept | Later in P2 |

**How a running subtotal is made.**

| Approach | Trade-off | Outcome |
| --- | --- | --- |
| **A. Tallies:** each amount is marked where it is laid out, and the library adds up what landed on each page | One call per amount. The paging loop knows what landed where, and the passes it already runs for the page count settle the sums | **Chosen** |
| B. A component that keeps state from page to page, and lays its own rows out | The caller measures rows and tracks what fits. That is the layout engine's job, done twice. It is also another library's design | Rejected |
| C. A text span that prints a sum, like `PageCount` | Can't hide the line on the first or last page, or format the amount in a block of its own. It may come later as a shorthand | Not now |

## Design

The decisions have ids, so plans and tests can refer to them.

### CO-01 Public names

| Concept | Name | |
| --- | --- | --- |
| A reusable block | `interface IComponent { void Compose(IContainer container); }` | |
| A block composed for each page | `interface IPageComponent { void Compose(IContainer container, PageInfo page); }` | *own*, for `IDynamicComponent` |
| Placing either | `.Component(IComponent component)` and `.Component(IPageComponent component)`, extension methods of `IContainer` that return nothing, as `Image` does | |
| What a page knows | `sealed class PageInfo`: `Number`, `Count`, `IsFirst`, `IsLast`, `Tally(string key)` and `TallyBefore(string key)` | *own* |
| A page condition | `.ShowWhen(Func<PageInfo, bool> condition)`, which returns the `IContainer` it wraps | *own*, for `ShowOnce`, `SkipOnce` and `ShowIf` |
| An amount for the page's tally | `.Tally(string key, decimal amount)`, which returns the `IContainer` it wraps | *own* |
| Layers | `.Layers(Action<LayersBuilder> layers)`; `LayersBuilder.Layer()` and `LayersBuilder.Main()`, each returning an `IContainer` | `Main` is *own*, for `PrimaryLayer` |

```csharp
page.Content().Column(column =>
{
    column.Item().ShowWhen(p => p.IsFirst).Component(new Letterhead());
    column.Item().Table(table =>
    {
        table.Columns(c => { c.Flex(); c.Fixed(80); });
        table.Header(h => h.Cell(columnSpan: 2).ShowWhen(p => !p.IsFirst).Component(new CarriedOver()));
        foreach (var line in invoice.Lines)
        {
            table.Cell().Text(line.Description);
            table.Cell().Tally("net", line.Amount).AlignRight().Text(line.Amount.ToString("C"));
        }

        table.Footer(f => f.Cell(columnSpan: 2).ShowWhen(p => !p.IsLast).Component(new Subtotal()));
    });
});

sealed class Subtotal : IPageComponent
{
    public void Compose(IContainer container, PageInfo page) =>
        container.AlignRight().Text($"Subtotal: {page.TallyBefore("net") + page.Tally("net"):C}");
}
```

**Checks at the call,** as L-02: a null argument throws `ArgumentNullException`, and an empty or blank tally key throws `ArgumentException`. A `Layers` callback that returns with no `Main()`, or with more than one, throws `ArgumentException`.

### CO-02 Components

A component is composed at the call, into the container it is placed in, as if the caller had written its content there. It may be placed many times, and an exception from `Compose` propagates unchanged. Its content's element path is the content's own: a component adds no name.

### CO-03 Page components

A page component is composed on every page it stands on, in every pass (CO-04), into a fresh container, with that page's `PageInfo`. What it composes is laid out like any content.
- **In a repeating place,** a header, a footer, a table's header and footer rows, or a layer other than the main one, it stands on every page that place is drawn on.
- **In the content flow,** it stands on the page the flow reaches it on. Its content is kept on that page: if it doesn't fit, it moves to the next page whole and is composed again there, and on an empty page it throws `LayoutException`.
- **It keeps no state.** It may be called several times for one page, and on several threads. Everything it may vary by comes in `PageInfo`. A component that varies by anything else is a caller's error, and the passes may not settle (CO-04).
- **Text style** is the one in effect where it stands.
- **Its element path** is `Component`, then its content's: `Page 3 > Footer > Column > Item 2 > Component > Text`.

### CO-04 What a page knows, and the passes

`PageInfo` gives:
- `Number`: the page's number through the whole document, as the `PageNumber` span shows it;
- `Count`: the document's page count, as the `PageCount` span shows it;
- `IsFirst` and `IsLast`: whether it is the first or last page of its page set;
- `Tally(key)`: the sum of the amounts for `key` that landed on this page (CO-06), and `TallyBefore(key)`: their sum on every earlier page of the document. A key that no amount used gives 0.

`Count`, `IsLast` and the tallies are only known once the document is laid out. They settle as the page count does in L-04, which this decision extends:
- **When passes run:** a document with a `PageCount` span, a page component or a page condition runs layout passes on the null canvas before the render pass. One without these runs only the render pass, as before.
- **What each pass is given:** the first layout pass gives each page its own number as `Count`, `false` as `IsLast`, and 0 for every tally. Each later pass gives the values the pass before ended with. A page that the pass before didn't reach isn't the last of its set, and has no tallies. Its `Count` is the pass before's, as every page's is, so the `PageCount` span runs as in 0.4.0 (CO-10). *Narrowed 2026-12-03, in P2.15's review.*
- **When they settle:** the layout passes stop when one ends with the values it was given: the page count, and each page's `IsLast` and tallies. That takes at least two passes. The render pass then draws with those values.
- **When they don't:** after four layout passes that don't settle, the run throws `LayoutException`. Its message names the value that kept changing, and the values each pass ended with, as L-04's does for the page count. A document whose only reason for passes is a `PageCount` span keeps L-04's cap of three, so it runs as in 0.4.0 (CO-10).

`Number` and `IsFirst` are known from the start, in every pass.

### CO-05 Page conditions

`ShowWhen(condition)` asks its condition on each page its child would be measured on.
- **True:** the child is laid out as if the condition weren't there.
- **False:** it takes no space and draws nothing on that page.
- **In a repeating place** (CO-03), the condition is asked again on every page.
- **In the content flow,** it is asked on the page where the flow reaches the child.
  - If it is false there, the flow moves past the child for good.
  - If it is true but nothing of the child fits there, it is asked again on the next page.
  - Once a part of the child is drawn, the child runs to its end, across pages, whatever the condition would say later. So content that has started is never cut short.
- **The condition** gets the page's `PageInfo` (CO-04), keeps no state, and may be called several times for one page.
- **Its element path** is `ShowWhen`, then its child's.

### CO-06 Tallies

`Tally(key, amount)` adds `amount` to `key`'s tally on the page where its child is drawn in full: on the page of its last part, if it splits.
- **Keys** compare ordinally.
- **Amounts** add as `decimal`, so sums are exact. A sum that overflows `decimal` throws `LayoutException`, naming the key.
- **A child that is never drawn,** because a condition hides it, adds nothing.
- **A tally in a repeating place** adds its amount on every page it is drawn on.
- **The amounts of a page** are known once its content is laid out, and its footer is drawn after its content. So a footer or a table's footer rows can print the page's own tally, settled by the passes (CO-04).
- **A tally adds no name** to element paths.

### CO-07 Layers

`Layers(...)` stacks its layers in the order of the calls, the first at the bottom.
- **The main layer** drives size and paging. Layers measures it as if it stood alone, and returns its fit.
- **Every other layer** is laid out in the space `Layers` is drawn in on each page: the width given to it, and the height its container draws it at, which is at least the main layer's height there. That is how a stretching Background fills its space (L-06).
  - It must fit in full in that space. Otherwise the run throws `LayoutException`, naming the layer. A layer can't move the stack to the next page.
  - It is drawn on every page the main layer draws a part of, and reset after each page, as a header is.
- **Paths:** `Layers > Layer 1`, `Layers > Main` and `Layers > Layer 3`, counting every layer by its position.
- **Background and Border** around `Layers` decorate the whole stack, as with any child.

**A watermark** that should cover the content area of every page is a layer over a main layer that holds the whole content, with `Layers` as the content slot's child. The content slot draws its child in the whole content area on every page, the last one included, so the watermark stands at the same place on each. *Amended 2026-12-04, in P2.18's review:* the content area is the page less the header and the footer drawn on that page, so this holds only while they keep their heights from page to page. A page condition in either can change them. Give the conditional item a fixed height, as the composition sampler does. A watermark hung from the top of the content area by a padding moves only with the header.

### CO-08 Paths and errors

The new names are `Component`, `ShowWhen`, `Layers`, `Layer n` and `Main`. Errors follow L-05: `LayoutException` names the innermost element that can't fit, the reason and the sizes. An exception that a component's `Compose`, or a condition, throws propagates unchanged.

### CO-09 Diagnostics

No new diagnostic. A page component or condition that keeps the passes from settling is an error, not a diagnostic (CO-04), because a document that doesn't settle prints values that are wrong.

### CO-10 What doesn't change

- A document without a page component, a condition, a tally or layers is written as in 0.4.0, byte for byte. The hello-world, fonts and text gate files keep the SHA-256 values that the [0.4.0 index](../../0.4.0/README.md) lists. The invoice and e-invoice files keep theirs until P2.18 gives them their subtotals. Each work item's log records the comparison.
- A static component writes exactly what its content would write without it.
- A document with a `PageCount` span and nothing else of this spec runs the passes it ran in 0.4.0.

### CO-11 Composition gate

**The driving invoice** (L-17) carries its subtotal from page to page:
- every line item's amount is tallied, under one key;
- every page but the last ends its line items with a row `Zwischensumme`, flush right, with the sum of every amount on that page and the ones before;
- every page but the first starts its line items, below the column headings, with a row `Übertrag`, with the same sum from the page before;
- both rows are page components in the table's footer and header rows, under page conditions.

The rest of the invoice doesn't change. Its layout is adjusted, if need be, so that it still runs to 10 pages. The items on each page may change, and the gate and the viewer checklist pin the new ones.

It passes when:
- every check of L-17, E-10, TB-10 and IM-11 holds, with the e-invoice still PDF/A-3b and passing veraPDF and Mustang;
- each page's `Zwischensumme` is the sum of the amounts of every item on it and before it, computed from the invoice's data, not from the file;
- each page's `Übertrag` is the `Zwischensumme` of the page before;
- the last `Übertrag`, plus the amounts on the last page, is the net amount the totals print;
- page 1 has no `Übertrag`, and page 10 has no `Zwischensumme`;
- no diagnostic is raised.

**The composition sampler,** a second test document, covers what the invoice doesn't:
- a component placed several times, and one placed in another;
- a page component in the header, in the footer, in the content and in a layer;
- conditions on the first page, the last page and an even page number, in the header, in the content and in a table's rows;
- a tally whose child splits across pages, a tally hidden by a condition, and two keys on one page;
- a watermark layer over content that runs to several pages, and a background layer under it, as the content slot's child;
- a footer hidden on the last page, which settles in two layout passes;
- a condition on the page count, which the first pass sets to each page's own number, so the document settles only in its third layout pass.

It passes when its pages hold, in `pdftotext`'s order, the strings each check expects, and it renders with the watermark at the same place on every page, the last included. A test also shows that a document that can't settle fails with CO-04's message: a footer block shown only on the last page, whose height pushes the last line onto a new page, swings between two page counts.

### CO-12 Documentation and delivery

As IM-12. This spec, the release index and the design document's amendments (draft v0.10) ship in one docs pull request. The amendments:
- FR-13's and the element catalog's working names become `ShowWhen`, a page condition, and the catalog drops ShowOnce and SkipOnce;
- the catalog's Layers row names the main layer, and the catalog gains the page component and the tally;
- the API principles describe page components and `PageInfo`, and tallies;
- the layout engine's passes settle the page count, the last page of each set and the tallies;
- the roadmap: 0.5.0 carries components, page conditions, tallies and layers.

When 0.5.0 is released, the README's status names them, and the planned API is unchanged.

## Work items

They run in order, because each builds on the one before.

| Item | Scope | Tests pin | Done when |
| --- | --- | --- | --- |
| **P2.15** Components and page conditions | CO-01 to CO-05 without tallies; CO-08 and CO-09 | A component placed twice; a page component in each place CO-03 lists; `Count` and `IsLast` settling over the passes; four passes that don't settle, and the message; a condition in content asked once, and in a header on every page; the paths | The suite passes, and every gate file keeps its 0.4.0 hash |
| **P2.16** Tallies | CO-06, and the tallies in CO-04 | A tally on a split child; a hidden tally; a footer printing its own page's tally; `TallyBefore` over three pages; overflow | The suite passes, and every gate file keeps its 0.4.0 hash |
| **P2.17** Layers | CO-07 | The z-order; a layer laid out in the height `Layers` is drawn at on each page, the last included; a layer that doesn't fit, and its path; the main layer's fit returned | The suite passes, and every gate file keeps its 0.4.0 hash |
| **P2.18** Composition gate | CO-11 | The gate tests with every check, and the composition sampler | Both invoice gates and the sampler pass in CI, and the viewer checklist describes the subtotal rows and the sampler |

## Risks

- **Passes that don't settle.**
  - A footer hidden on the last page settles in two layout passes, because only the last page gains room.
  - A condition on the page count needs three, because the first pass shows each page its own number.
  - The cap of four leaves one pass to spare. If real documents need more, a later spec raises it.
  - A block shown only on the last page that adds height can swing between two page counts and never settle. CO-04's error names it.
- **Cost.** A document with a page component now runs at least two layout passes before the render pass, as one with a page count already does. The P3 benchmarks will measure it.

## Left to the builder

- Internal type and member names, and how `ShowWhen`, `Tally` and a page component become elements.
- How the paging loop records the tallies of a page, as long as `Measure` keeps no side effects (L-03).
- How a table's header and footer rows compose a page component for each page.
- The exact placement of the invoice's two rows within CO-11, and the layout adjustments that keep it at 10 pages.
- The sampler's content within CO-11.
- The exact wording of messages, which plans pin in tests.
