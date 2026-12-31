using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>List</c> call: its items, its markers, and how it is spaced (spec LS-01).</summary>
internal sealed class ListNode : Node
{
    public List<ContainerSlot> Items { get; } = [];

    /// <summary>The marker of every item, or null for numbers.</summary>
    public string? Bullet { get; set; } = "\u2022";

    public NumberFormat Format { get; set; }

    public int Start { get; set; } = 1;

    public double Spacing { get; set; }

    /// <summary>The indent in points, or null for the markers' own.</summary>
    public double? Indent { get; set; }

    public TextStyle MarkerStyle { get; set; } = new();

    public override Element Build(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var markers = new ListMarkers(Bullet, Format, Start, Items.Count, Indent, MarkerStyle, context.Inherited, context.Fonts);
        return new ListElement([.. Items.Select((item, i) => new ListItem(Column.ItemName(i), item.Build(context), markers))], Spacing, markers);
    }
}
