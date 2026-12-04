using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>ShowWhen</c> call: its content, shown on the pages its condition picks (spec CO-05).</summary>
internal sealed class ShowWhenNode(Func<PageInfo, bool> condition) : Node
{
    public ContainerSlot Slot { get; } = new();

    /// <summary>Builds the element, and records that the page set uses page information, so it is settled (CO-04).</summary>
    public override Element Build(BuildContext context)
    {
        if (context.Needs is { } needs)
        {
            needs.PageInfo = true;
        }

        return new ShowWhen(Slot.Build(context), condition);
    }
}
