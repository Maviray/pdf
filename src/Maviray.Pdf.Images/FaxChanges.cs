namespace Maviray.Pdf.Imaging;

/// <summary>
/// The places where a row of fax data changes its colour, in order: at even numbers of the list to black, and at odd ones to
/// white, as each row starts white. After the last of them the row's width stands <see cref="Beyond"/> times.
/// </summary>
internal static class FaxChanges
{
    /// <summary>How often the width follows the last change, so that no search goes past the list.</summary>
    public const int Beyond = 3;

    /// <summary>
    /// The number of the first change of the row above that is right of a place and is to the colour that this row doesn't
    /// have there, which ITU-T T.6 calls b1. The one after it is b2.
    /// </summary>
    /// <param name="above">The changes of the row above.</param>
    /// <param name="last">What this gave for the place before in the row, or 0. Where the colour is another now, the change
    /// before that one can be right of the place, but none before that.</param>
    /// <param name="at">The place, left of the row's end, or -1 before its first pixel.</param>
    /// <param name="isBlack">Whether this row is black there.</param>
    public static int Next(ReadOnlySpan<int> above, int last, int at, bool isBlack)
    {
        if (isBlack != (last % 2 != 0))
        {
            last += last == 0 ? 1 : -1;
        }

        while (above[last] <= at)
        {
            last += 2;
        }

        return last;
    }
}
