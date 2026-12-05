using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A canvas, whose drawing was recorded at the call (spec VG-04).</summary>
internal sealed class CanvasNode(VectorDrawing drawing) : Node
{
    public override Element Build(BuildContext context) => new CanvasElement(drawing);
}
