using System.Buffers.Binary;
using Maviray.Pdf.Fuzz;

namespace Maviray.Pdf.Tests.Fonts;

/// <summary>
/// Collections are untrusted input (spec FC-01, FC-02, IM-09): whatever the bytes, listing a file's faces and loading
/// them either work or throw <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>, and a face that
/// loads is what its listing says (P3.26 plan, Task 4). These tests damage a collection of a TrueType face and a CFF
/// face, two of <see cref="DamagedFontTests"/>' fonts, in every way one truncation or one changed byte can, through the
/// font fuzz target, which applies that contract.
/// </summary>
public sealed class DamagedCollectionTests
{
    /// <summary>A collection, at version 1.0, of <see cref="DamagedFontTests"/>' format 4 font and its name-keyed CFF
    /// font.</summary>
    internal static readonly byte[] Collection = new TestCollectionBuilder()
        .Face(DamagedFontTests.FontOf("format 4"))
        .Face(DamagedFontTests.FontOf("cff name-keyed"))
        .Build();

    [Fact]
    public void EveryTruncationThrowsInvalidData()
    {
        var end = EndOfLastTable(Collection);

        for (var length = 0; length < end; length++)
        {
            var file = Collection[..length];
            Assert.Throws<InvalidDataException>(() => FontRegistry.ReadFaces(file));
            Assert.False(FuzzTargets.Run("font", file), $"The font target accepted the first {length} bytes.");
        }

        for (var length = end; length <= Collection.Length; length++)
        {
            Assert.True(FuzzTargets.Run("font", Collection[..length]), $"The font target refused the first {length} bytes.");
        }
    }

    [Fact]
    public void EveryByteChangeKeepsTheContract()
    {
        var escapes = new List<string>();
        for (var offset = 0; offset < Collection.Length; offset++)
        {
            foreach (var value in new byte[] { 0x00, 0x7F, 0x80, 0xFF })
            {
                var file = (byte[])Collection.Clone();
                file[offset] = value;
                try
                {
                    FuzzTargets.Run("font", file);
                }
#pragma warning disable CA1031 // every exception is the finding this test reports
                catch (Exception error)
                {
                    escapes.Add($"byte {offset} = 0x{value:X2}: {error.GetType().Name}: {error.Message}");
                }
#pragma warning restore CA1031
            }
        }

        Assert.True(escapes.Count == 0, $"{escapes.Count} changes escaped. The first: {string.Join(" | ", escapes.Take(5))}");
    }

    // The end of the table that ends last, of every face.
    private static int EndOfLastTable(byte[] file)
    {
        var end = 0;
        var faces = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(8));
        for (var face = 0; face < faces; face++)
        {
            var directory = (int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(12 + (4 * face)));
            var count = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(directory + 4));
            for (var i = 0; i < count; i++)
            {
                var record = file.AsSpan(directory + 12 + (16 * i));
                end = Math.Max(end, (int)(BinaryPrimitives.ReadUInt32BigEndian(record[8..]) + BinaryPrimitives.ReadUInt32BigEndian(record[12..])));
            }
        }

        return end;
    }
}
