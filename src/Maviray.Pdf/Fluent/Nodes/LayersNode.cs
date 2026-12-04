using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>Layers</c> call: its layers in the order of the calls, and which of them is the main layer.</summary>
internal sealed class LayersNode : Node
{
    public List<ContainerSlot> Items { get; } = [];

    /// <summary>The position of the last <c>Main()</c> call's layer among the items.</summary>
    public int Main { get; set; } = -1;

    /// <summary>How many times <c>Main()</c> was called. The call checks that it is 1 (P2.17 plan, ruling 6).</summary>
    public int MainCount { get; set; }

    public override Element Build(BuildContext context) => new Layers([.. Items.Select(item => item.Build(context))], Main);
}
