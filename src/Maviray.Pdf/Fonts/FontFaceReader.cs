using System.Buffers.Binary;
using System.Globalization;

namespace Maviray.Pdf.Fonts;

/// <summary>
/// Lists a font file's faces from only the parts that describe them (spec FC-02; P3.26 plan, rulings 6 and 7): the
/// file's header, each face's table directory, its <c>name</c> table, the first 100 bytes of <c>OS/2</c>, the first 54
/// of <c>head</c>, and of <c>cmap</c> its encoding records and the format of each subtable its search reaches. They are
/// parsed as loading parses them, so damage in them throws loading's message, after the face in a collection; damage
/// elsewhere is found only when the face loads. Listing may read four bytes for each byte of the file, and 65,536 more,
/// counting 1,024 for each face of a collection.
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
    /// a part listing reads, or makes listing read past its allowance.</exception>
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
            var directory = FontCollection.FaceDirectory(reader, i, offsets[i]);
            try
            {
                faces[i] = Face(reader, i, directory);
            }
            catch (InvalidDataException error) when (!reader.Exhausted)
            {
                throw FontCollection.InFace(i, error);
            }
        }

        return faces;
    }

    private static FontFaceInfo Face(FontFileReader file, int index, TableDirectory directory)
    {
        var names = directory.HasTable("name") ? NamingTable.Parse(Part(file, directory, "name", int.MaxValue)) : NamingTable.Empty;
        var os2 = directory.HasTable("OS/2") ? Os2Table.Parse(Part(file, directory, "OS/2", Os2Length)) : null;
        var macStyle = directory.HasTable("head") ? HeaderTable.Parse(Part(file, directory, "head", HeadLength)).MacStyle : (ushort)0;

        // Register's order: the directory's refusals, then cmap's, then embedding's.
        var reason = TrueTypeFont.RefusalOf(directory)
            ?? (HasUnicodeSubtable(file, directory) ? null : CharacterMap.NoUnicodeSubtable)
            ?? EmbeddingPermissions.RefusalOf(os2?.FsType ?? 0);

        return new FontFaceInfo(
            index,
            names.FamilyName,
            (FontWeight)TrueTypeFont.RegisteredWeight(TrueTypeFont.WeightClassOf(os2, macStyle)),
            TrueTypeFont.ItalicOf(os2, macStyle),
            os2?.WidthClass ?? MediumWidth,
            names.PostScriptName,
            reason is not null && names.PostScriptName is { } name ? $"{name}: {reason}" : reason);
    }

    // The first bytes of a table the directory lists, at most `most` of them.
    private static byte[] Part(FontFileReader file, TableDirectory directory, string tag, int most)
    {
        var (offset, length) = directory.RangeOf(tag);
        return file.Read(offset, Math.Min(length, most));
    }

    // Whether cmap's search, as CharacterMap.Parse runs it, finds a subtable in its format. A font without cmap is
    // damaged, which only loading finds.
    private static bool HasUnicodeSubtable(FontFileReader file, TableDirectory directory)
    {
        if (!directory.HasTable("cmap"))
        {
            return true;
        }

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
