# Layout

Pages, columns, rows, tables, lists, page breaks, components, content that depends on the page, running totals, watermarks
and text in columns. In the samples, `container` is any container, such as `page.Content()`, `column.Item()` or
`table.Cell()`.

## Pages

- `document.Page(...)` adds a page set: pages of one size, whose content flows over as many as it needs. Another call starts
  another set on a new page.
- Without a call, a page is A4 in portrait, with no margins.
- `Header()`, `Content()` and `Footer()` are containers. Each can be asked for once. The header and the footer repeat on
  every page of the set, inside the margins, and each must fit in full.
- `Background()` and `Foreground()` are containers too, under and over everything, from edge to edge of the page.
  `Background(color)` only fills the page.

```csharp
document.Page(page =>
{
    page.Size(PageSize.A4);
    page.MarginVertical(20, Unit.Millimetre);
    page.MarginLeft(25, Unit.Millimetre);
    page.MarginRight(20, Unit.Millimetre);
    page.Content().Text("A letter");
});
document.Page(page =>
{
    page.Size(PageSize.A4.Landscape());
    page.Margin(15, Unit.Millimetre);
    page.Content().Text("A wide table");
});
document.Page(page =>
{
    page.Size(80, 297, Unit.Millimetre);
    page.AutoHeight();
    page.Margin(5, Unit.Millimetre);
    page.Content().Text("A receipt, as tall as its content");
});
```

## Columns, rows and boxes

- `Column`: items one below the other, each at the full width. It breaks across pages between its items, and inside them.
- `Row`: items side by side. `Fixed` has a width, `Auto` is as wide as its content, and `Flex` items share the rest by
  weight. Fixed and auto items that are wider together than the row throw.
- `Spacing` stands between items, not around them. In a column, an item without height takes none, such as one that
  `ShowWhen` hides. In a row, every item takes it.
- `Height` is the height on each page: content that needs more goes on in a box of that height on the next page.
- The first call of a chain is the outer box. So `Width(200).AlignRight()` places its content at the right of a box of 200,
  and `AlignRight().Width(200)` places the box at the right.
- `Border`, `Background` and their like fill the height they are given, such as a row's. With `stretch: false` they end with
  the content.

```csharp
container.Column(column =>
{
    column.Spacing(8);
    column.Item().Row(row =>
    {
        row.Spacing(12);
        row.Fixed(90).Text("Fixed: 90 wide");
        row.Flex(2).Text("Flex(2): two thirds of the rest");
        row.Flex().Text("Flex(): one third");
    });
    column.Item().HorizontalLine(0.5, Color.FromHex("#999999"));
    column.Item().Background(Color.FromHex("#EEF2F7")).Padding(8).Text("Boxed: colour under the padding");
    column.Item().AlignRight().Width(150).Text("Right: a box of 150");
});
```

| Need | Use |
| --- | --- |
| A line | `HorizontalLine`; `VerticalLine` in a row takes the row's height |
| Sizes | `Width`, `MinWidth`, `MaxWidth`, `Height`, `MinHeight`, `MaxHeight`, `AspectRatio` |
| Place in a box | `AlignLeft`, `AlignCenter`, `AlignRight`, `AlignTop`, `AlignMiddle`, `AlignBottom` |
| Rounded box with a shadow | `Shadow(...).CornerRadius(8).Background(...)`, in this order |
| Tags or badges, line after line | `Wrap`, whose items go on in the next line |
| Text that reads upwards or downwards | `TurnLeft`, `TurnRight`; the layout turns with it. Near a page's end, a long word is cut to fit: `MinHeight(60)` before the turn moves it to the next page |
| Any angle, or a shift | `Rotate`, `Translate`; the layout stays, so neighbours may be drawn over |
| Smaller or larger | `Scale`; `ShrinkToFit` inside a box with a `Height` |
| Things on top of each other | `Layers`, with exactly one `Main()`, which sets the size, and any number of `Layer()` |

## Tables

- Call `Columns` first, then `Header` and `Footer` if there are any, and then `Cell` for each cell, from left to right and
  row by row. There is no call for a row: the next cell goes to the next free place.
- `Cell(columnSpan: 2)` and `Cell(rowSpan: 3)` take more places.
- The header and the footer repeat on each page that the table is on. For a total at the end only, add a last row of cells.
- A row that doesn't fit below the rows before it moves to the next page whole. The first row on a page splits instead, also
  when the table starts near the page's end. To keep that one whole too, call `KeepTogether()` in its cells, or
  `RequireSpace` before the table.
- Rows that a `rowSpan` joins stay on one page, and throw if they are taller than it.
- A cell has no border or padding of its own. Put a repeated look into a method that takes and returns `IContainer`.

```csharp
container.Table(table =>
{
    table.Columns(columns => columns.Fixed(40).Flex().Fixed(80));
    table.Header(header =>
    {
        HeaderCell(header.Cell()).Text("No.");
        HeaderCell(header.Cell()).Text("Item");
        HeaderCell(header.Cell()).AlignRight().Text("Amount");
    });
    foreach (var (number, item, amount) in lines)
    {
        var fill = number % 2 == 0 ? Color.FromHex("#F2F2F2") : Color.White;
        BodyCell(table.Cell(), fill).Text($"{number}");
        BodyCell(table.Cell(), fill).Text(item);
        BodyCell(table.Cell(), fill).AlignRight().Text($"{amount:N2}");
    }

    BodyCell(table.Cell(columnSpan: 2), Color.White).Text("Total").Bold();
    BodyCell(table.Cell(), Color.White).AlignRight().Text($"{lines.Sum(line => line.Amount):N2}").Bold();
});

static IContainer HeaderCell(IContainer cell) => cell.BorderBottom(1, Color.Black).PaddingVertical(4);
static IContainer BodyCell(IContainer cell, Color fill) => cell.Background(fill).PaddingVertical(3);
```

## Lists

`List` (from 0.15.0) sets items one below the other, each with a marker at its top left.

- `Item()` is a container for any content. A list inside an item is a nested list, with settings of its own.
- The markers are bullets. `Bullet("-")` takes another text, and `Numbered(NumberFormat.LowerLetters, start: 3)` sets
  numbers or letters, each with a full stop after it, which line up.
- `Spacing` stands between the items. `Indent` is the distance from the list's left edge to its items. Leave it out, and it
  fits the widest marker. `MarkerStyle(style => style.Bold())` styles the markers only.
- Set the text size around the list, as in `DefaultTextStyle(style => style.FontSize(9)).List(...)`. Set on an item's text,
  it doesn't reach the marker, and the two no longer line up.
- An item without height, such as one that `ShowWhen` hides, has no marker, and the next one gets its number.
- A list breaks across pages between its items, and inside them. A marker is on the page where its item starts.

```csharp
container.List(list =>
{
    list.Numbered();
    list.Spacing(4);
    list.Item().Text("Check the order number.");
    list.Item().Column(item =>
    {
        item.Item().Text("Compare the two addresses:");
        item.Item().List(inner =>
        {
            inner.Item().Text("where the invoice goes");
            inner.Item().Text("where the parcel goes");
        });
    });
    list.Item().Text("Sign, and send it back.");
});
```

## Page breaks

- `PageBreak()` ends the page. It is a call of its own, as an item of a column: `column.Item().PageBreak()`.
- `KeepTogether()` moves its content to the next page whole when it doesn't fit. Content that is taller than a page splits
  anyway, with a `KeepTogetherBroken` diagnostic.
- `RequireSpace(60)` starts its content on the next page unless 60 points are left. Put a heading and the text after it in
  one, so that the heading doesn't stand alone at a page's end.
- A text leaves at least two lines on each side of a page break.

```csharp
container.Column(column =>
{
    column.Item().Height(460).Text("What stands before");
    column.Item().KeepTogether().Column(block =>
    {
        block.Item().Text("Signed in London, 24 November 2026");
        block.Item().Height(60);
        block.Item().Text("Name and signature");
    });
    column.Item().PageBreak();
    column.Item().RequireSpace(60).Column(chapter =>
    {
        chapter.Item().Text("Terms").FontSize(14).Bold();
        chapter.Item().Text("At least 60 points of heading and text are on the heading's page.");
    });
});
```

## Components

A block that is used again is a class with `IComponent`. It is composed once, where it stands.

```csharp
sealed class AddressBlock(string name, string street, string city) : IComponent
{
    public void Compose(IContainer container) => container.Column(column =>
    {
        column.Item().Text(name).Bold();
        column.Item().Text(street);
        column.Item().Text(city);
    });
}
```

```csharp
container.Component(new AddressBlock("Example Ltd", "1 High Street", "London"));
```

## Content that depends on the page

`ShowWhen` shows its content only on the pages that a condition picks. `PageInfo` has `Number`, `Count`, `IsFirst` and
`IsLast`. The first and the last page are those of the page set, not of the document.

```csharp
page.Header().Column(header =>
{
    header.Item().ShowWhen(info => info.IsFirst).Text("Example Ltd").FontSize(20).Bold();
    header.Item().ShowWhen(info => !info.IsFirst).Text("Invoice 2026-0042, continued");
});
page.Footer().ShowWhen(info => info.IsLast).Text("Thank you for your order.");
```

- In a page's header and footer, and in a table's, the condition is asked for every page. In the flow of the content, it
  is asked once, where the content starts.
- An `IPageComponent` is composed again for each page, with its `PageInfo`. Both may be asked several times for a page, so
  they must not change anything.
- In the flow of the content, an `IPageComponent` stands on one page: it moves to the next one whole when it doesn't fit,
  and throws if it is taller than a page. Put a long block into an `IComponent`, which splits.

### A subtotal that goes from page to page

`Tally` adds an amount to a sum, under a name, where its content is drawn. `PageInfo.Tally` has the page's own sum, and
`PageInfo.TallyBefore` that of all pages before it.

```csharp
sealed class BroughtForward : IPageComponent
{
    public void Compose(IContainer container, PageInfo page) => container.Row(row =>
    {
        row.Flex().Text("Brought forward");
        row.Auto().Text($"{page.TallyBefore("net"):N2}");
    });
}

sealed class CarriedForward : IPageComponent
{
    public void Compose(IContainer container, PageInfo page) => container.Row(row =>
    {
        row.Flex().Text(page.IsLast ? "Total" : "Carried forward");
        row.Auto().Text($"{page.TallyBefore("net") + page.Tally("net"):N2}");
    });
}
```

```csharp
container.Table(table =>
{
    table.Columns(columns => columns.Flex().Fixed(90));
    table.Header(header =>
    {
        header.Cell().Text("Item").Bold();
        header.Cell().AlignRight().Text("Amount").Bold();
        header.Cell(columnSpan: 2).ShowWhen(page => !page.IsFirst).Component(new BroughtForward());
    });
    table.Footer(footer => footer.Cell(columnSpan: 2).BorderTop(1, Color.Black).Component(new CarriedForward()));
    foreach (var (item, amount) in lines)
    {
        table.Cell().Text(item);
        table.Cell().AlignRight().Tally("net", amount).Text($"{amount:N2}");
    }
});
```

This table is all of its page set's content. If other content stands before or after it, `IsFirst` and `IsLast` aren't the
table's: test `TallyBefore` instead of `IsFirst`, and write the total as a last row of cells.

## A watermark, or a picture that fills the page

Use the page's `Background()`, which lies under the text, or `Foreground()`, which lies over it. Text has no opacity, so
give a watermark a light colour. For a picture on the whole page, use `page.Background().Image(path, ImageFit.Stretch)`,
which distorts it if its sides have another ratio than the page's. The library can't crop an image, so cut a photo to the
page's ratio first, with an image program or another library.

```csharp
page.Background().AlignMiddle().AlignCenter().Rotate(-45).Text("DRAFT").FontSize(96).FontColor(Color.FromHex("#E5E5E5"));
```

## Text in columns

`Columns` fills the first column from the top, then the next. The columns aren't balanced, so a short text stays in the
first. A `PageBreak()` inside goes on in the next column.

```csharp
container.Columns(2, gap: 18).Text(text);
```
