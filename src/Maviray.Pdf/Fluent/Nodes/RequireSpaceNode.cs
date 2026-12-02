using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>RequireSpace</c> call: its content, and the height in points it requires before it (TB-07).</summary>
internal sealed class RequireSpaceNode(double height) : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context) => new RequireSpace(height, Slot.Build(context));
}
