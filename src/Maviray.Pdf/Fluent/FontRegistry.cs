using Maviray.Pdf.Fonts;

namespace Maviray.Pdf;

/// <summary>
/// The fonts a document can use, by family, weight and style. A font loads when it is registered, so one that can't be
/// used fails there. A registry is safe to use from many threads, and <see cref="Default"/> is the process-wide one. A
/// document can use another one through its settings.
/// </summary>
public sealed class FontRegistry
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, List<FontFace>> _faces = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _families = [];

    /// <summary>Creates an empty registry, for a document that shouldn't share the process-wide one.</summary>
    public FontRegistry()
    {
    }

    /// <summary>The process-wide registry, which documents use unless their settings name another.</summary>
    public static FontRegistry Default { get; } = new();

    /// <summary>The families, in the order they were first registered, spelled as then.</summary>
    internal IReadOnlyList<string> Families
    {
        get
        {
            lock (_lock)
            {
                return [.. _families];
            }
        }
    }

    /// <summary>Registers a TrueType or OpenType font (.ttf or .otf), or face 0 of a collection (.ttc or .otc), as a
    /// face of <paramref name="family"/>.</summary>
    /// <param name="family">The family's name, which documents ask for. Families compare by ordinal, ignoring case.</param>
    /// <param name="data">The font file.</param>
    /// <param name="weight">The face's weight, or null for the font's own (<c>usWeightClass</c>).</param>
    /// <param name="italic">Whether the face is italic, or null for the font's own flag.</param>
    /// <returns>This registry.</returns>
    /// <exception cref="ArgumentNullException">A family or the data is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank, or the family already has a face of that
    /// weight and style.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="weight"/> isn't from 1 to 1,000.</exception>
    /// <exception cref="NotSupportedException">The font is one the library can't embed correctly.</exception>
    /// <exception cref="InvalidDataException">The font is damaged.</exception>
    public FontRegistry Register(string family, byte[] data, FontWeight? weight = null, bool? italic = null) =>
        Register(family, data, 0, weight, italic);

    /// <summary>Registers a TrueType or OpenType font (.ttf or .otf), or face 0 of a collection (.ttc or .otc), read
    /// from <paramref name="data"/> to its end, as a face of <paramref name="family"/>. The stream isn't
    /// disposed.</summary>
    /// <param name="family">The family's name, which documents ask for. Families compare by ordinal, ignoring case.</param>
    /// <param name="data">The font file.</param>
    /// <param name="weight">The face's weight, or null for the font's own (<c>usWeightClass</c>).</param>
    /// <param name="italic">Whether the face is italic, or null for the font's own flag.</param>
    /// <returns>This registry.</returns>
    /// <exception cref="ArgumentNullException">A family or the data is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank, or the family already has a face of that
    /// weight and style.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="weight"/> isn't from 1 to 1,000.</exception>
    /// <exception cref="NotSupportedException">The font is one the library can't embed correctly.</exception>
    /// <exception cref="InvalidDataException">The font is damaged.</exception>
    public FontRegistry Register(string family, Stream data, FontWeight? weight = null, bool? italic = null) =>
        Register(family, data, 0, weight, italic);

    /// <summary>Registers the TrueType or OpenType font file (.ttf or .otf) at <paramref name="path"/>, or face 0 of
    /// the collection (.ttc or .otc) there, as a face of <paramref name="family"/>.</summary>
    /// <param name="family">The family's name, which documents ask for. Families compare by ordinal, ignoring case.</param>
    /// <param name="path">The font file's path.</param>
    /// <param name="weight">The face's weight, or null for the font's own (<c>usWeightClass</c>).</param>
    /// <param name="italic">Whether the face is italic, or null for the font's own flag.</param>
    /// <returns>This registry.</returns>
    /// <exception cref="ArgumentNullException">A family or the data is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank, or the family already has a face of that
    /// weight and style.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="weight"/> isn't from 1 to 1,000.</exception>
    /// <exception cref="NotSupportedException">The font is one the library can't embed correctly.</exception>
    /// <exception cref="InvalidDataException">The font is damaged.</exception>
    /// <exception cref="IOException">The file can't be read, such as when it doesn't exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be read.</exception>
    public FontRegistry Register(string family, string path, FontWeight? weight = null, bool? italic = null) =>
        Register(family, path, 0, weight, italic);

    /// <summary>Registers face <paramref name="faceIndex"/> of a TrueType or OpenType collection (.ttc or .otc), or of
    /// a single font, whose only face is 0, as a face of <paramref name="family"/> (spec FC-01).
    /// <see cref="ReadFaces(byte[])"/> tells which index is which.</summary>
    /// <remarks>These overloads take the face's index third, where those without it take the weight: a third argument
    /// of <c>0</c> is face 0, and one of <c>default</c> doesn't compile, as it fits both. Pass the weight as
    /// <c>null</c>, or by name, as in <c>weight: default</c>.</remarks>
    /// <param name="family">The family's name, which documents ask for. Families compare by ordinal, ignoring case.</param>
    /// <param name="data">The font file.</param>
    /// <param name="faceIndex">The face's index in the file, from 0.</param>
    /// <param name="weight">The face's weight, or null for the font's own (<c>usWeightClass</c>).</param>
    /// <param name="italic">Whether the face is italic, or null for the font's own flag.</param>
    /// <returns>This registry.</returns>
    /// <exception cref="ArgumentNullException">A family or the data is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank, or the family already has a face of that
    /// weight and style.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="faceIndex"/> isn't one of the file's faces, or
    /// <paramref name="weight"/> isn't from 1 to 1,000.</exception>
    /// <exception cref="NotSupportedException">The face is one the library can't embed correctly.</exception>
    /// <exception cref="InvalidDataException">The file or the face is damaged.</exception>
    public FontRegistry Register(string family, byte[] data, int faceIndex, FontWeight? weight = null, bool? italic = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        Check(family, weight);
        FontCollection.CheckIndex(faceIndex);
        return Add(family, TrueTypeFont.Load(data, faceIndex), weight, italic);
    }

    /// <summary>Registers face <paramref name="faceIndex"/> of a TrueType or OpenType collection (.ttc or .otc), or of
    /// a single font, whose only face is 0, read from <paramref name="data"/> to its end, as a face of
    /// <paramref name="family"/> (spec FC-01). The stream isn't disposed. <see cref="ReadFaces(Stream)"/> tells which
    /// index is which.</summary>
    /// <remarks>These overloads take the face's index third, where those without it take the weight: a third argument
    /// of <c>0</c> is face 0, and one of <c>default</c> doesn't compile, as it fits both. Pass the weight as
    /// <c>null</c>, or by name, as in <c>weight: default</c>.</remarks>
    /// <param name="family">The family's name, which documents ask for. Families compare by ordinal, ignoring case.</param>
    /// <param name="data">The font file.</param>
    /// <param name="faceIndex">The face's index in the file, from 0.</param>
    /// <param name="weight">The face's weight, or null for the font's own (<c>usWeightClass</c>).</param>
    /// <param name="italic">Whether the face is italic, or null for the font's own flag.</param>
    /// <returns>This registry.</returns>
    /// <exception cref="ArgumentNullException">A family or the data is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank, or the family already has a face of that
    /// weight and style.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="faceIndex"/> isn't one of the file's faces, or
    /// <paramref name="weight"/> isn't from 1 to 1,000.</exception>
    /// <exception cref="NotSupportedException">The face is one the library can't embed correctly.</exception>
    /// <exception cref="InvalidDataException">The file or the face is damaged.</exception>
    public FontRegistry Register(string family, Stream data, int faceIndex, FontWeight? weight = null, bool? italic = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        Check(family, weight);
        FontCollection.CheckIndex(faceIndex);
        using var copy = new MemoryStream();
        data.CopyTo(copy);
        return Add(family, TrueTypeFont.Load(copy.GetBuffer().AsSpan(0, (int)copy.Length), faceIndex), weight, italic);
    }

    /// <summary>Registers face <paramref name="faceIndex"/> of the TrueType or OpenType collection (.ttc or .otc) at
    /// <paramref name="path"/>, or of a single font, whose only face is 0, as a face of <paramref name="family"/>
    /// (spec FC-01). <see cref="ReadFaces(string)"/> tells which index is which.</summary>
    /// <remarks>These overloads take the face's index third, where those without it take the weight: a third argument
    /// of <c>0</c> is face 0, and one of <c>default</c> doesn't compile, as it fits both. Pass the weight as
    /// <c>null</c>, or by name, as in <c>weight: default</c>.</remarks>
    /// <param name="family">The family's name, which documents ask for. Families compare by ordinal, ignoring case.</param>
    /// <param name="path">The font file's path.</param>
    /// <param name="faceIndex">The face's index in the file, from 0.</param>
    /// <param name="weight">The face's weight, or null for the font's own (<c>usWeightClass</c>).</param>
    /// <param name="italic">Whether the face is italic, or null for the font's own flag.</param>
    /// <returns>This registry.</returns>
    /// <exception cref="ArgumentNullException">A family or the data is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="family"/> is blank, or the family already has a face of that
    /// weight and style.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="faceIndex"/> isn't one of the file's faces, or
    /// <paramref name="weight"/> isn't from 1 to 1,000.</exception>
    /// <exception cref="NotSupportedException">The face is one the library can't embed correctly.</exception>
    /// <exception cref="InvalidDataException">The file or the face is damaged.</exception>
    /// <exception cref="IOException">The file can't be read, such as when it doesn't exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be read.</exception>
    public FontRegistry Register(string family, string path, int faceIndex, FontWeight? weight = null, bool? italic = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        Check(family, weight);
        FontCollection.CheckIndex(faceIndex);
        return Add(family, TrueTypeFont.Load(File.ReadAllBytes(path), faceIndex), weight, italic);
    }

    /// <summary>
    /// The faces of the TrueType or OpenType font file at <paramref name="path"/>, in index order: a single font's one
    /// face, or every face of a collection (.ttc or .otc), none registered (spec FC-02). Only the parts that describe
    /// the faces are read from the file: its header, each face's table directory, and parts of its <c>name</c>,
    /// <c>OS/2</c>, <c>head</c> and <c>cmap</c> tables.
    /// A face damaged in those tables, or missing a table every font needs, has a
    /// <see cref="FontFaceInfo.DamageReason"/>; damage elsewhere is found only by <c>Register</c>, which can refuse a
    /// face listed as usable.
    /// </summary>
    /// <param name="path">The font file's path.</param>
    /// <returns>Each face, with the index <c>Register</c> takes.</returns>
    /// <exception cref="NotSupportedException">The file is a web font.</exception>
    /// <exception cref="InvalidDataException">The file isn't a font, its header or a face's directory is damaged, or it
    /// lists more faces, or repeats more parts, than its size holds.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty.</exception>
    /// <exception cref="IOException">The file can't be read, such as when it doesn't exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The file may not be read.</exception>
    public static IReadOnlyList<FontFaceInfo> ReadFaces(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        // Unbuffered, so only the parts the listing asks for are read.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0);
        return FontFaceReader.Read(file);
    }

    /// <summary>
    /// The faces of the TrueType or OpenType font file in <paramref name="data"/>, in index order: a single font's one
    /// face, or every face of a collection (.ttc or .otc), none registered (spec FC-02). Only the parts that describe
    /// the faces are read: the file's header, each face's table directory, and parts of its <c>name</c>, <c>OS/2</c>,
    /// <c>head</c> and <c>cmap</c> tables.
    /// A face damaged in those tables, or missing a table every font needs, has a
    /// <see cref="FontFaceInfo.DamageReason"/>; damage elsewhere is found only by <c>Register</c>, which can refuse a
    /// face listed as usable.
    /// </summary>
    /// <param name="data">The font file.</param>
    /// <returns>Each face, with the index <c>Register</c> takes.</returns>
    /// <exception cref="NotSupportedException">The file is a web font.</exception>
    /// <exception cref="InvalidDataException">The file isn't a font, its header or a face's directory is damaged, or it
    /// lists more faces, or repeats more parts, than its size holds.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
    public static IReadOnlyList<FontFaceInfo> ReadFaces(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return FontFaceReader.Read(new MemoryStream(data, writable: false));
    }

    /// <summary>
    /// The faces of the TrueType or OpenType font file in <paramref name="data"/>, in index order: a single font's one
    /// face, or every face of a collection (.ttc or .otc), none registered (spec FC-02). The stream is copied from its
    /// position to its end, as <c>Register</c> reads it, and the faces are listed from only the parts of the copy that
    /// describe them: its header, each face's table directory, and parts of its <c>name</c>, <c>OS/2</c>, <c>head</c>
    /// and <c>cmap</c> tables.
    /// A face damaged in those tables, or missing a table every font needs, has a
    /// <see cref="FontFaceInfo.DamageReason"/>; damage elsewhere is found only by <c>Register</c>, which can refuse a
    /// face listed as usable.
    /// </summary>
    /// <param name="data">The font file. The stream is read from its position to its end, and isn't disposed.</param>
    /// <returns>Each face, with the index <c>Register</c> takes.</returns>
    /// <exception cref="NotSupportedException">The file is a web font.</exception>
    /// <exception cref="InvalidDataException">The file isn't a font, its header or a face's directory is damaged, or it
    /// lists more faces, or repeats more parts, than its size holds.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="data"/> is null.</exception>
    /// <exception cref="IOException">The stream can't be read, or holds more than a <see cref="MemoryStream"/> can,
    /// about 2 GB.</exception>
    public static IReadOnlyList<FontFaceInfo> ReadFaces(Stream data)
    {
        ArgumentNullException.ThrowIfNull(data);
        using var copy = new MemoryStream();
        data.CopyTo(copy);
        copy.Position = 0;
        return FontFaceReader.Read(copy);
    }

    /// <summary>
    /// The face a request gets (L-09), or null when the family isn't registered. An italic request uses the family's
    /// italic faces if it has any, and otherwise its upright ones; an upright request the other way round. The weight
    /// is then chosen among them by CSS Fonts Level 4. The match is substituted when the style or weight differs.
    /// </summary>
    internal FontMatch? Match(string family, int weight, bool italic)
    {
        lock (_lock)
        {
            if (!_faces.TryGetValue(family, out var faces))
            {
                return null;
            }

            var styled = faces.Where(face => face.Italic == italic).ToList();
            var styleSubstituted = styled.Count == 0;
            if (styleSubstituted)
            {
                styled = faces;
            }

            var chosen = WeightMatching.Choose(weight, [.. styled.Select(face => face.Weight)]);
            return new FontMatch(styled.First(face => face.Weight == chosen), styleSubstituted || chosen != weight);
        }
    }

    private static void Check(string family, FontWeight? weight)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        if (weight is { } value && (int)value is < 1 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(weight), value, "A weight must be from 1 to 1,000.");
        }
    }

    private FontRegistry Add(string family, TrueTypeFont font, FontWeight? weight, bool? italic)
    {
        var faceWeight = weight is { } value ? (int)value : TrueTypeFont.RegisteredWeight(font.WeightClass);
        var face = new FontFace(family, faceWeight, italic ?? font.IsItalic, font);
        lock (_lock)
        {
            if (!_faces.TryGetValue(family, out var faces))
            {
                faces = [];
                _faces.Add(family, faces);
                _families.Add(family);
            }

            if (faces.Exists(existing => existing.Weight == face.Weight && existing.Italic == face.Italic))
            {
                throw new ArgumentException(
                    $"The family '{family}' already has a{(face.Italic ? "n italic" : "n upright")} face of weight {face.Weight}.",
                    nameof(family));
            }

            faces.Add(face);
        }

        return this;
    }
}
