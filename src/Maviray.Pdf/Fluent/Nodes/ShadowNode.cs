using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// A <c>Shadow</c> call (spec DC-02; P3.19 plan, ruling 8). Its shape is rounded by the <c>CornerRadius</c> call it
/// reaches through any shadows directly inside it, so two nested shadows are both rounded.
/// </summary>
internal sealed class ShadowNode(Color color, double blur, double offsetX, double offsetY, double spread, double opacity) : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context)
    {
        var inside = Slot.Child;
        while (inside is ShadowNode shadow)
        {
            inside = shadow.Slot.Child;
        }

        var radius = inside is CornerRadiusNode corner ? corner.Radius : 0;
        return new Shadow(color.ToRgb(), blur, offsetX, offsetY, spread, opacity, radius, Slot.Build(context));
    }
}
