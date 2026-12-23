using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>Background</c> call.</summary>
internal sealed class BackgroundNode(Color color, bool stretch) : Node
{
    public ContainerSlot Slot { get; } = new();

    public bool Stretch => stretch;

    public override Element Build(BuildContext context) => Build(Slot.Build(context), null);

    /// <summary>The background around <paramref name="child"/>, rounded in a <c>CornerRadius</c> chain (P3.19 plan, ruling 7).</summary>
    public Element Build(Element child, Rounding? rounding) => new Background(color.ToDevice(), child, stretch, rounding);
}
