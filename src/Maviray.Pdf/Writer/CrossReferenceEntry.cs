namespace Maviray.Pdf.Writer;

/// <summary>
/// Where one object of the file is (spec D-05, OS-02): not yet written, at a byte offset at the top level, or at an index
/// in an object stream. It is a single <see cref="long"/>, as the offset alone was, so the writer keeps no more memory per
/// object with object streams on.
/// </summary>
internal readonly struct CrossReferenceEntry
{
    // -1 is unwritten, 0 or more an offset, and below -1 an object stream's number and an index in it.
    private readonly long _value;

    private CrossReferenceEntry(long value) => _value = value;

    public static CrossReferenceEntry Unwritten => new(-1);

    public bool IsWritten => _value != -1;

    public bool IsInObjectStream => _value < -1;

    /// <summary>The byte offset of an object at the top level.</summary>
    /// <exception cref="InvalidOperationException">The object is unwritten, or in an object stream.</exception>
    public long Offset => _value >= 0
        ? _value
        : throw new InvalidOperationException("The object isn't written at the top level, so it has no offset.");

    /// <summary>The number of the object stream that holds the object.</summary>
    /// <exception cref="InvalidOperationException">The object is unwritten, or at the top level.</exception>
    public int StreamNumber => (int)((-2 - PackedInObjectStream) / ObjectStreamBuffer.Capacity);

    /// <summary>The object's index in its object stream, from 0.</summary>
    /// <exception cref="InvalidOperationException">The object is unwritten, or at the top level.</exception>
    public int Index => (int)((-2 - PackedInObjectStream) % ObjectStreamBuffer.Capacity);

    private long PackedInObjectStream => IsInObjectStream
        ? _value
        : throw new InvalidOperationException("The object isn't in an object stream.");

    public static CrossReferenceEntry AtOffset(long offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        return new CrossReferenceEntry(offset);
    }

    public static CrossReferenceEntry InObjectStream(int streamNumber, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(streamNumber);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, ObjectStreamBuffer.Capacity);
        return new CrossReferenceEntry(-2 - (((long)streamNumber * ObjectStreamBuffer.Capacity) + index));
    }
}
