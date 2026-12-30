using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Maviray.Pdf.Imaging;

/// <summary>A TIFF's data in Deflate (Adobe's TIFF Technical Notes): each strip a zlib stream.</summary>
internal sealed class TiffInflatedData(string segmentName) : TiffData(segmentName)
{
    private ZLibStream? _inflater;

    public override void Read(Span<byte> bytes)
    {
        while (!bytes.IsEmpty)
        {
            var count = Inflate(bytes);
            bytes = count == 0 ? throw EndsEarly() : bytes[count..];
        }
    }

    // Reaching the end of the stream checks its sum. One that is missing, or a stream that goes on, takes nothing from the
    // picture (P4.13 plan, ruling 8).
    public override void End()
    {
        Span<byte> next = stackalloc byte[1];
        _ = Inflate(next);
    }

    protected override void Start(ReadOnlyMemory<byte> data)
    {
        _inflater?.Dispose();
        var bytes = MemoryMarshal.TryGetArray(data, out var segment)
            ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, writable: false)
            : new MemoryStream(data.ToArray(), writable: false);
        _inflater = new ZLibStream(bytes, CompressionMode.Decompress);
    }

    protected override void Dispose(bool disposing)
    {
        _inflater?.Dispose();
        base.Dispose(disposing);
    }

    // zlib's errors, any exception of the inflater over its memory stream, are the data's damage.
    private int Inflate(Span<byte> bytes)
    {
        try
        {
            return _inflater!.Read(bytes);
        }
        catch (Exception error) when (error is InvalidDataException or IOException)
        {
            throw Damaged("isn't zlib data");
        }
    }
}
