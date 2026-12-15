using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>Rotate</c>, <c>Translate</c>, <c>FlipHorizontal</c> or <c>FlipVertical</c> call: <paramref name="make"/>
/// builds its element around the content.</summary>
internal sealed class DrawnTransformNode(Func<Element, Element> make) : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context) => make(Slot.Build(context));
}
