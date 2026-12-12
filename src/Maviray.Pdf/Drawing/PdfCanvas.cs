using Maviray.Pdf.Fonts;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// The canvas of the render pass (spec L-10). It maps the canvas, with its origin at the page's top left and y growing
/// downward, onto the page's <see cref="ContentStreamBuilder"/>, where y becomes the page height minus y. The offsets
/// are kept here and every position is written absolute, so the content stream needs no saved graphics state.
/// </summary>
internal sealed class PdfCanvas : ICanvas
{
    private readonly PdfDocumentWriter _writer;
    private readonly Dictionary<TrueTypeFont, EmbeddedFont> _fonts = [];
    private readonly Stack<(double X, double Y)> _offsets = new();
    private PdfPageWriter? _page;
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
    /// <exception cref="InvalidOperationException">No page is open, or an offset is still pushed.</exception>
    public void EndPage()
    {
        var page = Page();
        if (_offsets.Count > 0)
        {
            throw new InvalidOperationException($"{_offsets.Count} offsets are still pushed at the end of the page.");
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
        page.Content.SaveState().Transform(a, b, c, d, e, f).DrawImage(image).RestoreState();
    }

    public void FillRectangle(double x, double y, double width, double height, RgbColor color)
    {
        var page = Page();
        page.Content.SetFillColor(color).Rectangle(_x + x, page.Height - (_y + y) - height, width, height).Fill();
    }

    /// <remarks>
    /// Each glyph run is one text object: its colour, its font and size, one text matrix at the run's start on the
    /// baseline, and its glyphs with their extra advances (T-13). Each glyph's CID comes from its embedded font (F-07),
    /// by its character, or a ligature's by its letters (KL-02), and each font is embedded on first use.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="spanColors"/> doesn't hold a colour for every span.</exception>
    public void DrawTextLine(TextLayout layout, int lineIndex, double x, double y, IReadOnlyList<RgbColor> spanColors)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(spanColors);
        var spans = layout.Source.Source.Spans;
        if (spanColors.Count != spans.Count)
        {
            throw new ArgumentException($"The paragraph has {spans.Count} spans, and {spanColors.Count} colours were given.", nameof(spanColors));
        }

        var page = Page();
        var line = layout.Lines[lineIndex];
        foreach (var run in line.Runs)
        {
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

            page.Content.SetFillColor(spanColors[run.SpanIndex])
                .BeginText()
                .SetFont(font, style.GlyphSize)
                .SetTextMatrix(1, 0, 0, 1, _x + x + run.X, page.Height - (_y + y + line.Baseline - style.Shift))
                .ShowGlyphs(cids, extras)
                .EndText();
        }

        foreach (var decoration in line.Decorations)
        {
            FillRectangle(x + decoration.X, y + decoration.Top, decoration.Width, decoration.Thickness, spanColors[decoration.SpanIndex]);
        }
    }

    /// <remarks>The destination's top is in PDF space, where y is the page height minus the canvas's y (LK-04).</remarks>
    public void AddDestination(string name, double y)
    {
        ArgumentNullException.ThrowIfNull(name);
        var page = Page();
        page.AddDestination(name, page.Height - (_y + y));
    }

    /// <remarks>The writer keeps the open page's index with the format and start, for the catalog's page labels.</remarks>
    public void LabelPages(NumberFormat format, int start)
    {
        _ = Page();
        _writer.LabelPages(format, start);
    }

    /// <remarks>The heading's top is in PDF space, where y is the page height minus the canvas's y (BK-02).</remarks>
    public void AddHeading(string title, int level, string? section, double y)
    {
        ArgumentNullException.ThrowIfNull(title);
        var page = Page();
        page.AddHeading(title, level, section, page.Height - (_y + y));
    }

    /// <remarks>The area becomes a rectangle in PDF space, its bottom at the page height minus the canvas's y plus its
    /// height (LK-04).</remarks>
    public void AddLink(double x, double y, double width, double height, LinkTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var page = Page();
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var left = _x + x;
        var top = page.Height - (_y + y);
        page.AddLink(left, top - height, left + width, top, target);
    }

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
