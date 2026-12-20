namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// A font's <c>CFF </c> table, read and checked on loading (spec CF-01; P3.24 plan, ruling 6): the header at major
/// version 1; one name and one Top DICT; the String and Global Subr INDEXes; the CharStrings, one per glyph; and, for a
/// name-keyed font, its Private DICT, local Subrs and charset, or, for a CID-keyed font, its FDArray of Font DICTs with
/// theirs and its FDSelect. The values an embedded program copies are checked as the CFF specification gives them: a
/// FontMatrix of six values that can be inverted, a FontBBox of four, and one value for each Private DICT entry that
/// takes one. Every count is spent from one read budget, so parts that overlap can't make a small table cost much. The
/// glyph programs themselves are read when they are built (CF-02).
/// </summary>
internal sealed class CffTable
{
    private const int CharStringsOperator = 17;
    private const int PrivateOperator = 18;
    private const int SubrsOperator = 19;
    private const int DefaultWidthOperator = 20;
    private const int NominalWidthOperator = 21;
    private const int CharsetOperator = 15;
    private const int CharstringTypeOperator = 0x0C06;
    private const int SyntheticBaseOperator = 0x0C14;
    private const int RosOperator = 0x0C1E;
    private const int FdArrayOperator = 0x0C24;
    private const int FdSelectOperator = 0x0C25;
    private const int FontBBoxOperator = 5;
    private const int FontMatrixOperator = 0x0C07;
    private const int MaxFontDicts = 256;

    // The Private DICT's operators that take one value, as the CFF specification gives them, by their names. Subrs, an
    // offset, is checked as one.
    private static readonly Dictionary<int, string> OneValueOperators = new()
    {
        [10] = "StdHW", [11] = "StdVW", [0x0C09] = "BlueScale", [0x0C0A] = "BlueShift", [0x0C0B] = "BlueFuzz",
        [0x0C0E] = "ForceBold", [0x0C11] = "LanguageGroup", [0x0C12] = "ExpansionFactor", [0x0C13] = "initialRandomSeed",
        [DefaultWidthOperator] = "defaultWidthX", [NominalWidthOperator] = "nominalWidthX",
    };

    private readonly CffFdSelect? _fdSelect;

    private CffTable(
        ReadOnlyMemory<byte> data,
        CffDict topDict,
        CffIndex charStrings,
        CffIndex globalSubrs,
        IReadOnlyList<CffFontDict> fontDicts,
        CffFdSelect? fdSelect,
        CffCharset? charset)
    {
        Data = data;
        TopDict = topDict;
        CharStrings = charStrings;
        GlobalSubrs = globalSubrs;
        FontDicts = fontDicts;
        _fdSelect = fdSelect;
        Charset = charset;
    }

    /// <summary>The table's bytes.</summary>
    public ReadOnlyMemory<byte> Data { get; }

    /// <summary>Whether the Top DICT has an ROS, so the font is CID-keyed.</summary>
    public bool IsCidKeyed => _fdSelect is not null;

    /// <summary>The font's one Top DICT, whose entries locate its other parts.</summary>
    public CffDict TopDict { get; }

    /// <summary>The glyphs' programs, one per glyph.</summary>
    public CffIndex CharStrings { get; }

    /// <summary>The global subroutines, which every glyph's program may call; empty if the font has none.</summary>
    public CffIndex GlobalSubrs { get; }

    /// <summary>A name-keyed font's one Font DICT, or a CID-keyed font's FDArray.</summary>
    public IReadOnlyList<CffFontDict> FontDicts { get; }

    /// <summary>A name-keyed font's charset; null in a CID-keyed font, whose charset isn't read.</summary>
    public CffCharset? Charset { get; }

    /// <summary>Reads the table of a font of <paramref name="glyphCount"/> glyphs.</summary>
    /// <exception cref="InvalidDataException">The table is damaged.</exception>
    /// <exception cref="NotSupportedException">The table's programs aren't Type 2, or it has a SyntheticBase.</exception>
    public static CffTable Read(ReadOnlyMemory<byte> data, int glyphCount)
    {
        var table = new FontTableReader(data.Span, "CFF ", ReadBudget.For(data.Length));
        var header = table.Slice(0, 4);
        if (header[0] != 1)
        {
            throw table.Error($"has major version {header[0]}, not 1");
        }

        if (header[2] < 4)
        {
            throw table.Error($"has a header size of {header[2]}, less than 4");
        }

        var names = CffIndex.Read(table, header[2], "Name");
        if (names.Count != 1)
        {
            throw table.Error($"has {names.Count} names in its Name INDEX, not 1");
        }

        var topDicts = CffIndex.Read(table, names.End, "Top DICT");
        if (topDicts.Count != 1)
        {
            throw table.Error($"has {topDicts.Count} DICTs in its Top DICT INDEX, not 1");
        }

        var strings = CffIndex.Read(table, topDicts.End, "String");
        var globalSubrs = CffIndex.Read(table, strings.End, "Global Subr");
        var (topStart, topLength) = topDicts.RangeOf(0);
        var top = CffDict.Read(table, topStart, topLength, "Top DICT");

        if (top.TryGet(CharstringTypeOperator, out var type))
        {
            if (type.Values.Length != 1)
            {
                throw table.Error($"gives CharstringType {type.Values.Length} values in its Top DICT, not 1");
            }

            if (type.Values[0] != 2)
            {
                throw new NotSupportedException($"The 'CFF ' table has CharstringType {Format(type.Values[0])}; only Type 2 programs are supported.");
            }
        }

        if (top.TryGet(SyntheticBaseOperator, out _))
        {
            throw new NotSupportedException("The 'CFF ' table has a SyntheticBase, which isn't supported.");
        }

        CheckMatrix(table, top, "Top DICT");
        if (top.TryGet(FontBBoxOperator, out var bbox) && bbox.Values.Length != 4)
        {
            throw table.Error($"gives FontBBox {Count(bbox)} in its Top DICT, not 4");
        }

        if (!top.TryGet(CharStringsOperator, out var charStringsEntry))
        {
            throw table.Error("has no CharStrings in its Top DICT");
        }

        var charStrings = CffIndex.Read(table, Offset(table, charStringsEntry, "CharStrings offset", "Top DICT", 0), "CharStrings");
        if (charStrings.Count != glyphCount)
        {
            throw table.Error($"has {charStrings.Count} programs in its CharStrings INDEX, and 'maxp' gives {glyphCount} glyphs");
        }

        if (!top.TryGet(RosOperator, out _))
        {
            var fontDict = ReadFontDict(table, top, null, "Top DICT", "Private DICT", "local Subr");
            var charsetOffset = top.TryGet(CharsetOperator, out var charsetEntry)
                ? Offset(table, charsetEntry, "charset offset", "Top DICT", 0)
                : 0;
            var charset = CffCharset.Read(table, charsetOffset, glyphCount);
            return new CffTable(data, top, charStrings, globalSubrs, [fontDict], null, charset);
        }

        if (!top.TryGet(FdArrayOperator, out var fdArrayEntry))
        {
            throw table.Error("has no FDArray in its Top DICT");
        }

        if (!top.TryGet(FdSelectOperator, out var fdSelectEntry))
        {
            throw table.Error("has no FDSelect in its Top DICT");
        }

        var fdArray = CffIndex.Read(table, Offset(table, fdArrayEntry, "FDArray offset", "Top DICT", 0), "FDArray");
        if (fdArray.Count is 0 or > MaxFontDicts)
        {
            throw table.Error($"has {fdArray.Count} Font DICTs in its FDArray, not 1 to {MaxFontDicts}");
        }

        var fontDicts = new CffFontDict[fdArray.Count];
        for (var i = 0; i < fontDicts.Length; i++)
        {
            var name = $"Font DICT {i}";
            var (start, length) = fdArray.RangeOf(i);
            var dict = CffDict.Read(table, start, length, name);
            CheckMatrix(table, dict, name);
            fontDicts[i] = ReadFontDict(table, dict, dict, name, $"{name}'s Private DICT", $"{name}'s local Subr");
        }

        var fdSelect = CffFdSelect.Read(
            table, Offset(table, fdSelectEntry, "FDSelect offset", "Top DICT", 0), glyphCount, fontDicts.Length);
        return new CffTable(data, top, charStrings, globalSubrs, fontDicts, fdSelect, null);
    }

    /// <summary>The glyph's Font DICT.</summary>
    public CffFontDict FontDictOf(ushort glyph) => FontDicts[FontDictIndexOf(glyph)];

    /// <summary>The index of the glyph's Font DICT in <see cref="FontDicts"/>: 0 in a name-keyed font, else the FDSelect's.</summary>
    public int FontDictIndexOf(ushort glyph) => _fdSelect?.FontDictOf(glyph) ?? 0;

    private static CffFontDict ReadFontDict(
        FontTableReader table, CffDict owner, CffDict? dict, string ownerName, string privateName, string subrsName)
    {
        if (!owner.TryGet(PrivateOperator, out var entry))
        {
            throw table.Error($"has no Private DICT in its {ownerName}");
        }

        if (entry.Values.Length != 2 || !IsWhole(entry.Values[0]) || !IsWhole(entry.Values[1]))
        {
            throw table.Error($"gives the Private DICT {Values(entry)} in its {ownerName}, which aren't a size and an offset in the table");
        }

        var (size, offset) = (entry.Values[0], entry.Values[1]);
        if (size + offset > table.Length)
        {
            throw table.Error($"gives the Private DICT {Format(size)} bytes at {Format(offset)} in its {ownerName}, which run past the table's end");
        }

        var privateDict = CffDict.Read(table, (int)offset, (int)size, privateName);
        foreach (var privateEntry in privateDict.Entries)
        {
            if (OneValueOperators.TryGetValue(privateEntry.Operator, out var what) && privateEntry.Values.Length != 1)
            {
                throw table.Error($"gives {what} {Count(privateEntry)} in its {privateName}, not 1");
            }
        }

        CffIndex? subrs = null;
        if (privateDict.TryGet(SubrsOperator, out var subrsEntry))
        {
            subrs = CffIndex.Read(table, Offset(table, subrsEntry, "Subrs offset", privateName, (int)offset), subrsName);
        }

        return new CffFontDict(
            dict, privateDict, subrs, Width(privateDict, DefaultWidthOperator), Width(privateDict, NominalWidthOperator));
    }

    // A width the Private DICT gives, whose one value ReadFontDict has checked, or 0.
    private static double Width(CffDict privateDict, int op) => privateDict.TryGet(op, out var entry) ? entry.Values[0] : 0;

    // A FontMatrix, if the DICT gives one, of six values whose determinant isn't 0, so a reader can draw with it.
    private static void CheckMatrix(FontTableReader table, CffDict dict, string dictName)
    {
        if (!dict.TryGet(FontMatrixOperator, out var matrix))
        {
            return;
        }

        if (matrix.Values.Length != 6)
        {
            throw table.Error($"gives FontMatrix {Count(matrix)} in its {dictName}, not 6");
        }

        var values = matrix.Values;
        if ((values[0] * values[3]) - (values[1] * values[2]) == 0)
        {
            throw table.Error($"gives the FontMatrix {Values(matrix)} in its {dictName}, which can't be inverted");
        }
    }

    // An entry's one operand, a whole number that, counted from origin, lies inside the table.
    private static int Offset(FontTableReader table, CffDictEntry entry, string what, string dictName, int origin)
    {
        if (entry.Values.Length != 1 || !IsWhole(entry.Values[0]) || origin + entry.Values[0] >= table.Length)
        {
            throw table.Error($"gives the {what} {Values(entry)} in its {dictName}, which isn't an offset in the table");
        }

        return origin + (int)entry.Values[0];
    }

    private static bool IsWhole(double value) => value >= 0 && value <= int.MaxValue && value == Math.Floor(value);

    private static string Values(CffDictEntry entry) => string.Join(" ", entry.Values.Select(Format));

    private static string Count(CffDictEntry entry) => entry.Values.Length == 1 ? "1 value" : $"{entry.Values.Length} values";

    private static string Format(double value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
