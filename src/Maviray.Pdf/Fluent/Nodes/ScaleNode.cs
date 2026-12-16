using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>Scale</c> call.</summary>
internal sealed class ScaleNode(double x, double y) : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context) => new ScaleElement(x, y, Slot.Build(context));
}
