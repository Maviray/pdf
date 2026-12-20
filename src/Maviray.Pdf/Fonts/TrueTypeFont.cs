using Maviray.Pdf.Fonts.Cff;
using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Fonts;

/// <summary>
/// A static TrueType or OpenType font, read once and immutable, so it can be shared across documents and threads (spec
/// F-02 to F-06). Its outlines are in <c>glyf</c>, or in <c>CFF </c> when its sfnt version is <c>OTTO</c> (spec CF-01;
/// P3.24 plan, ruling 9). It keeps its own copy of the file, or of its own file when it is a face of a collection (spec
/// FC-01). All values are in font units. Loading throws only <see cref="NotSupportedException"/>, for a font the
/// library can't embed correctly, and <see cref="InvalidDataException"/>, for a damaged one, besides
/// <see cref="ArgumentOutOfRangeException"/> for a face the file doesn't have; once the <c>name</c> table is read, each
/// message starts with the font's PostScript name. Its layout tables are read on first use (spec OT-01), so loading reads none of them.
/// </summary>
internal sealed class TrueTypeFont
{
    private static readonly string[] TrueTypeTables = ["head", "hhea", "maxp", "hmtx", "cmap", "loca", "glyf"];
    private static readonly string[] CffTables = ["head", "hhea", "maxp", "hmtx", "cmap", "CFF "];
    private static readonly string[] ColourTables = ["COLR", "CBDT", "sbix", "SVG "];

    private readonly byte[] _file;
    private readonly TableDirectory _directory;
    private readonly CharacterMap _characterMap;
    private readonly HorizontalMetricsTable _metrics;
    private readonly GlyphLocationTable? _locations;
    private readonly Lazy<FontLayout> _layout;

    private TrueTypeFont(byte[] file, TableDirectory directory, NamingTable names)
    {
        _file = file;
        _directory = directory;
        _layout = new Lazy<FontLayout>(() => FontLayout.Read(this), LazyThreadSafetyMode.PublicationOnly);
        (PostScriptName, FamilyName, SubfamilyName) = (names.PostScriptName, names.FamilyName, names.SubfamilyName);

        Outlines = directory.SfntVersion == TableDirectory.CffVersion ? FontOutlines.Cff : FontOutlines.TrueType;
        if (RefusalOf(directory) is { } refusal)
        {
            throw new NotSupportedException(refusal);
        }

        if (MissingTableOf(directory) is { } missing)
        {
            throw new InvalidDataException(missing);
        }

        var head = HeaderTable.Parse(Table("head"));
        var glyphCount = MaximumProfileTable.Parse(Table("maxp")).GlyphCount;
        var horizontalHeader = HorizontalHeaderTable.Parse(Table("hhea"), glyphCount);
        _metrics = HorizontalMetricsTable.Parse(Table("hmtx"), horizontalHeader.NumberOfHMetrics, glyphCount);
        if (Outlines == FontOutlines.TrueType)
        {
            _locations = GlyphLocationTable.Parse(Table("loca"), head.IndexToLocFormat, glyphCount, Table("glyf").Length);
        }

        _characterMap = CharacterMap.Parse(Table("cmap"), glyphCount);
        var os2 = directory.HasTable("OS/2") ? Os2Table.Parse(Table("OS/2")) : null;
        var post = directory.HasTable("post") ? PostTable.Parse(Table("post")) : null;
        if (Outlines == FontOutlines.Cff)
        {
            Cff = CffTable.Read(directory.GetTableMemory(file, "CFF "), glyphCount);
        }

        UnitsPerEm = head.UnitsPerEm;
        GlyphCount = glyphCount;
        FontBounds = head.Bounds;
        MacStyle = head.MacStyle;
        HorizontalHeaderMetrics = horizontalHeader.Metrics;
        TypographicMetrics = os2?.Typographic;
        WindowsMetrics = os2?.Windows;
        FsType = os2?.FsType ?? 0;
        Embedding = EmbeddingPermissions.Resolve(FsType);
        WeightClass = WeightClassOf(os2, MacStyle);
        IsItalic = ItalicOf(os2, MacStyle);
        CapHeight = os2?.CapHeight;
        XHeight = os2?.XHeight;
        StrikeoutSize = os2?.StrikeoutSize;
        StrikeoutPosition = os2?.StrikeoutPosition;
        SubscriptSize = os2?.SubscriptSize;
        SubscriptOffset = os2?.SubscriptOffset;
        SuperscriptSize = os2?.SuperscriptSize;
        SuperscriptOffset = os2?.SuperscriptOffset;
        UseTypographicMetrics = ((os2?.FsSelection ?? 0) & 0x0080) != 0;
        ItalicAngle = post?.ItalicAngle ?? 0;
        IsFixedPitch = post?.IsFixedPitch ?? false;
        UnderlinePosition = post?.UnderlinePosition ?? 0;
        UnderlineThickness = post?.UnderlineThickness ?? 0;
    }

    /// <summary>Which table holds the outlines.</summary>
    public FontOutlines Outlines { get; }

    /// <summary>The <c>CFF </c> table, read and checked on loading, or null for a font with TrueType outlines.</summary>
    public CffTable? Cff { get; }

    public string? PostScriptName { get; }

    public string? FamilyName { get; }

    public string? SubfamilyName { get; }

    public int UnitsPerEm { get; }

    public int GlyphCount { get; }

    /// <summary>The bounding box of all glyphs, from <c>head</c>.</summary>
    public GlyphBounds FontBounds { get; }

    public ushort MacStyle { get; }

    public LineMetrics HorizontalHeaderMetrics { get; }

    /// <summary>The <c>OS/2</c> typographic metrics, or null without <c>OS/2</c>.</summary>
    public LineMetrics? TypographicMetrics { get; }

    /// <summary>The <c>OS/2</c> Windows metrics as (usWinAscent, −usWinDescent, 0), or null without <c>OS/2</c>.</summary>
    public LineMetrics? WindowsMetrics { get; }

    public ushort FsType { get; }

    public FontEmbedding Embedding { get; }

    public int WeightClass { get; }

    public bool IsItalic { get; }

    public bool IsFixedPitch { get; }

    /// <summary>Degrees counter-clockwise from vertical; negative for a font that leans right.</summary>
    public double ItalicAngle { get; }

    /// <summary><c>OS/2.sCapHeight</c>, from version 2, or null.</summary>
    public int? CapHeight { get; }

    /// <summary><c>OS/2.sxHeight</c>, from version 2, or null (P3.15 plan, ruling 4).</summary>
    public int? XHeight { get; }

    /// <summary><c>OS/2.yStrikeoutSize</c>, the strikethrough's thickness, or null without <c>OS/2</c>.</summary>
    public int? StrikeoutSize { get; }

    /// <summary><c>OS/2.yStrikeoutPosition</c>, the top of the strikethrough above the baseline, or null without <c>OS/2</c>.</summary>
    public int? StrikeoutPosition { get; }

    /// <summary><c>OS/2.ySubscriptYSize</c>, a subscript's size in font units, or null without <c>OS/2</c>.</summary>
    public int? SubscriptSize { get; }

    /// <summary><c>OS/2.ySubscriptYOffset</c>, how far a subscript is lowered, or null without <c>OS/2</c>.</summary>
    public int? SubscriptOffset { get; }

    /// <summary><c>OS/2.ySuperscriptYSize</c>, a superscript's size in font units, or null without <c>OS/2</c>.</summary>
    public int? SuperscriptSize { get; }

    /// <summary><c>OS/2.ySuperscriptYOffset</c>, how far a superscript is raised, or null without <c>OS/2</c>.</summary>
    public int? SuperscriptOffset { get; }

    /// <summary>Whether <c>OS/2.fsSelection</c> sets bit 7, USE_TYPO_METRICS: line spacing comes from the typographic metrics.</summary>
    public bool UseTypographicMetrics { get; }

    public int UnderlinePosition { get; }

    public int UnderlineThickness { get; }

    /// <summary>
    /// The font's layout tables, read on first use and then shared (spec OT-01, KL-03; P3.2 plan, ruling 13). Threads that
    /// first read it together may each read the tables, and all get the one layout published first; an exception isn't
    /// kept, so a failed read is tried again (P3.3 plan, ruling 9). A damaged table is ignored, and named there; reading
    /// never throws for one.
    /// </summary>
    public FontLayout Layout => _layout.Value;

    /// <summary>The font's own copy of its file, for embedding a font that may not be subset whole (F-11).</summary>
    public ReadOnlyMemory<byte> FileData => _file;

    /// <summary>The font, or face 0 of a collection.</summary>
    /// <exception cref="NotSupportedException">The font is one the library can't embed correctly.</exception>
    /// <exception cref="InvalidDataException">The font is damaged.</exception>
    public static TrueTypeFont Load(ReadOnlySpan<byte> file) => Load(file, 0);

    /// <summary>
    /// Face <paramref name="faceIndex"/> of a collection, or of a single font, whose only face is 0 (spec FC-01). The file
    /// is copied, and a collection's face is cut out of the copy into a file of its own, which the font keeps (P3.26
    /// plan, ruling 5).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The file has no face <paramref name="faceIndex"/>.</exception>
    /// <exception cref="NotSupportedException">The font is one the library can't embed correctly.</exception>
    /// <exception cref="InvalidDataException">The font is damaged.</exception>
    public static TrueTypeFont Load(ReadOnlySpan<byte> file, int faceIndex)
    {
        var bytes = FontCollection.FaceFile(file.ToArray(), faceIndex);
        var directory = TableDirectory.Read(bytes);
        var names = directory.HasTable("name") ? NamingTable.Parse(directory.GetTable(bytes, "name")) : NamingTable.Empty;
        if (names.PostScriptName is not { } name)
        {
            return new TrueTypeFont(bytes, directory, names);
        }

        try
        {
            return new TrueTypeFont(bytes, directory, names);
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException($"{name}: {error.Message}", error);
        }
        catch (NotSupportedException error)
        {
            throw new NotSupportedException($"{name}: {error.Message}", error);
        }
    }

    /// <summary>
    /// Why the library can't use a font with this directory, as loading throws it: CFF2 outlines, a variable font, or a
    /// colour font, in that order; or null. Listing a file's faces gives it as a face's reason (P3.26 plan, ruling 6).
    /// </summary>
    public static string? RefusalOf(TableDirectory directory)
    {
        if (directory.SfntVersion == TableDirectory.CffVersion && directory.HasTable("CFF2") && !directory.HasTable("CFF "))
        {
            return "The font has CFF2 outlines, which aren't supported. Use a version of the font with CFF or TrueType outlines.";
        }

        if (directory.HasTable("fvar"))
        {
            return "The font is a variable font, which isn't supported. Use a static instance of it.";
        }

        foreach (var tag in ColourTables)
        {
            if (directory.HasTable(tag))
            {
                return $"The font is a colour font (it has a '{tag}' table), which isn't supported.";
            }
        }

        return null;
    }

    /// <summary>
    /// The first table a font with this directory lacks of those every font of its outlines needs, as loading throws it,
    /// or null. Listing a file's faces gives it as a face's damage (the review's minor 1 of P3.26).
    /// </summary>
    public static string? MissingTableOf(TableDirectory directory)
    {
        var (requiredTables, kind) = directory.SfntVersion == TableDirectory.CffVersion ? (CffTables, "CFF") : (TrueTypeTables, "TrueType");
        foreach (var tag in requiredTables)
        {
            if (!directory.HasTable(tag))
            {
                return $"The font has no '{tag}' table, which every {kind} font needs.";
            }
        }

        return null;
    }

    /// <summary>A font's weight class: <c>OS/2.usWeightClass</c>, or without <c>OS/2</c>, 700 when <c>head.macStyle</c>
    /// is bold and 400 otherwise.</summary>
    public static int WeightClassOf(Os2Table? os2, ushort macStyle) => os2?.WeightClass ?? ((macStyle & 0x0001) != 0 ? 700 : 400);

    /// <summary>Whether a font is italic, by <c>OS/2.fsSelection</c> or <c>head.macStyle</c>.</summary>
    public static bool ItalicOf(Os2Table? os2, ushort macStyle) => ((os2?.FsSelection ?? 0) & 0x0001) != 0 || (macStyle & 0x0002) != 0;

    /// <summary>The weight a face registers with when it isn't given one (spec FC-02): its weight class, from 1 to
    /// 1,000, else 400.</summary>
    public static int RegisteredWeight(int weightClass) => weightClass is >= 1 and <= 1000 ? weightClass : 400;

    /// <summary>The glyph for a code point, or 0 (<c>.notdef</c>) when the font doesn't map it (spec F-04).</summary>
    public ushort GetGlyphId(int codePoint) => _characterMap.GetGlyphId(codePoint);

    /// <summary>Every mapped code point and its glyph, in ascending code point order, without glyph 0.</summary>
    public IEnumerable<(int CodePoint, ushort GlyphId)> CharacterMappings() => _characterMap.Mappings();

    public int GetAdvanceWidth(ushort glyphId) => _metrics.AdvanceOf(CheckGlyph(glyphId));

    public int GetLeftSideBearing(ushort glyphId) => _metrics.LeftSideBearingOf(CheckGlyph(glyphId));

    /// <summary>The glyph's bytes in <c>glyf</c>; empty for a glyph with no outline, such as a space.</summary>
    /// <exception cref="InvalidOperationException">The font has CFF outlines.</exception>
    public ReadOnlySpan<byte> GetGlyphData(ushort glyphId)
    {
        if (_locations is null)
        {
            throw new InvalidOperationException("The font has CFF outlines, so it has no 'glyf' table.");
        }

        var (offset, length) = _locations.RangeOf(CheckGlyph(glyphId));
        return Table("glyf").Slice(offset, length);
    }

    /// <summary>The glyph's header, or null for a glyph with no outline.</summary>
    /// <exception cref="InvalidDataException">The glyph's data is shorter than a header.</exception>
    /// <exception cref="InvalidOperationException">The font has CFF outlines.</exception>
    public GlyphHeader? GetGlyphHeader(ushort glyphId)
    {
        var data = GetGlyphData(glyphId);
        if (data.IsEmpty)
        {
            return null;
        }

        var reader = new FontTableReader(data, "glyf");
        if (reader.Length < 10)
        {
            throw reader.Error($"holds glyph {glyphId} in {reader.Length} bytes, less than a glyph header's 10");
        }

        return new GlyphHeader(reader.Int16(0), new GlyphBounds(reader.Int16(2), reader.Int16(4), reader.Int16(6), reader.Int16(8)));
    }

    /// <summary>
    /// The Type 2 program of each glyph in <paramref name="glyphs"/>, in order, with its subroutines written in and its
    /// <c>hmtx</c> advance as its width (spec CF-02; P3.24 plan, ruling 10). A glyph asked for twice gets two arrays. One
    /// budget bounds the whole call. Calls may run on many threads at once.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="glyphs"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A glyph is past the font's last.</exception>
    /// <exception cref="InvalidOperationException">The font has TrueType outlines.</exception>
    /// <exception cref="InvalidDataException">A program is damaged.</exception>
    /// <exception cref="NotSupportedException">A program uses an operator that computes values.</exception>
    public IReadOnlyList<byte[]> GetCffPrograms(IReadOnlyList<ushort> glyphs)
    {
        ArgumentNullException.ThrowIfNull(glyphs);
        foreach (var glyph in glyphs)
        {
            CheckGlyph(glyph, nameof(glyphs));
        }

        if (Cff is null)
        {
            throw new InvalidOperationException("The font has TrueType outlines, so it has no CFF programs.");
        }

        var budget = CharStringFlattener.BudgetFor(Cff, glyphs.Count);
        var programs = new byte[glyphs.Count][];
        try
        {
            for (var i = 0; i < programs.Length; i++)
            {
                programs[i] = CharStringFlattener.Flatten(Cff, glyphs[i], _metrics.AdvanceOf(glyphs[i]), budget);
            }
        }
        catch (InvalidDataException error) when (PostScriptName is { } name)
        {
            throw new InvalidDataException($"{name}: {error.Message}", error);
        }
        catch (NotSupportedException error) when (PostScriptName is { } name)
        {
            throw new NotSupportedException($"{name}: {error.Message}", error);
        }

        return programs;
    }

    public bool TryGetTable(string tag, out ReadOnlySpan<byte> table)
    {
        table = _directory.GetTable(_file, tag);
        return _directory.HasTable(tag);
    }

    private ReadOnlySpan<byte> Table(string tag) => _directory.GetTable(_file, tag);

    private int CheckGlyph(ushort glyphId, string parameter = "glyphId")
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((int)glyphId, GlyphCount, parameter);
        return glyphId;
    }
}
