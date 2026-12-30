using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>The bits of a WebP's lossless data (RFC 9649, section 3.2), the lowest of each byte first.</summary>
internal sealed class Vp8lBitReader(ReadOnlyMemory<byte> data)
{
    private ulong _held;
    private int _count;
    private int _position;

    /// <summary>The next <paramref name="count"/> bits, up to 32, the first lowest, without taking them. Past the end they
    /// are 0.</summary>
    public uint Peek(int count)
    {
        if (_count < count)
        {
            Fill();
        }

        return (uint)(_held & ((1UL << count) - 1));
    }

    /// <summary>Takes bits that <see cref="Peek"/> has shown.</summary>
    /// <exception cref="InvalidDataException">The data ends before them.</exception>
    public void Take(int count)
    {
        if (count > _count)
        {
            throw WebPFile.EndsEarly();
        }

        _held >>= count;
        _count -= count;
    }

    /// <summary>Takes the next <paramref name="count"/> bits, up to 31.</summary>
    /// <exception cref="InvalidDataException">The data ends before them.</exception>
    public int Read(int count)
    {
        var bits = Peek(count);
        Take(count);
        return (int)bits;
    }

    // At least 32 bits, unless the data ends.
    private void Fill()
    {
        var rest = data.Span[_position..];
        if (rest.Length >= 4)
        {
            _held |= (ulong)BinaryPrimitives.ReadUInt32LittleEndian(rest) << _count;
            _count += 32;
            _position += 4;
            return;
        }

        foreach (var value in rest)
        {
            _held |= (ulong)value << _count;
            _count += 8;
        }

        _position += rest.Length;
    }
}
