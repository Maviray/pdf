using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>KeepTogether</c> call: its content, kept together (TB-07).</summary>
internal sealed class KeepTogetherNode : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context) => new KeepTogether(Slot.Build(context));
}
