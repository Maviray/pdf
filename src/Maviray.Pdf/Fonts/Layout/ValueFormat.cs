using System.Numerics;

namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// A GPOS value format: which fields its value records hold (P3.2 plan, ruling 7). Each of the low eight bits adds a
/// two-byte field; bits 0xFF00 are reserved, and ignored. Only the horizontal advance, bit 0x0004, is used.
/// </summary>
internal static class ValueFormat
{
    private const ushort XAdvance = 0x0004;

    /// <summary>The size in bytes of a value record of <paramref name="format"/>.</summary>
    public static int Size(ushort format) => 2 * BitOperations.PopCount((uint)(format & 0x00FF));

    /// <summary>Where the record's horizontal advance lies within it, or −1 when it has none.</summary>
    public static int AdvanceOffset(ushort format) =>
        (format & XAdvance) == 0 ? -1 : 2 * BitOperations.PopCount((uint)(format & 0x0003));
}
