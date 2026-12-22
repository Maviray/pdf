using Maviray.Pdf.Imaging;
using Maviray.Pdf.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Drawing;

/// <summary>
/// What elements draw on (spec L-10), in points, with the origin at the page's top left and y growing downward.
/// </summary>
internal interface ICanvas
{
    /// <summary>Starts a page of <paramref name="width"/> × <paramref name="height"/> points.</summary>
    void BeginPage(double width, double height);

    /// <summary>Ends the page, which then goes to the output. No offset or transform may be pushed.</summary>
    void EndPage();

    /// <summary>Moves the origin by (<paramref name="x"/>, <paramref name="y"/>) until the matching <see cref="PopOffset"/>.
    /// Offsets add up.</summary>
    void PushOffset(double x, double y);

    /// <summary>Undoes the last <see cref="PushOffset"/>.</summary>
    void PopOffset();

    /// <summary>
    /// Draws what follows, until the matching <see cref="PopTransform"/>, through <paramref name="transform"/>, which is
    /// in the canvas's current coordinates with its origin at the current offset (P3.18 plan, ruling 2). Transforms nest:
    /// a later one applies first.
    /// </summary>
    void PushTransform(Transform transform);

    /// <summary>Undoes the last <see cref="PushTransform"/>.</summary>
    void PopTransform();

    /// <summary>Fills a rectangle whose top-left corner is at (<paramref name="x"/>, <paramref name="y"/>).</summary>
    void FillRectangle(double x, double y, double width, double height, DeviceColor color);

    /// <summary>
    /// Fills <paramref name="path"/>, in points from the current offset, y downward, by the nonzero rule (P3.19 plan,
    /// ruling 3).
    /// </summary>
    void FillPath(VectorPath path, DeviceColor color);

    /// <summary>
    /// Clips what follows, until the matching <see cref="PopClip"/>, to <paramref name="path"/>, in points from the current
    /// offset. Link areas, destinations and headings aren't clipped (spec DC-01).
    /// </summary>
    void PushClip(VectorPath path);

    /// <summary>Undoes the last <see cref="PushClip"/>.</summary>
    void PopClip();

    /// <summary>
    /// Draws a shadow's <paramref name="shape"/>, in points from the current offset, in <paramref name="color"/> at
    /// <paramref name="opacity"/>, from 0 to 1 (spec DC-02; P3.19 plan, ruling 3). A blur of 0 is a filled path, and a
    /// blur above 0 an image drawn through its blurred mask. It takes no space, so it doesn't count in a link's area.
    /// </summary>
    void DrawShadow(ShadowShape shape, DeviceColor color, double opacity);

    /// <summary>
    /// Draws line <paramref name="lineIndex"/> of <paramref name="layout"/>, with the paragraph's left edge at
    /// <paramref name="x"/> and the line's top at <paramref name="y"/>: each glyph run on the line's baseline, in its
    /// span's text colour from <paramref name="paints"/>, and each decoration in its style, in its line's colour.
    /// <para>
    /// Only runs <paramref name="firstRun"/> up to <paramref name="endRun"/>, not included, are drawn, all of them by
    /// default, and the decorations only when the range reaches the line's end. A line that holds an inline element is
    /// drawn in parts, the element between them, so its content follows the reading order (IE-01; P3.15's final review,
    /// Important 1).
    /// </para>
    /// </summary>
    void DrawTextLine(TextLayout layout, int lineIndex, double x, double y, IReadOnlyList<SpanPaint> paints, int firstRun = 0, int endRun = int.MaxValue);

    /// <summary>
    /// Draws <paramref name="image"/> in the box whose top-left corner is at (<paramref name="x"/>, <paramref name="y"/>),
    /// <paramref name="width"/> × <paramref name="height"/> as seen, turned by its Exif orientation (spec IM-05).
    /// </summary>
    void DrawImage(RasterImage image, double x, double y, double width, double height);

    /// <summary>
    /// Draws a canvas's recorded <paramref name="drawing"/> with its top-left corner at (<paramref name="x"/>,
    /// <paramref name="y"/>), scaled from its unit to points and clipped to its box (spec VG-02 to VG-04).
    /// </summary>
    void DrawVector(VectorDrawing drawing, double x, double y);

    /// <summary>
    /// Marks a named destination (spec LK-04) on the page: where a link to <paramref name="name"/> scrolls the page to,
    /// the highest point of the section's box at (<paramref name="x"/>, <paramref name="y"/>),
    /// <paramref name="width"/> × <paramref name="height"/>, as drawn (TR-01).
    /// </summary>
    void AddDestination(string name, double x, double y, double width, double height);

    /// <summary>
    /// Makes the area whose top-left corner is at (<paramref name="x"/>, <paramref name="y"/>),
    /// <paramref name="width"/> × <paramref name="height"/>, mapped by <paramref name="transform"/> about the current
    /// offset, a link to <paramref name="target"/> (spec LK-02). An area of no width or no height is left out. Elements
    /// pass <see cref="Transform.Identity"/>; a <see cref="BoundsCanvas"/> passes on the transforms its areas were added in
    /// (P3.18 plan, ruling 2).
    /// </summary>
    void AddLink(double x, double y, double width, double height, LinkTarget target, Transform transform);

    /// <summary>
    /// Marks a heading (spec BK-01) on the page: a bookmark with <paramref name="title"/> at <paramref name="level"/>,
    /// which points at the section named <paramref name="section"/> if there is one, or else at the highest point of the
    /// heading's box at (<paramref name="x"/>, <paramref name="y"/>), <paramref name="width"/> ×
    /// <paramref name="height"/>, mapped by <paramref name="transform"/> as <see cref="AddLink"/> maps an area (TR-01).
    /// </summary>
    void AddHeading(string title, int level, string? section, double x, double y, double width, double height, Transform transform);

    /// <summary>
    /// Labels the open page, and the pages after it, from <paramref name="start"/>, in <paramref name="format"/> (spec
    /// PN-03): where a run of page numbers starts.
    /// </summary>
    void LabelPages(NumberFormat format, int start);
}
