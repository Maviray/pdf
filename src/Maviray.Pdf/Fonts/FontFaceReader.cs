using System.Buffers.Binary;
using System.Globalization;

namespace Maviray.Pdf.Fonts;

/// <summary>
/// Lists a font file's faces from only the parts that describe them (spec FC-02; P3.26 plan, rulings 6 and 7): the
/// file's header, each face's table directory, its <c>name</c> table, the first 100 bytes of <c>OS/2</c>, the first 54
/// of <c>head</c>, and of <c>cmap</c> its encoding records and the format of each subtable its search reaches. Damage
/// in the header or a directory throws. The other parts are parsed as loading parses them, so damage in one is the
/// face's damage, with loading's message, and a damaged part counts as missing for the face's fields; damage elsewhere
/// is found only when the face loads (the review's minor 1). Listing may read four bytes for each byte of the file, and
/// 65,536 more, counting 1,024 for each face of a collection.
/// </summary>
internal static class FontFaceReader
{
    private const int Os2Length = 100;
    private const int HeadLength = 54;
    private const int MediumWidth = 5;
    private const int ExtraAllowance = 65_536;

    /// <summary>The faces of the file in <paramref name="file"/>, a seekable stream, from its start, in index order.</summary>
    /// <exception cref="NotSupportedException">The file is a web font.</exception>
    /// <exception cref="InvalidDataException">The file isn't a font, has more than 2,147,483,647 bytes, is damaged in
    /// its header or a face's directory, or makes listing read past its allowance.</exception>
    public static IReadOnlyList<FontFaceInfo> Read(Stream file)
    {
        if (file.Length > int.MaxValue)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"The file has {file.Length:N0} bytes, more than the {int.MaxValue:N0} a font file can have."));
        }

        var reader = new FontFileReader(file, (4L * file.Length) + ExtraAllowance);
        var offsets = FontCollection.FaceOffsets(reader);
        if (!FontCollection.IsCollection(reader.Read(0, 4)))
        {
            return [Face(reader, 0, TableDirectory.ReadFace(reader, 0))];
        }

        var faces = new FontFaceInfo[offsets.Count];
        for (var i = 0; i < faces.Length; i++)
        {
            faces[i] = Face(reader, i, FontCollection.FaceDirectory(reader, i, offsets[i]));
        }

        return faces;
    }

    private static FontFaceInfo Face(FontFileReader file, int index, TableDirectory directory)
    {
        var (names, nameDamage) = Parse(file, directory, "name", int.MaxValue, bytes => NamingTable.Parse(bytes));
        var (head, headDamage) = Parse(file, directory, "head", HeadLength, bytes => HeaderTable.Parse(bytes));
        var (os2, os2Damage) = Parse(file, directory, "OS/2", Os2Length, bytes => Os2Table.Parse(bytes));
        names ??= NamingTable.Empty;
        var macStyle = head?.MacStyle ?? 0;
        var (reason, damage) = Verdict(file, directory, nameDamage, headDamage, os2Damage, os2?.FsType ?? 0);

        return new FontFaceInfo(
            index,
            names.FamilyName,
            (FontWeight)TrueTypeFont.RegisteredWeight(TrueTypeFont.WeightClassOf(os2, macStyle)),
            TrueTypeFont.ItalicOf(os2, macStyle),
            os2?.WidthClass ?? MediumWidth,
            names.PostScriptName,
            Named(reason, names),
            Named(damage, names));
    }

    // What registering the face throws first, as far as the listing can tell: a reason to refuse it, or its damage, or
    // neither. Register's order (TrueTypeFont.Load) is name; the directory's refusals, then its missing tables; head;
    // cmap; OS/2; embedding.
    private static (string? Reason, string? Damage) Verdict(
        FontFileReader file, TableDirectory directory, string? nameDamage, string? headDamage, string? os2Damage, ushort fsType)
    {
        if (nameDamage is not null)
        {
            return (null, nameDamage);
        }

        if (TrueTypeFont.RefusalOf(directory) is { } refusal)
        {
            return (refusal, null);
        }

        if (TrueTypeFont.MissingTableOf(directory) is { } missing)
        {
            return (null, missing);
        }

        if (headDamage is not null)
        {
            return (null, headDamage);
        }

        try
        {
            if (!HasUnicodeSubtable(file, directory))
            {
                return (CharacterMap.NoUnicodeSubtable, null);
            }
        }
        catch (InvalidDataException error) when (!file.Exhausted)
        {
            return (null, error.Message);
        }

        return os2Damage is not null ? (null, os2Damage) : (EmbeddingPermissions.RefusalOf(fsType), null);
    }

    // Loading puts the font's PostScript name, when it has one, in front of what it throws after reading the name.
    private static string? Named(string? message, NamingTable names) =>
        message is not null && names.PostScriptName is { } name ? $"{name}: {message}" : message;

    // A table's first bytes, at most `most`, parsed, or its damage, as loading's message; a table the directory doesn't
    // list is neither. Running out of the allowance is no table's damage, so it escapes.
    private static (T? Table, string? Damage) Parse<T>(FontFileReader file, TableDirectory directory, string tag, int most, Func<byte[], T> parse)
        where T : class
    {
        if (!directory.HasTable(tag))
        {
            return (null, null);
        }

        try
        {
            return (parse(Part(file, directory, tag, most)), null);
        }
        catch (InvalidDataException error) when (!file.Exhausted)
        {
            return (null, error.Message);
        }
    }

    // The first bytes of a table the directory lists, at most `most` of them.
    private static byte[] Part(FontFileReader file, TableDirectory directory, string tag, int most)
    {
        var (offset, length) = directory.RangeOf(tag);
        return file.Read(offset, Math.Min(length, most));
    }

    // Whether cmap's search, as CharacterMap.Parse runs it, finds a subtable in its format. The directory lists cmap,
    // as TrueTypeFont.MissingTableOf has checked.
    private static bool HasUnicodeSubtable(FontFileReader file, TableDirectory directory)
    {
        var (offset, length) = directory.RangeOf("cmap");
        var count = new FontTableReader(file.Read(offset, Math.Min(length, 4)), "cmap").UInt16(2);
        var records = new FontTableReader(file.Read(offset, (int)Math.Min(length, 4L + (8L * count))), "cmap");
        foreach (var (platform, encoding, format) in CharacterMap.Preference)
        {
            if (CharacterMap.FindSubtable(records, length, platform, encoding) is { } subtable
                && BinaryPrimitives.ReadUInt16BigEndian(file.Read(offset + subtable, 2)) == format)
            {
                return true;
            }
        }

        return false;
    }
}
