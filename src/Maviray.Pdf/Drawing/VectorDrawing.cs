namespace Maviray.Pdf.Drawing;

/// <summary>
/// What a <c>Canvas</c> records at the call (spec VG-04): its size in its own unit, the points in one unit, and its items in
/// call order. It is drawn clipped to its box.
/// </summary>
internal sealed record VectorDrawing(double Width, double Height, double Scale, IReadOnlyList<VectorItem> Items);
