namespace Maviray.Pdf.Tests.Fonts;

/// <summary>
/// A seekable, read-only stream over bytes, which keeps each read's offset and count in <see cref="Reads"/>, and
/// reports a given length in place of its bytes' (P3.26 plan, ruling 9).
/// </summary>
internal sealed class RecordingStream : Stream
{
    private readonly byte[] _data;
    private readonly long? _length;
    private long _position;

    public RecordingStream(byte[] data, long? length = null)
    {
        _data = data;
        _length = length;
    }

    /// <summary>Each read's offset and the bytes it returned, in order.</summary>
    public List<(long Offset, int Count)> Reads { get; } = [];

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => _length ?? _data.Length;

    public override long Position
    {
        get => _position;
        set => _position = value;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var count = (int)Math.Clamp(_data.Length - _position, 0, buffer.Length);
        Reads.Add((_position, count));
        if (count > 0)
        {
            _data.AsSpan((int)_position, count).CopyTo(buffer);
            _position += count;
        }

        return count;
    }

    public override long Seek(long offset, SeekOrigin origin) => _position = origin switch
    {
        SeekOrigin.Begin => offset,
        SeekOrigin.Current => _position + offset,
        _ => Length + offset,
    };

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
