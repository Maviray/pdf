# Images, drawing and colours

Image files and their sizes, the formats of the add-on package, scans of several pages, smaller files, shapes and colours. In
the samples, `container` is any container, such as `column.Item()`.

## Images

`Image` takes a path or the file's bytes: JPEG and PNG with the core package. How the image fills its space is its last
argument.

| `ImageFit` | Size |
| --- | --- |
| `Width`, the default | As wide as the space, and as tall as the image's sides make it. Set the size with `Width` or a column of a row. |
| `Contain` | The largest that fits the space without distortion. Give it a `Height`. |
| `Stretch` | The whole space, distorted if the sides differ. Give it a `Height`. |

```csharp
var logo = File.ReadAllBytes(logoPath);
var photo = File.ReadAllBytes(photoPath);

var flyer = Document.Create(document => document.Page(page =>
{
    page.Size(PageSize.A5);
    page.Margin(40);
    page.Header().Row(row =>
    {
        row.Flex().Text("Example Ltd").FontSize(20);
        row.Fixed(120).Image(logo);
    });
    page.Content().PaddingTop(20).Height(150).AlignCenter().Image(photo, ImageFit.Contain);
}));
```

- **`Contain` and `Stretch` need a height.** Without one they take all that is left of the page.
- `Height` with the default doesn't make an image smaller: one that is taller than the height throws a `LayoutException`,
  whose message says "it can never fit". Use `Contain`.
- An image never splits. One that doesn't fit the rest of the page moves to the next page.
- To center an image in its space, call `AlignCenter()` before it.
- Each call with a path reads the file. For a picture that many items or documents draw, read its bytes once and pass
  those. The PDF holds the same picture once, however often it is drawn.
- A photo is turned as its Exif data say, and its metadata, such as its location, don't go into the PDF.
- A file that is missing, damaged or of another format makes the save throw. There is no SVG.

## WebP, GIF, BMP and TIFF

They need the package `Maviray.Pdf.Images`, and one call when the application starts. After it, `Image` takes these files too.

```csharp
ImageFormats.Register();

container.Column(column =>
{
    column.Item().Width(160).Image(photoPath);
    column.Item().Width(61).Image(stampPath);
});
```

- Of an animation, the first frame is drawn.
- A lossy WebP is written as a JPEG of quality 90, and so are some TIFF files, because PDF can't hold their data. The
  setting `ExactPixels()` writes them without loss, in several times the space.
- `Image` draws a TIFF's first page. `Tiff` draws any page, counted from 1:

```csharp
var scan = File.ReadAllBytes(scanPath);

var contract = Document.Create(document =>
{
    for (var number = 1; number <= TiffFile.PageCount(scan); number++)
    {
        document.Page(page => page.Content().Tiff(scan, number, ImageFit.Contain));
    }
});
```

## Smaller files

Photos go into the PDF with all their pixels. `DownsampleImages` gives each image the pixels that its size on the page
needs, at 150 per inch here: 300 is usual for print. It changes images that have more than 1.5 times as many per inch, and it
makes saving slower.

```csharp
var catalogue = Document.Create(document =>
{
    document.Settings(settings => settings.DownsampleImages(150));
    document.Page(page => page.Content().Width(72).Image(photo));
});
```

## Shapes

`Canvas` has a fixed size, in points or in a `Unit`, and draws lines, rectangles, ellipses and paths. Its coordinates start
at the top left corner, and `y` grows downwards.

```csharp
container.Canvas(200, 100, canvas =>
{
    for (var i = 0; i < values.Length; i++)
    {
        canvas.Rectangle(10 + (i * 38), 95 - values[i], 28, values[i]).Fill(Color.FromHex("#3366AA"));
    }

    canvas.Line(0, 95, 200, 95).Stroke(Color.Black);
    canvas.Path(path => path.MoveTo(0, 20).LineTo(200, 20)).Stroke(Color.FromHex("#B00020"), 0.5).Dash(4, 2);
});
```

- Every shape needs `Fill`, `Stroke` or both. One without them throws an `ArgumentException`. Both take an opacity.
- A canvas has no text. For labels, put the canvas and texts into `Layers` or into a table, or a text under each part of a
  `Row`.
- A canvas never splits, and one that is wider than its space throws.
- `Path` takes `MoveTo`, `LineTo`, `CurveTo`, `Arc`, `Close`, `Rectangle` and `Ellipse`. An arc's angles are in degrees,
  clockwise from the right.
- `Clip` draws shapes only inside a path.
- Boxes, lines, rounded corners and shadows need no canvas: see [layout.md](layout.md).

## Colours

- `Color.FromHex("#1F4E79")` takes six digits or three. `Color.FromRgb` takes three numbers up to 255. The only named colours
  are `Color.Black` and `Color.White`.
- A colour has no opacity. Fills and strokes of a canvas and `Shadow` have one, as an argument of their own.
- `Color.FromCmyk(100, 50, 0, 10)` takes percentages, for a print shop. PDF/A refuses CMYK colours.
