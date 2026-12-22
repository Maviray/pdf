using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>Border</c> call, on all sides or one.</summary>
internal sealed class BorderNode(double left, double top, double right, double bottom, Color color, bool stretch) : Node
{
    public ContainerSlot Slot { get; } = new();

    public double Left => left;

    public double Top => top;

    public double Right => right;

    public double Bottom => bottom;

    public bool Stretch => stretch;

    public override Element Build(BuildContext context) => Build(Slot.Build(context), null);

    /// <summary>The border around <paramref name="child"/>, rounded in a <c>CornerRadius</c> chain (P3.19 plan, ruling 7).</summary>
    public Element Build(Element child, Rounding? rounding) => new Border(left, top, right, bottom, color.ToDevice(), child, stretch, rounding);
}
