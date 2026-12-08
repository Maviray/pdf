using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// A <c>Section</c> call: its content, at a named place (spec LK-01). It claims its name when the tree is built. A second
/// section of the name throws there; in a page component, whose content is built while the document is laid out, it
/// builds an element that throws when it is first measured (P3.6 plan, ruling 4).
/// </summary>
internal sealed class SectionNode(string name) : Node
{
    public ContainerSlot Slot { get; } = new();

    /// <summary>The section's name.</summary>
    public string Name => name;

    /// <exception cref="ArgumentException">Another section outside a page component has the name.</exception>
    public override Element Build(BuildContext context)
    {
        // A page component's composition claims each name once too: a second section of it there is a duplicate.
        var claimed = (context.Sections?.Claim(name, context.Owner) ?? true) && (context.Composed?.Add(name) ?? true);
        if (!claimed && context.Owner is null)
        {
            throw new ArgumentException($"Two sections are named '{name}': a section's name can be used once in a document.");
        }

        // BK-01: a heading chained inside it points at the section (P3.7 plan, ruling 4).
        if (Slot.Child is HeadingNode heading)
        {
            heading.Section = name;
        }

        return new SectionElement(Slot.Build(context), name, duplicate: !claimed);
    }
}
