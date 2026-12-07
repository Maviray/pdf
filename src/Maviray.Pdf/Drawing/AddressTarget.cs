namespace Maviray.Pdf.Drawing;

/// <summary>A link to a web address, through a <c>URI</c> action (spec LK-02, LK-04).</summary>
/// <param name="Address">The address in ASCII, as <c>LinkAddress.Normalize</c> gives it.</param>
internal sealed record AddressTarget(string Address) : LinkTarget;
