using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>A <c>TableOfContents</c> call, with its settings (spec TC-01).</summary>
internal sealed class TableOfContentsNode(int levels, double indent, double spacing, IReadOnlyList<TextStyle> styles) : Node
{
    /// <summary>Builds the element in the style where it stands, and records that it lists places, so they are settled (TC-02).</summary>
    public override Element Build(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Needs is { } needs)
        {
            needs.Places = true;
        }

        return new TableOfContentsElement(levels, indent, spacing, styles, context.Inherited, context.Fonts, context.Hyphenation, context.Language);
    }
}
