using Maviray.Pdf.Fonts;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// The canvas of the render pass (spec L-10). It maps the canvas, with its origin at the page's top left and y growing
/// downward, onto the page's <see cref="ContentStreamBuilder"/>, where y becomes the page height minus y. The offsets
/// are kept here and every position is written absolute, so the content stream needs no saved graphics state for them. A
/// transform is the one exception: a <c>q</c> and one <c>cm</c>, and a <c>Q</c> when it is popped (P3.18 plan,
/// ruling 4).
/// </summary>
internal sealed class PdfCanvas : ICanvas
{
    private readonly PdfDocumentWriter _writer;
    private readonly Dictionary<TrueTypeFont, EmbeddedFont> _fonts = [];
    private readonly Stack<(double X, double Y)> _offsets = new();
    private TransformStack? _transforms;
    private PdfPageWriter? _page;
    private int _clips;
    private double _x;
    private double _y;

    public PdfCanvas(PdfDocumentWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        _writer = writer;
    }

    /// <exception cref="InvalidOperationException">A page is already open.</exception>
    public void BeginPage(double width, double height)
    {
        if (_page is not null)
        {
            throw new InvalidOperationException("A page is already open.");
        }

        _page = _writer.BeginPage(width, height);
    }

    /// <summary>Ends the page, which the writer then writes out (P0 D-06).</summary>
    /// <exception cref="InvalidOperationException">No page is open, or an offset or a transform is still pushed.</exception>
    public void EndPage()
    {
        var page = Page();
        if (_offsets.Count > 0)
        {
            throw new InvalidOperationException($"{_offsets.Count} offsets are still pushed at the end of the page.");
        }

        if (_transforms is { Count: > 0 })
        {
            throw new InvalidOperationException($"{_transforms.Count} transforms are still pushed at the end of the page.");
        }

        if (_clips > 0)
        {
            throw new InvalidOperationException($"{_clips} clips are still pushed at the end of the page.");
        }

        _writer.EndPage(page);
        _page = null;
    }

    public void PushOffset(double x, double y)
    {
        _ = Page();
        _offsets.Push((_x, _y));
        _x += x;
        _y += y;
    }

    /// <exception cref="InvalidOperationException">No offset is pushed.</exception>
    public void PopOffset()
    {
        if (_offsets.Count == 0)
        {
            throw new InvalidOperationException("No offset is pushed.");
        }

        (_x, _y) = _offsets.Pop();
    }

    /// <remarks>
    /// A transform that isn't an identity is a <c>q</c> and one <c>cm</c>. For the pushed matrix (A, B, C, D, E, F), about
    /// the offset, on a page H tall, the <c>cm</c> is A −B −C D (C·H + E) (H − D·H − F): the canvas's flip of y, the
    /// matrix, and the flip back. What follows is written absolute, as ever, and the <c>cm</c> moves it.
    /// </remarks>
    public void PushTransform(Transform transform)
    {
        var page = Page();
        var matrix = (_transforms ??= new()).Push(transform, _x, _y);
        if (!matrix.IsIdentity)
        {
            var height = page.Height;
            page.Content.SaveState().Transform(
                matrix.A, -matrix.B, -matrix.C, matrix.D, matrix.C * height + matrix.E, height - matrix.D * height - matrix.F);
        }
    }

    /// <remarks>Writes <c>Q</c> only for a transform that wrote a <c>q</c>.</remarks>
    /// <exception cref="InvalidOperationException">No transform is pushed.</exception>
    public void PopTransform()
    {
        var page = Page();
        if (!(_transforms ??= new()).Pop().IsIdentity)
        {
            page.Content.RestoreState();
        }
    }

    /// <remarks>
    /// The image fills the box through one <c>cm</c> matrix, which also turns it by its Exif orientation (spec IM-05), in
    /// its own <c>q</c> and <c>Q</c>. (X, Y) is the box's bottom left in PDF space.
    /// </remarks>
    public void DrawImage(RasterImage image, double x, double y, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(image);
        var page = Page();
        var (w, h) = (width, height);
        var left = _x + x;
        var bottom = page.Height - (_y + y) - height;
        var (a, b, c, d, e, f) = image.Orientation switch
        {
            2 => (-w, 0d, 0d, h, left + w, bottom),
            3 => (-w, 0d, 0d, -h, left + w, bottom + h),
            4 => (w, 0d, 0d, -h, left, bottom + h),
            5 => (0d, -h, -w, 0d, left + w, bottom + h),
            6 => (0d, -h, w, 0d, left, bottom + h),
            7 => (0d, h, w, 0d, left, bottom),
            8 => (0d, h, -w, 0d, left + w, bottom),
            _ => (w, 0d, 0d, h, left, bottom),
        };
        page.Content.SaveState().Transform(a, b, c, d, e, f).DrawImage(image, Area(image, width, height)).RestoreState();
    }

    // The points that the image's stored width and height cover on the page: the lengths of its box's sides through the
    // transforms around it, which its orientation swaps (P4 image downsampling spec, DS-01).
    private (double Width, double Height) Area(RasterImage image, double width, double height)
    {
        var map = _transforms?.Current ?? Transform.Identity;
        var across = width * Math.Sqrt((map.A * map.A) + (map.B * map.B));
        var down = height * Math.Sqrt((map.C * map.C) + (map.D * map.D));
        return image.Orientation >= 5 ? (down, across) : (across, down);
    }

    public void FillRectangle(double x, double y, double width, double height, DeviceColor color)
    {
        var page = Page();
        page.Content.SetFillColor(color).Rectangle(_x + x, page.Height - (_y + y) - height, width, height).Fill();
    }

    /// <remarks>The colour, then each point written absolute, as <see cref="FillRectangle"/> writes its corner, then
    /// <c>f</c> (P3.19 plan, ruling 4). A path of no commands writes nothing.</remarks>
    public void FillPath(VectorPath path, DeviceColor color)
    {
        ArgumentNullException.ThrowIfNull(path);
        var page = Page();
        if (path.Commands.Count == 0)
        {
            return;
        }

        page.Content.SetFillColor(color);
        WriteAbsolute(page, path);
        page.Content.Fill();
    }

    /// <remarks>A <c>q</c>, the path written absolute, and <c>W n</c>. A path of no commands clips to a box of no size,
    /// so nothing inside it shows.</remarks>
    public void PushClip(VectorPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var page = Page();
        page.Content.SaveState();
        if (path.Commands.Count == 0)
        {
            page.Content.Rectangle(_x, page.Height - _y, 0, 0);
        }
        else
        {
            WriteAbsolute(page, path);
        }

        page.Content.ClipAndEndPath();
        _clips++;
    }

    /// <remarks>Writes <c>Q</c>.</remarks>
    /// <exception cref="InvalidOperationException">No clip is pushed.</exception>
    public void PopClip()
    {
        var page = Page();
        if (_clips == 0)
        {
            throw new InvalidOperationException("No clip is pushed.");
        }

        _clips--;
        page.Content.RestoreState();
    }

    /// <remarks>
    /// In a <c>q</c> and <c>Q</c>, at the opacity (P3.19 plan, ruling 12). A blur of 0 fills the shape's path, written
    /// absolute. A blur above 0 maps the unit square onto the mask's box, the shape's less its margin on the left and top,
    /// and draws the image of the colour through the mask.
    /// </remarks>
    public void DrawShadow(ShadowShape shape, DeviceColor color, double opacity)
    {
        var page = Page();
        var content = page.Content;
        content.SaveState().SetOpacity(opacity, 1);
        if (shape.Blur == 0)
        {
            content.SetFillColor(color);
            WriteAbsolute(page, RoundedBox.Path(shape.X, shape.Y, shape.Width, shape.Height, CornerRadii.Uniform(shape.Radius)));
            content.Fill();
        }
        else
        {
            var mask = new ShadowMask(shape.Width, shape.Height, shape.Radius, shape.Blur);
            var width = mask.PixelWidth / mask.Density;
            var height = mask.PixelHeight / mask.Density;
            var left = _x + shape.X - mask.Margin;
            var top = _y + shape.Y - mask.Margin;
            content.Transform(width, 0, 0, height, left, page.Height - top - height).DrawShadow(mask, color);
        }

        content.RestoreState();
    }

    // A path in points from the offset, y downward, written in PDF space, where y is the page height minus the canvas's.
    private void WriteAbsolute(PdfPageWriter page, VectorPath path)
    {
        var content = page.Content;
        var height = page.Height;
        foreach (var command in path.Commands)
        {
            _ = command.Kind switch
            {
                PathCommandKind.MoveTo => content.MoveTo(_x + command.X1, height - (_y + command.Y1)),
                PathCommandKind.LineTo => content.LineTo(_x + command.X1, height - (_y + command.Y1)),
                PathCommandKind.CurveTo => content.CurveTo(
                    _x + command.X1,
                    height - (_y + command.Y1),
                    _x + command.X2,
                    height - (_y + command.Y2),
                    _x + command.X3,
                    height - (_y + command.Y3)),
                _ => content.ClosePath(),
            };
        }
    }

    /// <remarks>
    /// Each glyph run is one text object: its colour, its font and size, one text matrix at the run's start on the
    /// baseline, and its glyphs with their extra advances (T-13). Each glyph's CID comes from its embedded font (F-07),
    /// by its character, or a ligature's by its letters (KL-02), and each font is embedded on first use.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="paints"/> doesn't hold a paint for every span.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="firstRun"/> is negative, or <paramref name="endRun"/> is
    /// less than it.</exception>
    public void DrawTextLine(TextLayout layout, int lineIndex, double x, double y, IReadOnlyList<SpanPaint> paints, int firstRun = 0, int endRun = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(paints);
        ArgumentOutOfRangeException.ThrowIfNegative(firstRun);
        ArgumentOutOfRangeException.ThrowIfLessThan(endRun, firstRun);
        var spans = layout.Source.Source.Spans;
        if (paints.Count != spans.Count)
        {
            throw new ArgumentException($"The paragraph has {spans.Count} spans, and {paints.Count} paints were given.", nameof(paints));
        }

        var page = Page();
        var line = layout.Lines[lineIndex];
        var end = Math.Min(endRun, line.Runs.Count);
        for (var r = firstRun; r < end; r++)
        {
            var run = line.Runs[r];
            if (run.Glyphs.Count == 0)
            {
                continue;
            }

            var style = spans[run.SpanIndex].Style;
            var font = Embed(style.Fonts[run.FontIndex]);
            var cids = new ushort[run.Glyphs.Count];
            var extras = new double[run.Glyphs.Count];
            for (var i = 0; i < cids.Length; i++)
            {
                var glyph = run.Glyphs[i];
                cids[i] = glyph.Ligature == 0
                    ? font.Encode(glyph.GlyphId, glyph.CodePoint)
                    : font.Encode(glyph.GlyphId, layout.Source.LigatureText(glyph.Ligature));
                extras[i] = run.Glyphs[i].ExtraAdvance;
            }

            page.Content.SetFillColor(paints[run.SpanIndex].Text)
                .BeginText()
                .SetFont(font, style.GlyphSize)
                .SetTextMatrix(1, 0, 0, 1, _x + x + run.X, page.Height - (_y + y + line.Baseline - style.Shift))
                .ShowGlyphs(cids, extras)
                .EndText();
        }

        if (endRun < line.Runs.Count)
        {
            return;
        }

        foreach (var decoration in line.Decorations)
        {
            var paint = paints[decoration.SpanIndex];
            DrawDecoration(decoration, x, y, decoration.Kind == DecorationKind.Underline ? paint.Underline : paint.Strikethrough);
        }
    }

    // A decoration in its style (SP-03; P3.13 plan, ruling 6), from its rectangle: a solid line is the rectangle, a
    // double one two of them, and a dotted, dashed or wavy one a stroke of its thickness along its centre. A negative
    // thickness, from a font's post table, gives the other styles the same rectangle, from its top (the final review).
    private void DrawDecoration(TextDecoration decoration, double x, double y, DeviceColor color)
    {
        var (left, top, width, thickness) = (x + decoration.X, y + decoration.Top, decoration.Width, decoration.Thickness);
        if (thickness < 0 && decoration.Style != TextLineStyle.Solid)
        {
            (top, thickness) = (top + thickness, -thickness);
        }

        switch (decoration.Style)
        {
            case TextLineStyle.Double when decoration.Kind == DecorationKind.Underline:
                // The second line is 2t below the first.
                FillRectangle(left, top, width, thickness, color);
                FillRectangle(left, top + 2 * thickness, width, thickness, color);
                break;
            case TextLineStyle.Double:
                // A strikethrough's two lines are t above and t below its single one.
                FillRectangle(left, top - thickness, width, thickness, color);
                FillRectangle(left, top + thickness, width, thickness, color);
                break;
            case TextLineStyle.Dotted or TextLineStyle.Dashed or TextLineStyle.Wavy:
                StrokeDecoration(decoration.Style, left, top, width, thickness, color);
                break;
            default:
                FillRectangle(left, top, width, thickness, color);
                break;
        }
    }

    // A dotted line is round dots 2t apart, from t/2 in, its path ending t past the last dot, so in a gap where every
    // viewer draws that dot; a dashed one is dashes of 3t and gaps of 2t; a wave is a cubic per 3t, rising first, with
    // both controls 4t/3 from the centre, so it peaks t from it, clipped to 2t either side of the centre.
    private void StrokeDecoration(TextLineStyle style, double left, double top, double width, double thickness, DeviceColor color)
    {
        var page = Page();
        var content = page.Content;
        var start = _x + left;
        var centre = page.Height - (_y + top + thickness / 2);
        content.SaveState();
        if (style == TextLineStyle.Wavy)
        {
            content.Rectangle(start, centre - 2 * thickness, width, 4 * thickness).ClipAndEndPath();
        }

        content.SetStrokeColor(color).SetLineWidth(thickness);
        switch (style)
        {
            case TextLineStyle.Dotted:
                var dots = Math.Max(0, Math.Floor((width - thickness) / (2 * thickness)));
                content.SetLineCap(LineCap.Round).SetDash([0, 2 * thickness])
                    .MoveTo(start + thickness / 2, centre)
                    .LineTo(start + thickness / 2 + dots * 2 * thickness + thickness, centre);
                break;
            case TextLineStyle.Dashed:
                content.SetDash([3 * thickness, 2 * thickness]).MoveTo(start, centre).LineTo(start + width, centre);
                break;
            default:
                content.MoveTo(start, centre);
                var half = 3 * thickness;
                var height = 4 * thickness / 3;
                for (var k = 0; k * half < width; k++)
                {
                    var from = start + k * half;
                    var peak = k % 2 == 0 ? centre + height : centre - height;
                    content.CurveTo(from + thickness, peak, from + 2 * thickness, peak, from + half, centre);
                }

                break;
        }

        content.Stroke().RestoreState();
    }

    /// <remarks>The destination's top is in PDF space, where y is the page height minus the canvas's y (LK-04), at the
    /// highest point of the section's box as drawn (TR-01).</remarks>
    public void AddDestination(string name, double x, double y, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(name);
        var page = Page();
        page.AddDestination(name, Top(page, x, y, width, height, Transform.Identity));
    }

    /// <remarks>The writer keeps the open page's index with the format and start, for the catalog's page labels.</remarks>
    public void LabelPages(NumberFormat format, int start)
    {
        _ = Page();
        _writer.LabelPages(format, start);
    }

    /// <remarks>The heading's top is in PDF space, where y is the page height minus the canvas's y (BK-02), at the highest
    /// point of its box as drawn (TR-01).</remarks>
    public void AddHeading(string title, int level, string? section, double x, double y, double width, double height, Transform transform)
    {
        ArgumentNullException.ThrowIfNull(title);
        var page = Page();
        page.AddHeading(title, level, section, Top(page, x, y, width, height, transform));
    }

    /// <remarks>
    /// Untransformed, the area becomes a rectangle in PDF space, its bottom at the page height minus the canvas's y plus its
    /// height (LK-04). Otherwise its corners go through its transform, the offset and the pushed transforms, and its
    /// <c>/Rect</c> is their bounding box. When they make no upright rectangle they are its <c>/QuadPoints</c> too, as
    /// ISO 32000 orders them, counter-clockwise: the rectangle's bottom left, bottom right, top right and top left, or, as
    /// a mirror turns that order around, its bottom left, top left, top right and bottom right (P3.18 plan, ruling 4).
    /// </remarks>
    public void AddLink(double x, double y, double width, double height, LinkTarget target, Transform transform)
    {
        ArgumentNullException.ThrowIfNull(target);
        var page = Page();
        if (width <= 0 || height <= 0)
        {
            return;
        }

        if (TransformStack.Untransformed(_transforms, transform))
        {
            var left = _x + x;
            var top = page.Height - (_y + y);
            page.AddLink(left, top - height, left + width, top, target);
            return;
        }

        var map = TransformStack.Through(_transforms, transform, _x, _y);
        var (bottomLeft, bottomRight) = (map.Apply(x, y + height), map.Apply(x + width, y + height));
        var (topRight, topLeft) = (map.Apply(x + width, y), map.Apply(x, y));
        (double X, double Y)[] corners = map.A * map.D - map.B * map.C < 0
            ? [bottomLeft, topLeft, topRight, bottomRight]
            : [bottomLeft, bottomRight, topRight, topLeft];
        var pdf = corners.Select(corner => (corner.X, Y: page.Height - corner.Y)).ToArray();
        page.AddLink(
            pdf.Min(point => point.X),
            pdf.Min(point => point.Y),
            pdf.Max(point => point.X),
            pdf.Max(point => point.Y),
            target,
            map.IsUpright ? null : [.. pdf.SelectMany(point => new[] { point.X, point.Y })]);
    }

    // The top of a box in PDF space: as today's untransformed, or the highest of its four corners as drawn (TR-01).
    private double Top(PdfPageWriter page, double x, double y, double width, double height, Transform transform) =>
        TransformStack.Untransformed(_transforms, transform)
            ? page.Height - (_y + y)
            : page.Height - TransformStack.Through(_transforms, transform, _x, _y).TopOfBox(x, y, width, height);

    /// <remarks>
    /// The drawing goes in a <c>q</c> and <c>Q</c> of its own (P2.21 plan, ruling 6). One <c>cm</c> maps its unit and its
    /// top-left origin, y downward, onto the page, so its stroke widths and dash lengths scale with it. A clip keeps it in
    /// its box, and each shape and clip gets a <c>q</c> and <c>Q</c> of its own, so nothing carries over to the next.
    /// </remarks>
    public void DrawVector(VectorDrawing drawing, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        var page = Page();
        var content = page.Content;
        content.SaveState()
            .Transform(drawing.Scale, 0, 0, -drawing.Scale, _x + x, page.Height - (_y + y))
            .Rectangle(0, 0, drawing.Width, drawing.Height)
            .ClipAndEndPath();
        DrawItems(content, drawing.Items);
        content.RestoreState();
    }

    // A shape or a clip with no path draws nothing: there is nothing to paint, and nothing inside an empty clip shows.
    private static void DrawItems(ContentStreamBuilder content, IReadOnlyList<VectorItem> items)
    {
        foreach (var item in items)
        {
            switch (item)
            {
                case VectorShape shape when shape.Path.Commands.Count > 0:
                    content.SaveState();
                    DrawShape(content, shape);
                    content.RestoreState();
                    break;
                case VectorClip clip when clip.Path.Commands.Count > 0:
                    content.SaveState();
                    WritePath(content, clip.Path);
                    content.ClipAndEndPath();
                    DrawItems(content, clip.Items);
                    content.RestoreState();
                    break;
            }
        }
    }

    private static void DrawShape(ContentStreamBuilder content, VectorShape shape)
    {
        content.SetOpacity(shape.Fill is null ? 1 : shape.FillOpacity, shape.Stroke is null ? 1 : shape.StrokeOpacity);
        if (shape.Fill is { } fill)
        {
            content.SetFillColor(fill);
        }

        if (shape.Stroke is { } stroke)
        {
            content.SetStrokeColor(stroke).SetLineWidth(shape.StrokeWidth);
            if (shape.Dash.Count > 0)
            {
                content.SetDash([.. shape.Dash]);
            }

            if (shape.Cap != LineCap.Butt)
            {
                content.SetLineCap(shape.Cap);
            }

            if (shape.Join != LineJoin.Miter)
            {
                content.SetLineJoin(shape.Join);
            }
        }

        // B paints fill and stroke as one knockout group, which viewers blend differently under a translucent stroke. Then
        // the fill is painted first and the stroke over it, as VG-03 has it; with an opaque stroke the pixels are the same.
        WritePath(content, shape.Path);
        if (shape.Fill is not null && shape.Stroke is not null && shape.StrokeOpacity < 1)
        {
            content.Fill();
            WritePath(content, shape.Path);
            content.Stroke();
            return;
        }

        _ = (shape.Fill, shape.Stroke) switch
        {
            (not null, not null) => content.FillAndStroke(),
            (not null, null) => content.Fill(),
            _ => content.Stroke(),
        };
    }

    private static void WritePath(ContentStreamBuilder content, VectorPath path)
    {
        foreach (var command in path.Commands)
        {
            _ = command.Kind switch
            {
                PathCommandKind.MoveTo => content.MoveTo(command.X1, command.Y1),
                PathCommandKind.LineTo => content.LineTo(command.X1, command.Y1),
                PathCommandKind.CurveTo => content.CurveTo(command.X1, command.Y1, command.X2, command.Y2, command.X3, command.Y3),
                _ => content.ClosePath(),
            };
        }
    }

    private EmbeddedFont Embed(TrueTypeFont font)
    {
        if (!_fonts.TryGetValue(font, out var embedded))
        {
            embedded = _writer.EmbedFont(font);
            _fonts.Add(font, embedded);
        }

        return embedded;
    }

    private PdfPageWriter Page() => _page ?? throw new InvalidOperationException("No page is open.");
}
