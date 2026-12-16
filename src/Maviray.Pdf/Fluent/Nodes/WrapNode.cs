using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>Wrap</c> call: its items, its spacings and its alignments (P3.22 plan, ruling 8).</summary>
internal sealed class WrapNode : Node
{
    public List<ContainerSlot> Items { get; } = [];

    public double Horizontal { get; set; }

    public double Vertical { get; set; }

    public TextAlignment Alignment { get; set; } = TextAlignment.Left;

    public VerticalAlignment ItemAlignment { get; set; } = VerticalAlignment.Top;

    public override Element Build(BuildContext context) =>
        new Wrap([.. Items.Select(item => item.Build(context))], Horizontal, Vertical, Alignment, ItemAlignment);
}
