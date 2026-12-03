namespace Maviray.Pdf.Imaging;

/// <summary>
/// The seven passes of PNG's Adam7 interlacing, counted from 0: each pass's first row and column, and its steps.
/// </summary>
internal static class Adam7
{
    public const int Passes = 7;

    private static ReadOnlySpan<byte> FirstRows => [0, 0, 4, 0, 2, 0, 1];

    private static ReadOnlySpan<byte> FirstColumns => [0, 4, 0, 2, 0, 1, 0];

    private static ReadOnlySpan<byte> RowSteps => [8, 8, 8, 4, 4, 2, 2];

    private static ReadOnlySpan<byte> ColumnSteps => [8, 8, 4, 4, 2, 2, 1];

    public static int FirstRow(int pass) => FirstRows[pass];

    public static int FirstColumn(int pass) => FirstColumns[pass];

    public static int RowStep(int pass) => RowSteps[pass];

    public static int ColumnStep(int pass) => ColumnSteps[pass];

    /// <summary>The size of <paramref name="pass"/> of an image of <paramref name="width"/> × <paramref name="height"/>,
    /// which is empty in either axis for a small image.</summary>
    public static (int Width, int Height) PassSize(int pass, int width, int height) => (
        Math.Max(0, (int)(((long)width - FirstColumns[pass] + ColumnSteps[pass] - 1) / ColumnSteps[pass])),
        Math.Max(0, (int)(((long)height - FirstRows[pass] + RowSteps[pass] - 1) / RowSteps[pass])));
}
