namespace Maviray.Pdf.Imaging;

/// <summary>What the header of a scan says (T.81, B.2.3), with the restart interval that stands at it.</summary>
/// <param name="Number">Its number in the file, from 1.</param>
/// <param name="Components">Its components, their tables set.</param>
/// <param name="Interval">The MCUs from one restart marker to the next, or 0 without them.</param>
/// <param name="Progressive">Whether it sends the band and the bits below. A sequential scan sends whole blocks.</param>
/// <param name="First">The zigzag position of the first coefficient it sends (Ss).</param>
/// <param name="Last">The zigzag position of the last (Se).</param>
/// <param name="High">The low bits that the scan before left out, or 0 for the coefficients' first scan (Ah).</param>
/// <param name="Low">The low bits that it leaves out (Al).</param>
internal sealed record JpegScan(int Number, JpegComponent[] Components, int Interval, bool Progressive, int First, int Last, int High, int Low);
