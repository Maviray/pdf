namespace Maviray.Pdf.Drawing;

/// <summary>A link to the section named <paramref name="Name"/>, through its named destination (spec LK-04).</summary>
/// <param name="Name">The section's name, checked when the link was made.</param>
internal sealed record SectionTarget(string Name) : LinkTarget;
