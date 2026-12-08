using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// A page component's place (spec CO-03). It builds an element that composes the component into a fresh container for
/// each page, with the build context where it stands: its text style, and the document's list of images for the PDF/A
/// check (P2.15 plan, ruling 8).
/// </summary>
internal sealed class PageComponentNode(IPageComponent component) : Node
{
    /// <summary>Builds the element, and records that the page set uses page information, so it is settled (CO-04).</summary>
    public override Element Build(BuildContext context)
    {
        if (context.Needs is { } needs)
        {
            needs.PageInfo = true;
        }

        // One owner for this place, so its sections, composed again for each page, are the same sections (LK-01). A page
        // component inside another is built again each time the outer one composes, so it keeps the outer one's owner
        // (P3.6 review, Important 2).
        var owned = context.Owner is null ? context with { Owner = new object() } : context;
        return new PageComponent(info =>
        {
            var slot = new ContainerSlot();
            component.Compose(slot, info);
            return slot.Build(owned with { Composed = new HashSet<string>(StringComparer.Ordinal) });
        });
    }
}
