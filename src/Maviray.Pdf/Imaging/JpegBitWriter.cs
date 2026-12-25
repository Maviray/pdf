namespace Maviray.Pdf.Imaging;

/// <summary>
/// Writes a scan's entropy-coded bits, as <see cref="JpegBitReader"/> reads them: with a zero byte stuffed after each
/// <c>FF</c>, and its last byte filled up with ones (T.81, B.1.1.5).
/// </summary>
internal sealed class JpegBitWriter(Stream file)
{
    // The bits not written yet are the lowest _count, fewer than 8 between calls.
    private ulong _bits;
    private int _count;

    /// <summary>Writes the lowest <paramref name="count"/> bits of <paramref name="bits"/>, at most 32; the rest are 0.</summary>
    public void Write(uint bits, int count)
    {
        _bits = (_bits << count) | bits;
        _count += count;
        while (_count >= 8)
        {
            _count -= 8;
            var next = (byte)(_bits >> _count);
            file.WriteByte(next);
            if (next == 0xFF)
            {
                file.WriteByte(0);
            }
        }
    }

    /// <summary>Ends the scan's data at a whole byte.</summary>
    public void Fill()
    {
        if (_count > 0)
        {
            var missing = 8 - _count;
            Write((1u << missing) - 1, missing);
        }
    }
}
