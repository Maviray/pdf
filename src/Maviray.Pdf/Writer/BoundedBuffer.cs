namespace Maviray.Pdf.Writer;

/// <summary>
/// A stream that keeps what is written to it while that is at most <paramref name="most"/> bytes in all, and drops it once it
/// is more. So a compressed copy can be made to see whether it is short enough, without holding one that isn't.
/// </summary>
/// <param name="most">The most bytes it keeps. It takes room for them at the first write.</param>
internal sealed class BoundedBuffer(int most) : Stream
{
    private byte[]? _bytes;

    /// <summary>How many bytes were written, kept or not.</summary>
    public long Written { get; private set; }

    /// <summary>Whether that is more than the most, so nothing is kept.</summary>
    public bool IsOver => Written > most;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>What was written after the first <paramref name="start"/> bytes, while the buffer isn't over.</summary>
    /// <exception cref="InvalidOperationException"><see cref="IsOver"/>.</exception>
    public ReadOnlyMemory<byte> From(long start) => IsOver
        ? throw new InvalidOperationException("The buffer kept nothing: more was written than it keeps.")
        : _bytes.AsMemory((int)start, (int)(Written - start));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        var start = Written;
        Written += buffer.Length;
        if (IsOver)
        {
            _bytes = null;
            return;
        }

        _bytes ??= new byte[most];
        buffer.CopyTo(_bytes.AsSpan((int)start));
    }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
