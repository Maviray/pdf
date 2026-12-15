using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>ShrinkToFit</c> call.</summary>
internal sealed class ShrinkToFitNode : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context) => new ShrinkToFit(Slot.Build(context));
}
