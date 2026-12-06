namespace Maviray.Pdf.Drawing;

/// <summary>A recorded path: moves, lines, cubic curves and closes only, so arcs and ellipses are already curves.</summary>
internal sealed record VectorPath(IReadOnlyList<PathCommand> Commands);
