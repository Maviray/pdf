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
    public long Offset => _value;

    /// <summary>The number of the object stream that holds the object.</summary>
    public int StreamNumber => (int)((-2 - _value) / ObjectStreamBuffer.Capacity);

    /// <summary>The object's index in its object stream, from 0.</summary>
    public int Index => (int)((-2 - _value) % ObjectStreamBuffer.Capacity);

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
