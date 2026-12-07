using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// A <c>Heading</c> call: its content, marked with a title and a level (spec BK-01). Chained with <c>Section</c>, in
/// either order, it takes the section's name, so its bookmark points at the section's named destination. In a page
/// component, whose content is built again for every page, it is the same heading by the component's owner, its title
/// and its level (P3.7 plan, rulings 2 and 4).
/// </summary>
internal sealed class HeadingNode(string title, int level) : Node
{
    public ContainerSlot Slot { get; } = new();

    /// <summary>The name of the section chained with it, or null.</summary>
    public string? Section { get; set; }

    public override Element Build(BuildContext context)
    {
        var section = Section ?? (Slot.Child as SectionNode)?.Name;
        object? identity = context.Owner is { } owner ? (owner, title, level) : null;
        return new HeadingElement(Slot.Build(context), title, level, section, identity);
    }
}
