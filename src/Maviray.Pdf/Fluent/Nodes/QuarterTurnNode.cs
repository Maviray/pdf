using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>TurnLeft</c> or <c>TurnRight</c> call.</summary>
internal sealed class QuarterTurnNode(bool left) : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context) => new QuarterTurn(left, Slot.Build(context));
}
