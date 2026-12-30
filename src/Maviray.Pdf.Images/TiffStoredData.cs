namespace Maviray.Pdf.Imaging;

/// <summary>A TIFF's data without compression.</summary>
internal sealed class TiffStoredData(string segmentName) : TiffData(segmentName)
{
    private ReadOnlyMemory<byte> _data;

    public override void Read(Span<byte> bytes)
    {
        if (_data.Length < bytes.Length)
        {
            throw EndsEarly();
        }

        _data.Span[..bytes.Length].CopyTo(bytes);
        _data = _data[bytes.Length..];
    }

    protected override void Start(ReadOnlyMemory<byte> data) => _data = data;
}
