using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// A <c>Heading</c> call: its content, marked with a title and a level (spec BK-01). Chained with <c>Section</c>, in
/// either order, it takes the section's name, so its bookmark points at the section's named destination.
/// </summary>
internal sealed class HeadingNode(string title, int level) : Node
{
    public ContainerSlot Slot { get; } = new();

    /// <summary>The name of the section chained with it, or null.</summary>
    public string? Section { get; set; }

    public override Element Build(BuildContext context) => new HeadingElement(Slot.Build(context), title, level, Section);
}
