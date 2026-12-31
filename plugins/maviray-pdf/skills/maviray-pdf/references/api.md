# The public API

Every public type and member of the five packages. All of them are in the namespace `Maviray.Pdf`.

- `[, Unit unit]` marks a method that has an overload with a `Unit` after that length. Without it, lengths are in points.
- The extension methods of `IContainer` are shown as they are called, without their first parameter.
- A method that returns `IContainer` can be chained further. One that returns `void` ends the chain.
- For what a member does, its limits and its exceptions, search for its name in the XML documentation beside the
  assembly, such as `~/.nuget/packages/maviray.pdf/<version>/lib/net10.0/Maviray.Pdf.xml`.

## Package `Maviray.Pdf`

### `sealed class AttachmentBuilder`

```text
AttachmentBuilder Description(string description)
AttachmentBuilder MimeType(string mimeType)
AttachmentBuilder ModificationDate(DateTimeOffset date)
AttachmentBuilder Relationship(AttachmentRelationship relationship)
```

### `enum AttachmentRelationship`

`Alternative`, `Data`, `Source`, `Supplement`, `Unspecified`

### `sealed class CanvasBuilder`

```text
CanvasShape Ellipse(double x, double y, double width, double height)
CanvasShape Line(double x1, double y1, double x2, double y2)
CanvasShape Path(Action<PathBuilder> path)
CanvasShape Rectangle(double x, double y, double width, double height, double cornerRadius = 0)
double Height { get; }
double Width { get; }
void Clip(Action<PathBuilder> path, Action<CanvasBuilder> draw)
```

### `sealed class CanvasShape`

```text
CanvasShape Cap(LineCap cap)
CanvasShape Dash(params double[] pattern)
CanvasShape Fill(Color color, double opacity = 1)
CanvasShape Join(LineJoin join)
CanvasShape Stroke(Color color, double width = 1, double opacity = 1)
```

### `readonly struct Color`

```text
bool IsCmyk { get; }
byte B { get; }
byte G { get; }
byte R { get; }
double C { get; }
double K { get; }
double M { get; }
double Y { get; }
static Color Black { get; }
static Color FromCmyk(double c, double m, double y, double k)
static Color FromHex(string hex)
static Color FromRgb(byte r, byte g, byte b)
static Color White { get; }
```

### `sealed class ColumnBuilder`

```text
ColumnBuilder Spacing(double spacing[, Unit unit])
IContainer Item()
```

### `static class ContainerExtensions`

```text
IContainer AlignBottom()
IContainer AlignCenter()
IContainer AlignLeft()
IContainer AlignMiddle()
IContainer AlignRight()
IContainer AlignTop()
IContainer AspectRatio(double ratio)
IContainer Background(Color color, bool stretch = true)
IContainer Border(double width[, Unit unit], Color color, bool stretch = true)
IContainer BorderBottom(double width[, Unit unit], Color color, bool stretch = true)
IContainer BorderLeft(double width[, Unit unit], Color color, bool stretch = true)
IContainer BorderRight(double width[, Unit unit], Color color, bool stretch = true)
IContainer BorderTop(double width[, Unit unit], Color color, bool stretch = true)
IContainer Columns(int count, double gap = 0[, Unit unit])
IContainer CornerRadius(double radius[, Unit unit])
IContainer DefaultTextStyle(Func<TextStyle, TextStyle> configure)
IContainer FlipHorizontal()
IContainer FlipVertical()
IContainer Heading(string title, int level = 1)
IContainer Height(double height[, Unit unit])
IContainer Hyperlink(string url)
IContainer KeepTogether()
IContainer Link(string name)
IContainer MaxHeight(double height[, Unit unit])
IContainer MaxWidth(double width[, Unit unit])
IContainer MinHeight(double height[, Unit unit])
IContainer MinWidth(double width[, Unit unit])
IContainer Padding(double all[, Unit unit])
IContainer PaddingBottom(double bottom[, Unit unit])
IContainer PaddingHorizontal(double horizontal[, Unit unit])
IContainer PaddingLeft(double left[, Unit unit])
IContainer PaddingRight(double right[, Unit unit])
IContainer PaddingTop(double top[, Unit unit])
IContainer PaddingVertical(double vertical[, Unit unit])
IContainer RequireSpace(double height[, Unit unit])
IContainer Rotate(double degrees)
IContainer Scale(double factor)
IContainer Scale(double x, double y)
IContainer Section(string name)
IContainer Shadow(Color color, double blur[, Unit unit], double offsetX = 0, double offsetY = 0, double spread = 0, double opacity = 1)
IContainer ShowWhen(Func<PageInfo, bool> condition)
IContainer ShrinkToFit()
IContainer Tally(string key, decimal amount)
IContainer Translate(double x, double y[, Unit unit])
IContainer TurnLeft()
IContainer TurnRight()
IContainer Width(double width[, Unit unit])
TextSpanBuilder Text(string text)
void Canvas(double width, double height[, Unit unit], Action<CanvasBuilder> draw)
void Column(Action<ColumnBuilder> compose)
void Component(IComponent component)
void Component(IPageComponent component)
void HorizontalLine(double thickness[, Unit unit], Color color)
void Image(byte[] data, ImageFit fit = ImageFit.Width)
void Image(string path, ImageFit fit = ImageFit.Width)
void Layers(Action<LayersBuilder> layers)
void List(Action<ListBuilder> compose)
void PageBreak()
void Row(Action<RowBuilder> compose)
void Table(Action<TableBuilder> compose)
void TableOfContents()
void TableOfContents(Action<TableOfContentsBuilder> configure)
void Text(Action<TextBuilder> compose)
void VerticalLine(double thickness[, Unit unit], Color color)
void Wrap(Action<WrapBuilder> compose)
```

### `sealed class Diagnostic`

```text
DiagnosticKind Kind { get; }
int PageNumber { get; }
string ElementPath { get; }
string Message { get; }
```

### `enum DiagnosticKind`

`ColorProfileIgnored`, `FontFaceSubstituted`, `FontFeaturesIgnored`, `ImageNotDownsampled`, `ImagePagesLeftOut`, `KeepTogetherBroken`, `MissingGlyph`

### `sealed class Document`

```text
byte[] ToBytes()
static Document Create(Action<DocumentBuilder> compose)
void Save(Stream output)
void Save(string path)
```

### `sealed class DocumentBuilder`

```text
DocumentBuilder Attachment(string fileName, byte[] content)
DocumentBuilder Attachment(string fileName, byte[] content, Action<AttachmentBuilder> configure)
DocumentBuilder EInvoice(byte[] xml)
DocumentBuilder Metadata(Action<MetadataBuilder> configure)
DocumentBuilder Page(Action<PageBuilder> compose)
DocumentBuilder Settings(Action<SettingsBuilder> configure)
```

### `sealed class FontFaceInfo`

```text
FontWeight Weight { get; }
bool Italic { get; }
int Index { get; }
int WidthClass { get; }
string? DamageReason { get; }
string? Family { get; }
string? NotSupportedReason { get; }
string? PostScriptName { get; }
```

### `sealed class FontRegistry`

```text
new FontRegistry()
FontRegistry Register(string family, Stream data, FontWeight? weight = null, bool? italic = null)
FontRegistry Register(string family, Stream data, int faceIndex, FontWeight? weight = null, bool? italic = null)
FontRegistry Register(string family, byte[] data, FontWeight? weight = null, bool? italic = null)
FontRegistry Register(string family, byte[] data, int faceIndex, FontWeight? weight = null, bool? italic = null)
FontRegistry Register(string family, string path, FontWeight? weight = null, bool? italic = null)
FontRegistry Register(string family, string path, int faceIndex, FontWeight? weight = null, bool? italic = null)
static FontRegistry Default { get; }
static IReadOnlyList<FontFaceInfo> ReadFaces(Stream data)
static IReadOnlyList<FontFaceInfo> ReadFaces(byte[] data)
static IReadOnlyList<FontFaceInfo> ReadFaces(string path)
```

### `enum FontWeight`

`Black`, `Bold`, `ExtraBold`, `ExtraLight`, `Light`, `Medium`, `Normal`, `SemiBold`, `Thin`

### `sealed class HyphenationPatterns`

```text
static HyphenationPatterns FromTex(string language, Stream content)
static HyphenationPatterns FromTex(string language, string content)
string Language { get; }
```

### `sealed class HyphenationRegistry`

```text
new HyphenationRegistry()
HyphenationRegistry Register(HyphenationPatterns patterns)
static HyphenationRegistry Default { get; }
```

### `interface IComponent`

```text
void Compose(IContainer container)
```

### `interface IContainer`

### `interface IPageComponent`

```text
void Compose(IContainer container, PageInfo page)
```

### `enum ImageFit`

`Contain`, `Stretch`, `Width`

### `enum InlineAlignment`

`Baseline`, `Middle`, `Top`

### `sealed class LayersBuilder`

```text
IContainer Layer()
IContainer Main()
```

### `sealed class LayoutException : Exception`

```text
new LayoutException()
new LayoutException(string message)
new LayoutException(string message, Exception? innerException)
double AvailableHeight { get; }
double AvailableWidth { get; }
string ElementPath { get; }
```

### `enum LineCap`

`Butt`, `Round`, `Square`

### `enum LineJoin`

`Bevel`, `Miter`, `Round`

### `sealed class ListBuilder`

```text
IContainer Item()
ListBuilder Bullet(string marker)
ListBuilder Indent(double indent[, Unit unit])
ListBuilder MarkerStyle(Func<TextStyle, TextStyle> style)
ListBuilder Numbered(NumberFormat format = NumberFormat.Decimal, int start = 1)
ListBuilder Spacing(double spacing[, Unit unit])
```

### `sealed class MetadataBuilder`

```text
MetadataBuilder Author(string author)
MetadataBuilder CreationDate(DateTimeOffset date)
MetadataBuilder Creator(string creator)
MetadataBuilder Keywords(string keywords)
MetadataBuilder Language(string tag)
MetadataBuilder Subject(string subject)
MetadataBuilder Title(string title)
```

### `enum NumberFormat`

`Decimal`, `LowerLetters`, `LowerRoman`, `UpperLetters`, `UpperRoman`

### `sealed class PageBuilder`

```text
IContainer Background()
IContainer Content()
IContainer Footer()
IContainer Foreground()
IContainer Header()
PageBuilder AutoHeight()
PageBuilder Background(Color color)
PageBuilder DefaultTextStyle(Func<TextStyle, TextStyle> configure)
PageBuilder Margin(double all[, Unit unit])
PageBuilder MarginBottom(double bottom[, Unit unit])
PageBuilder MarginHorizontal(double horizontal[, Unit unit])
PageBuilder MarginLeft(double left[, Unit unit])
PageBuilder MarginRight(double right[, Unit unit])
PageBuilder MarginTop(double top[, Unit unit])
PageBuilder MarginVertical(double vertical[, Unit unit])
PageBuilder PageNumbers(NumberFormat format, int start = 1)
PageBuilder Size(PageSize size)
PageBuilder Size(double width, double height, Unit unit = Unit.Point)
```

### `sealed class PageInfo`

```text
bool IsFirst { get; }
bool IsLast { get; }
decimal Tally(string key)
decimal TallyBefore(string key)
int Count { get; }
int Number { get; }
```

### `readonly struct PageSize`

```text
PageSize Landscape()
double Height { get; }
double Width { get; }
static PageSize A3 { get; }
static PageSize A4 { get; }
static PageSize A5 { get; }
static PageSize Legal { get; }
static PageSize Letter { get; }
```

### `sealed class PathBuilder`

```text
PathBuilder Arc(double centerX, double centerY, double radiusX, double radiusY, double startAngle, double sweepAngle)
PathBuilder Close()
PathBuilder CurveTo(double x1, double y1, double x2, double y2, double x, double y)
PathBuilder Ellipse(double x, double y, double width, double height)
PathBuilder LineTo(double x, double y)
PathBuilder MoveTo(double x, double y)
PathBuilder Rectangle(double x, double y, double width, double height, double cornerRadius = 0)
```

### `enum PdfConformance`

`None`, `PdfA2b`, `PdfA3b`

### `sealed class RowBuilder`

```text
IContainer Auto()
IContainer Fixed(double width[, Unit unit])
IContainer Flex(double weight = 1)
RowBuilder Spacing(double spacing[, Unit unit])
```

### `sealed class SettingsBuilder`

```text
SettingsBuilder Compression(CompressionLevel level)
SettingsBuilder Conformance(PdfConformance conformance)
SettingsBuilder Deterministic(bool value = true)
SettingsBuilder DownsampleImages(double resolution, int quality = 85)
SettingsBuilder Fonts(FontRegistry registry)
SettingsBuilder Hyphenation(HyphenationRegistry registry)
SettingsBuilder ObjectStreams(bool value = true)
SettingsBuilder OnDiagnostic(Action<Diagnostic> handler)
```

### `sealed class TableBuilder`

```text
IContainer Cell(int columnSpan = 1, int rowSpan = 1)
void Columns(Action<TableColumnsBuilder> compose)
void Footer(Action<TableSectionBuilder> compose)
void Header(Action<TableSectionBuilder> compose)
```

### `sealed class TableColumnsBuilder`

```text
TableColumnsBuilder Fixed(double width[, Unit unit])
TableColumnsBuilder Flex(double weight = 1)
```

### `sealed class TableOfContentsBuilder`

```text
TableOfContentsBuilder Indent(double indent[, Unit unit])
TableOfContentsBuilder Level(int level, Func<TextStyle, TextStyle> style)
TableOfContentsBuilder Levels(int count)
TableOfContentsBuilder Spacing(double spacing[, Unit unit])
```

### `sealed class TableSectionBuilder`

```text
IContainer Cell(int columnSpan = 1, int rowSpan = 1)
```

### `sealed class TextBuilder`

```text
IContainer Inline(InlineAlignment alignment = InlineAlignment.Baseline)
TextBuilder AlignCenter()
TextBuilder AlignLeft()
TextBuilder AlignRight()
TextBuilder FirstLineIndent(double indent[, Unit unit])
TextBuilder Justify()
TextBuilder MaxLines(int lines)
TextBuilder Orphans(int lines)
TextBuilder ParagraphSpacing(double spacing[, Unit unit])
TextBuilder Widows(int lines)
TextSpanBuilder PageCount()
TextSpanBuilder PageNumber()
TextSpanBuilder PageNumberOf(string name)
TextSpanBuilder Span(string text)
```

### `enum TextLineStyle`

`Dashed`, `Dotted`, `Double`, `Solid`, `Wavy`

### `sealed class TextSpanBuilder`

```text
TextSpanBuilder BackgroundColor(Color? color)
TextSpanBuilder Bold()
TextSpanBuilder FontColor(Color color)
TextSpanBuilder FontFamily(string family)
TextSpanBuilder FontFamily(string family, params string[] fallbacks)
TextSpanBuilder FontSize(double size)
TextSpanBuilder Hyperlink(string url)
TextSpanBuilder Hyphenate(bool value = true)
TextSpanBuilder Italic(bool value = true)
TextSpanBuilder Kerning(bool value = true)
TextSpanBuilder Language(string tag)
TextSpanBuilder LetterSpacing(double em)
TextSpanBuilder Ligatures(bool value = true)
TextSpanBuilder LineHeight(double multiple)
TextSpanBuilder Link(string name)
TextSpanBuilder Strikethrough(TextLineStyle style, Color? color = null)
TextSpanBuilder Strikethrough(bool value = true)
TextSpanBuilder Subscript(bool value = true)
TextSpanBuilder Superscript(bool value = true)
TextSpanBuilder Underline(TextLineStyle style, Color? color = null)
TextSpanBuilder Underline(bool value = true)
TextSpanBuilder Weight(FontWeight weight)
```

### `sealed class TextStyle`

```text
new TextStyle()
TextStyle BackgroundColor(Color? color)
TextStyle Bold()
TextStyle FontColor(Color color)
TextStyle FontFamily(string family)
TextStyle FontFamily(string family, params string[] fallbacks)
TextStyle FontSize(double size)
TextStyle Hyphenate(bool value = true)
TextStyle Italic(bool value = true)
TextStyle Kerning(bool value = true)
TextStyle Language(string tag)
TextStyle LetterSpacing(double em)
TextStyle Ligatures(bool value = true)
TextStyle LineHeight(double multiple)
TextStyle Strikethrough(TextLineStyle style, Color? color = null)
TextStyle Strikethrough(bool value = true)
TextStyle Subscript(bool value = true)
TextStyle Superscript(bool value = true)
TextStyle Underline(TextLineStyle style, Color? color = null)
TextStyle Underline(bool value = true)
TextStyle Weight(FontWeight weight)
```

### `enum Unit`

`Centimetre`, `Inch`, `Millimetre`, `Point`

### `sealed class WrapBuilder`

```text
IContainer Item()
WrapBuilder AlignBottom()
WrapBuilder AlignCenter()
WrapBuilder AlignLeft()
WrapBuilder AlignMiddle()
WrapBuilder AlignRight()
WrapBuilder AlignTop()
WrapBuilder HorizontalSpacing(double spacing[, Unit unit])
WrapBuilder Justify()
WrapBuilder Spacing(double spacing[, Unit unit])
WrapBuilder VerticalSpacing(double spacing[, Unit unit])
```

## Package `Maviray.Pdf.Fonts.Default`

### `static class DefaultFonts`

```text
static FontRegistry RegisterNotoSans(this FontRegistry registry)
```

## Package `Maviray.Pdf.Fonts.System`

### `sealed class FontCatalog`

```text
IReadOnlyList<FontCatalogFace> Faces { get; }
IReadOnlyList<SkippedFontFile> Skipped { get; }
IReadOnlyList<string> Families { get; }
IReadOnlyList<string> Folders { get; }
static FontCatalog Installed { get; }
static FontCatalog Scan(IEnumerable<string> folders)
```

### `sealed class FontCatalogFace`

```text
FontWeight Weight { get; }
bool Italic { get; }
int Index { get; }
string Family { get; }
string Path { get; }
```

### `sealed class SkippedFontFile`

```text
int? Index { get; }
string Path { get; }
string Reason { get; }
```

### `static class SystemFontRegistration`

```text
static FontRegistry RegisterSystemFamily(this FontRegistry registry, string family)
static FontRegistry RegisterSystemFamily(this FontRegistry registry, string family, FontCatalog catalog)
static bool TryRegisterSystemFamily(this FontRegistry registry, string family)
static bool TryRegisterSystemFamily(this FontRegistry registry, string family, FontCatalog catalog)
```

## Package `Maviray.Pdf.Hyphenation`

### `static class DefaultHyphenationPatterns`

```text
static HyphenationRegistry RegisterDefaultPatterns(this HyphenationRegistry registry)
```

## Package `Maviray.Pdf.Images`

### `static class ImageFormats`

```text
static SettingsBuilder ExactPixels(this SettingsBuilder settings, bool value = true)
static void Register()
```

### `static class TiffFile`

```text
static int PageCount(byte[] data)
static int PageCount(string path)
void Tiff(byte[] data, int page, ImageFit fit = ImageFit.Width)
void Tiff(string path, int page, ImageFit fit = ImageFit.Width)
```
