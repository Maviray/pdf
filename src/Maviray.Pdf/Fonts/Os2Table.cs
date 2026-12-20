namespace Maviray.Pdf.Fonts;

/// <summary>The values the library reads from <c>OS/2</c>, which is optional (spec F-03).</summary>
internal sealed record Os2Table(
    ushort Version,
    ushort WeightClass,
    ushort WidthClass,
    ushort FsType,
    ushort FsSelection,
    short SubscriptSize,
    short SubscriptOffset,
    short SuperscriptSize,
    short SuperscriptOffset,
    short StrikeoutSize,
    short StrikeoutPosition,
    LineMetrics Typographic,
    LineMetrics Windows,
    int? CapHeight,
    int? XHeight)
{
    public static Os2Table Parse(ReadOnlySpan<byte> table)
    {
        var reader = new FontTableReader(table, "OS/2");
        var version = reader.UInt16(0);
        var needed = version switch
        {
            0 => 78,
            1 => 86,
            < 5 => 96,
            _ => 100,
        };
        if (reader.Length < needed)
        {
            throw reader.Error($"is version {version}, which needs {needed} bytes, and it has {reader.Length}");
        }

        return new Os2Table(
            version,
            reader.UInt16(4),
            Width(reader.UInt16(6)),
            reader.UInt16(8),
            reader.UInt16(62),
            reader.Int16(12),
            reader.Int16(16),
            reader.Int16(20),
            reader.Int16(24),
            reader.Int16(26),
            reader.Int16(28),
            new LineMetrics(reader.Int16(68), reader.Int16(70), reader.Int16(72)),
            new LineMetrics(reader.UInt16(74), -reader.UInt16(76), 0),
            version >= 2 ? reader.Int16(88) : null,
            version >= 2 ? reader.Int16(86) : null);
    }

    // usWidthClass, from 1 to 9; another value is read as 5, medium, as a font without OS/2 has (spec FC-02).
    private static ushort Width(ushort value) => value is >= 1 and <= 9 ? value : (ushort)5;
}
