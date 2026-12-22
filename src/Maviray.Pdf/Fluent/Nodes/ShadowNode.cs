using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// A <c>Shadow</c> call (spec DC-02; P3.19 plan, ruling 8). Its shape is rounded by the <c>CornerRadius</c> call it
/// reaches through any shadows directly inside it, so two nested shadows are both rounded. Its box stretches as the
/// <c>Border</c> or <c>Background</c> it reaches through them and that <c>CornerRadius</c> does (P3.19 review).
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

        var radius = 0.0;
        if (inside is CornerRadiusNode corner)
        {
            radius = corner.Radius;
            inside = corner.Slot.Child;
        }

        var stretch = inside switch
        {
            BorderNode border => border.Stretch,
            BackgroundNode background => background.Stretch,
            _ => true,
        };
        return new Shadow(color.ToDevice(), blur, offsetX, offsetY, spread, opacity, radius, Slot.Build(context), stretch);
    }
}
