namespace Maviray.Pdf.Imaging;

/// <summary>What to do with a PNG row, unfiltered, of pass <paramref name="pass"/> (0 for a non-interlaced image).</summary>
internal delegate void RowAction(int pass, int row, ReadOnlySpan<byte> unfilteredRow);
