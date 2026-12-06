namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// How two renders of a page differ (spec VR-04): whether they have the same size, how many pixels differ, and the box
/// around those pixels, from the top left, or <see langword="null"/> when none does.
/// </summary>
internal sealed record RenderDifference(bool SameSize, int Pixels, (int X, int Y, int Width, int Height)? Box)
{
    /// <summary>Whether the renders match: the same size, and no pixel that differs.</summary>
    public bool Matches => SameSize && Pixels == 0;
}
