# Text and fonts

Styles, spans, your own and installed fonts, symbols that a font lacks, justified and hyphenated text, paragraphs, and
elements inside a line. In the samples, `container` is any container, such as `column.Item()`.

## Styles

- The default is Noto Sans, 12 points, black.
- A value that isn't set is inherited: from the page set's `DefaultTextStyle`, then from each container's
  `DefaultTextStyle`, then from the text itself.
- `Text("...")` is a text of one span, and its style follows in the chain. `Text(text => ...)` takes several spans, each with
  its own style, and page numbers.
- `DefaultTextStyle` takes a function that returns the new style: `style => style.FontSize(9)`.

```csharp
container.DefaultTextStyle(style => style.FontSize(11)).Column(column =>
{
    column.Item().Text("Terms of delivery").FontSize(16).Bold();
    column.Item().Text(text =>
    {
        text.Span("Delivery within ");
        text.Span("14 days").Bold().FontColor(Color.FromHex("#B00020"));
        text.Span(" of the order");
        text.Span("1").Superscript();
        text.Span(".");
    });
});
```

| Need | Use |
| --- | --- |
| Weight, slant | `Bold`, `Italic`, `Weight`. Noto Sans's package has the regular and the bold weight, each upright and slanted |
| Lines under or through the text | `Underline`, `Strikethrough`, each with a `TextLineStyle` and a colour if wanted |
| Small raised or lowered text | `Superscript`, `Subscript` |
| Colours | `FontColor`, `BackgroundColor` |
| Space | `LineHeight(1.4)`, a multiple of the font size; `LetterSpacing(0.05)`, a fraction of it |

**To align a paragraph, align its lines.** `text.AlignRight()`, inside `Text(text => ...)`, aligns each line. On the
container, `container.AlignRight().Text("...")` moves the block, whose lines stay aligned at the left. The two look the
same only for a text of one line.

## Fonts

- Register a family once, when the application starts, in `FontRegistry.Default`. Every document uses that registry,
  unless its settings name another with `Fonts`.
- `RegisterNotoSans()` may be called again. Any other registration of a weight and style that the family has already
  throws an `ArgumentException`.
- The library reads `.ttf`, `.otf`, `.ttc` and `.otc` files, from a path, a byte array or a stream. It refuses variable
  fonts, colour fonts and web fonts (WOFF).
- Register a file for each weight and style that the document uses. The library doesn't make letters bold or slanted by
  itself: without the face, it takes the nearest one and reports `FontFaceSubstituted`.
- Only the glyphs that are used go into the file, unless the font's licence bits forbid it.

```csharp
var fonts = new FontRegistry()
    .Register("Company Sans", regularPath)
    .Register("Company Sans", boldPath);

var letter = Document.Create(document =>
{
    document.Settings(settings => settings.Fonts(fonts));
    document.Page(page =>
    {
        page.DefaultTextStyle(style => style.FontFamily("Company Sans"));
        page.Content().Column(column =>
        {
            column.Item().Text("In the regular face");
            column.Item().Text("In the bold face").Bold();
        });
    });
});
```

**Ship your font files with the application.** In a folder `fonts` of the project, this copies them to the output, also when
the application is published:

```xml
<ItemGroup>
  <None Update="fonts/**" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

Register them by their full path, such as `Path.Combine(AppContext.BaseDirectory, "fonts", "CompanySans-Regular.ttf")`. A
relative path depends on the folder that the application is started from. Check that the font's licence allows it.

For a collection, `FontRegistry.ReadFaces(path)` lists the faces, and `Register(family, path, faceIndex)` registers one.

### Installed fonts

`RegisterSystemFamily("Arial")`, from `Maviray.Pdf.Fonts.System`, registers all faces of a family that is installed, and
throws when it isn't. `TryRegisterSystemFamily` returns false instead. A server or a container often has few fonts or
none, so ship the font files with the application if the document must look the same everywhere. `FontCatalog.Installed`
lists what a machine has, and `FontCatalog.Scan` what folders have:

```csharp
var catalog = FontCatalog.Scan([folder]);
var fonts = new FontRegistry().RegisterNotoSans();
var family = fonts.TryRegisterSystemFamily("DejaVu Sans", catalog) ? "DejaVu Sans" : "Noto Sans";
```

### Symbols that the font lacks

A character that no family of the style has is drawn as an empty box, with a `MissingGlyph` diagnostic, and under PDF/A it
throws. Name the families to fall back to after the first one. Noto Sans lacks check marks, for instance.

```csharp
var fonts = new FontRegistry().RegisterNotoSans().Register("DejaVu Sans", symbolFontPath);

var receipt = Document.Create(document =>
{
    document.Settings(settings => settings.Fonts(fonts));
    document.Page(page =>
    {
        page.DefaultTextStyle(style => style.FontFamily("Noto Sans", "DejaVu Sans"));
        page.Content().Text("\u2713 delivered, \u2717 not installed");
    });
});
```

A fallback family is registered like any other. Set it in the page's default style: a style that names a family replaces
its fallback families too.

## Justified and hyphenated text

- `Justify()` is a call on the text, not on the container. The last line of a paragraph stays as it is.
- **Hyphenation needs two things:** registered patterns, and the text's language, from the document's metadata or from
  `Language` of a style. Then it is on by itself. `Hyphenate(false)` turns it off for a style, such as a heading's.
- `RegisterDefaultPatterns()`, from `Maviray.Pdf.Hyphenation`, has German, British and American English, Russian and
  Turkish. Call it once on `HyphenationRegistry.Default`, when the application starts, or give a document a registry of its
  own, as here. `HyphenationPatterns.FromTex` reads the patterns of another language.
- Without patterns or without a language, words stay whole, and nothing is reported.

```csharp
var patterns = new HyphenationRegistry().RegisterDefaultPatterns();

var letter = Document.Create(document =>
{
    document.Settings(settings => settings.Hyphenation(patterns));
    document.Metadata(metadata => metadata.Language("de-DE"));
    document.Page(page =>
    {
        page.Size(PageSize.A5);
        page.Margin(40);
        page.Content().Width(180).Text(paragraph =>
        {
            paragraph.Justify();
            paragraph.Span(text);
        });
    });
});
```

## Paragraphs

- A line feed ends a paragraph of the text. `ParagraphSpacing` and `FirstLineIndent` are 0 unless set.
- `MaxLines(3)` cuts the text after three lines, with an ellipsis.
- A text that breaks across pages keeps at least two lines on each side. `Orphans` and `Widows` change that.

```csharp
container.Text(text =>
{
    text.ParagraphSpacing(6);
    text.FirstLineIndent(12);
    text.Span("First paragraph.\nSecond paragraph, with ");
    text.Span("a bold end.").Bold();
});
```

## Something inside a line

`Inline` returns a container that stands in the line as a word does, such as an icon or a badge. The line grows to its
height.

```csharp
container.Text(text =>
{
    text.Span("Status: ");
    text.Inline(InlineAlignment.Middle).Background(Color.FromHex("#2E7D32")).PaddingHorizontal(4)
        .Text("PAID").FontColor(Color.White);
    text.Span(" on 24 November 2026");
});
```

## Limits

There are no right-to-left and complex scripts, such as Arabic, Hebrew and Hindi, and no colour emoji.
