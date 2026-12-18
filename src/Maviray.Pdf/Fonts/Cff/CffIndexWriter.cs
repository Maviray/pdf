namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// Writes a CFF INDEX (spec CF-03; P3.25 plan, ruling 4): the count, then, unless it is 0, the smallest offset size from
/// 1 to 4 that holds the last offset, count + 1 offsets from 1, and the items.
/// </summary>
internal static class CffIndexWriter
{
    /// <summary>The INDEX of <paramref name="items"/>, at most 65,535 of them, in order.</summary>
    public static byte[] Write(IReadOnlyList<byte[]> items)
    {
        var bytes = new byte[LengthOf(items)];
        Write(items, bytes);
        return bytes;
    }

    /// <summary>
    /// Writes the INDEX of <paramref name="items"/> at the start of <paramref name="destination"/>, which holds at least
    /// <see cref="LengthOf"/> bytes, and returns its length.
    /// </summary>
    public static int Write(IReadOnlyList<byte[]> items, Span<byte> destination)
    {
        destination[0] = (byte)(items.Count >> 8);
        destination[1] = (byte)items.Count;
        if (items.Count == 0)
        {
            return 2;
        }

        var offSize = OffSizeOf(items);
        destination[2] = (byte)offSize;
        var at = 3;
        var offset = 1;
        for (var i = 0; i <= items.Count; i++)
        {
            for (var b = offSize - 1; b >= 0; b--)
            {
                destination[at++] = (byte)(offset >> (8 * b));
            }

            if (i < items.Count)
            {
                offset += items[i].Length;
            }
        }

        foreach (var item in items)
        {
            item.CopyTo(destination[at..]);
            at += item.Length;
        }

        return at;
    }

    /// <summary>The length the INDEX of <paramref name="items"/> is written in, counted before it is written.</summary>
    public static long LengthOf(IReadOnlyList<byte[]> items) =>
        items.Count == 0 ? 2 : 3 + ((items.Count + 1L) * OffSizeOf(items)) + DataLength(items);

    // The smallest offset size that holds the last offset, which is one past the data's length.
    private static int OffSizeOf(IReadOnlyList<byte[]> items)
    {
        var last = DataLength(items) + 1;
        return last <= 0xFF ? 1 : last <= 0xFFFF ? 2 : last <= 0xFFFFFF ? 3 : 4;
    }

    private static long DataLength(IReadOnlyList<byte[]> items) => items.Sum(item => (long)item.Length);
}
