using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>Link</c> or <c>Hyperlink</c> call: its content, whose area leads to <paramref name="target"/> (spec LK-02).</summary>
internal sealed class LinkNode(LinkTarget target) : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context) => new LinkElement(Slot.Build(context), target);
}
