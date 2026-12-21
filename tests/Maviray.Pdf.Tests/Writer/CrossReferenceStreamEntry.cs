namespace Maviray.Pdf.Tests.Writer;

/// <summary>
/// One entry of a cross-reference stream, as read back by <see cref="ObjectStreamFile"/> (spec OS-02): its type, then
/// its second and third fields. Type 0 is the free entry, type 1 an object at an offset, type 2 an object at an index in
/// an object stream.
/// </summary>
internal readonly record struct CrossReferenceStreamEntry(int Type, long Field2, int Field3);
