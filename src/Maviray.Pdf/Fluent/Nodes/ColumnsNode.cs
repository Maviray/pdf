using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>Columns</c> call: the number of columns, and the gap between two in points.</summary>
internal sealed class ColumnsNode(int count, double gap) : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context) => new Columns(count, gap, Slot.Build(context));
}
