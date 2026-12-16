using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>An <c>AspectRatio</c> call.</summary>
internal sealed class AspectRatioNode(double ratio) : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context) => new AspectRatio(ratio, Slot.Build(context));
}
