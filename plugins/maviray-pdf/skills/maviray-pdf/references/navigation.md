# Links, bookmarks, contents and page numbers

In the samples, `container` is any container, such as `page.Content()`.

## Links

- `Section("terms")` names a place, and `Link("terms")` leads to it, on a container or on a span of a text.
- A name has up to 127 ASCII letters, digits, `-`, `_` or `.`, without spaces, and a document uses each name for one place.
- A link to a name that no page draws throws a `LayoutException` when the document is saved.
- `Hyperlink` takes an absolute address that starts with `http`, `https`, `mailto` or `tel`.
- A link looks like any other text. Give it a colour or a line if readers should see it.
- `PageNumberOf("terms")` writes the number of the page where that place is.

```csharp
container.Column(column =>
{
    column.Item().Text(text =>
    {
        text.Span("The terms are on page ");
        text.PageNumberOf("terms").Link("terms");
        text.Span(", and on ");
        text.Span("our website").Underline().Hyperlink("https://example.com/terms");
        text.Span(".");
    });
    column.Item().PageBreak();
    column.Item().Section("terms").Text("Terms and conditions");
});
```

## Bookmarks and a contents page

`Heading(title, level)` marks a container as a heading, from level 1, the default, to 6. It draws nothing itself: the text
inside is what the page shows. Each heading becomes a bookmark in the viewer's side panel, and an entry of the contents.

`TableOfContents()` lists the headings of the whole document, with dots and page numbers, and each entry is a link. It has
the levels 1 to 3 unless `Levels` says otherwise.

```csharp
var manual = Document.Create(document => document.Page(page =>
{
    page.Margin(50);
    page.Content().Column(column =>
    {
        column.Item().Text("Contents").FontSize(18).Bold();
        column.Item().TableOfContents(contents => contents.Level(1, style => style.Bold()));

        foreach (var (title, sections) in chapters)
        {
            column.Item().PageBreak();
            column.Item().Heading(title).Text(title).FontSize(18).Bold();
            foreach (var section in sections)
            {
                column.Item().Heading(section, level: 2).Text(section).FontSize(14).Bold();
                column.Item().Text("...");
            }
        }
    });
}));
```

`Level` styles the entries of a level, `Indent` sets how far each level stands in, and `Spacing` sets the space between
entries.

## Page numbers

- `PageNumber()` and `PageCount()` are calls on the text, inside `Text(text => ...)`. They work anywhere, most often in a
  footer.
- The numbers run through the whole document, over all its page sets.
- `PageNumbers(format, start)` on a page set starts the numbers again there. They go on through the page sets after it,
  until the next that calls it.
- `PageCount()` and the `Count` of a `PageInfo` are then the number of the run's last page: a page set of two pages that
  starts at 5 shows "5 of 6" and "6 of 6". Entries of a contents page and the viewer's own page box show the same numbers.
- `NumberFormat` has `Decimal`, `LowerRoman`, `UpperRoman`, `LowerLetters` and `UpperLetters`.

```csharp
var report = Document.Create(document =>
{
    document.Page(page =>
    {
        page.Margin(50);
        page.PageNumbers(NumberFormat.LowerRoman);
        page.Content().TableOfContents();
        page.Footer().AlignCenter().Text(text => text.PageNumber());
    });

    document.Page(page =>
    {
        page.Margin(50);
        page.PageNumbers(NumberFormat.Decimal);
        page.Content().Heading("Results").Text("Results");
        page.Footer().AlignCenter().Text(text =>
        {
            text.PageNumber();
            text.Span(" of ");
            text.PageCount();
        });
    });
});
```

To leave the number off the first page, use `page.Footer().ShowWhen(info => !info.IsFirst)`, from
[layout.md](layout.md).
