using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// A <c>Tally</c> call: its content, whose amount counts toward its page's tally (spec CO-06). A tally alone is read by
/// nothing, so it doesn't make its page set run layout passes (P2.16 plan, ruling 7).
/// </summary>
internal sealed class TallyNode(string key, decimal amount) : Node
{
    public ContainerSlot Slot { get; } = new();

    public override Element Build(BuildContext context) => new Tally(Slot.Build(context), key, amount);
}
