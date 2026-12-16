using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// A <c>CornerRadius</c> call (spec DC-01; P3.19 plan, ruling 7). It rounds the chain of <c>Border</c> and
/// <c>Background</c> calls directly inside it, each in the slot of the one before, and the chain's last clips its
/// content. A radius of 0 builds only its content, so it writes nothing.
/// </summary>
internal sealed class CornerRadiusNode(double radius) : Node
{
    public double Radius => radius;

    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context)
    {
        if (radius == 0)
        {
            return Slot.Build(context);
        }

        var chain = new List<Node>();
        for (var node = Slot.Child; node is BorderNode or BackgroundNode; node = SlotOf(node).Child)
        {
            chain.Add(node);
        }

        var built = chain.Count == 0 ? Slot.Build(context) : SlotOf(chain[^1]).Build(context);
        for (var i = chain.Count - 1; i >= 0; i--)
        {
            var (left, top, right, bottom) = BandsBefore(chain, i);
            var rounding = new Rounding(radius, left, top, right, bottom, Clips: i == chain.Count - 1);
            built = chain[i] switch
            {
                BorderNode border => border.Build(built, rounding),
                _ => ((BackgroundNode)chain[i]).Build(built, rounding),
            };
        }

        return new CornerRadius(radius, clips: chain.Count == 0, built);
    }

    private static ContainerSlot SlotOf(Node node) => node is BorderNode border ? border.Slot : ((BackgroundNode)node).Slot;

    /// <summary>The widths of the chain's borders before <paramref name="index"/>, on each side.</summary>
    private static (double Left, double Top, double Right, double Bottom) BandsBefore(List<Node> chain, int index)
    {
        double left = 0, top = 0, right = 0, bottom = 0;
        foreach (var border in chain.Take(index).OfType<BorderNode>())
        {
            left += border.Left;
            top += border.Top;
            right += border.Right;
            bottom += border.Bottom;
        }

        return (left, top, right, bottom);
    }
}
