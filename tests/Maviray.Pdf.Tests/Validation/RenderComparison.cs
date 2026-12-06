namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Compares two renders of a page (spec VR-04; P2.22 plan, ruling 2). A pixel differs when any channel differs by more
/// than <see cref="Threshold"/> levels. Renders of different sizes never match.
/// </summary>
internal static class RenderComparison
{
    /// <summary>
    /// The largest change in a channel that still counts as the same pixel. Renders of one file by one binary are
    /// identical, so this only absorbs noise no reader would see; every change VR-04 lists moves some pixel far more.
    /// </summary>
    public const int Threshold = 8;

    public static RenderDifference Compare(PpmImage approved, PpmImage actual)
    {
        ArgumentNullException.ThrowIfNull(approved);
        ArgumentNullException.ThrowIfNull(actual);

        if (approved.Width != actual.Width || approved.Height != actual.Height)
        {
            return new RenderDifference(false, 0, null);
        }

        var pixels = 0;
        var (left, top, right, bottom) = (int.MaxValue, int.MaxValue, -1, -1);
        for (var y = 0; y < approved.Height; y++)
        {
            for (var x = 0; x < approved.Width; x++)
            {
                if (Differs(approved.GetPixel(x, y), actual.GetPixel(x, y)))
                {
                    pixels++;
                    (left, top) = (Math.Min(left, x), Math.Min(top, y));
                    (right, bottom) = (Math.Max(right, x), Math.Max(bottom, y));
                }
            }
        }

        return new RenderDifference(true, pixels, pixels == 0 ? null : (left, top, right - left + 1, bottom - top + 1));
    }

    /// <summary>Whether the two pixels differ by more than <see cref="Threshold"/> levels in any channel.</summary>
    public static bool Differs((byte R, byte G, byte B) first, (byte R, byte G, byte B) second) =>
        Math.Abs(first.R - second.R) > Threshold || Math.Abs(first.G - second.G) > Threshold || Math.Abs(first.B - second.B) > Threshold;
}
