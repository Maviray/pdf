namespace Maviray.Pdf;

/// <summary>
/// A face that a <see cref="FontCatalog"/> lists: a face of a font file that <see cref="FontRegistry.ReadFaces(string)"/>
/// reports usable, with a family (spec SF-03).
/// </summary>
public sealed class FontCatalogFace
{
    internal FontCatalogFace(string path, int index, string family, FontWeight weight, bool italic)
    {
        Path = path;
        Index = index;
        Family = family;
        Weight = weight;
        Italic = italic;
    }

    /// <summary>The font file's full path, under the folder it was found in, even when the file is a link.</summary>
    public string Path { get; }

    /// <summary>The face's index in the file, from 0, which <c>Register</c> takes as its face index.</summary>
    public int Index { get; }

    /// <summary>
    /// The face's family, spelled as the catalog's first face of the family spells it, so a family's faces share one
    /// spelling. Families compare by ordinal, ignoring case, as the registry's do.
    /// </summary>
    public string Family { get; }

    /// <summary>The weight <c>Register</c> gives the face, as <see cref="FontFaceInfo.Weight"/>.</summary>
    public FontWeight Weight { get; }

    /// <summary>Whether <c>Register</c> makes the face italic, as <see cref="FontFaceInfo.Italic"/>.</summary>
    public bool Italic { get; }
}
