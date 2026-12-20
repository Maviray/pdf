namespace Maviray.Pdf;

/// <summary>
/// A face of a font file, as <see cref="FontRegistry.ReadFaces(string)"/> lists it, without registering it (spec FC-02):
/// what <see cref="FontRegistry"/> would register it as, read from only the parts of the file that describe it.
/// </summary>
public sealed class FontFaceInfo
{
    internal FontFaceInfo(
        int index, string? family, FontWeight weight, bool italic, int widthClass, string? postScriptName, string? notSupportedReason, string? damageReason)
    {
        Index = index;
        Family = family;
        Weight = weight;
        Italic = italic;
        WidthClass = widthClass;
        PostScriptName = postScriptName;
        NotSupportedReason = notSupportedReason;
        DamageReason = damageReason;
    }

    /// <summary>The face's index in the file, from 0, which <c>Register</c> takes as its face index.</summary>
    public int Index { get; }

    /// <summary>The family as the font names it, from <c>name</c> ID 16, else ID 1, or null when it names none.</summary>
    public string? Family { get; }

    /// <summary>
    /// The weight <c>Register</c> gives the face when it isn't given one: <c>usWeightClass</c> when it is from 1 to
    /// 1,000, else 400, or without <c>OS/2</c> 700 or 400 from <c>head.macStyle</c>.
    /// </summary>
    public FontWeight Weight { get; }

    /// <summary>Whether <c>Register</c> makes the face italic when it isn't told: from <c>fsSelection</c> or
    /// <c>macStyle</c>.</summary>
    public bool Italic { get; }

    /// <summary>The face's width, <c>OS/2.usWidthClass</c>, from 1 to 9, or 5, normal, when the font has no
    /// <c>OS/2</c> or another value.</summary>
    public int WidthClass { get; }

    /// <summary>The face's PostScript name, from <c>name</c> ID 6, or null.</summary>
    public string? PostScriptName { get; }

    /// <summary>
    /// Null when the face can be registered, and otherwise the message of the <see cref="NotSupportedException"/> that
    /// registering it throws: CFF2 outlines, a variable or colour font, no Unicode <c>cmap</c>, or embedding that
    /// <c>fsType</c> forbids. Of this and <see cref="DamageReason"/>, at most one is set: the one <c>Register</c> meets
    /// first.
    /// </summary>
    public string? NotSupportedReason { get; }

    /// <summary>
    /// Null unless the face is damaged in a part the listing reads, and then the message of the
    /// <see cref="InvalidDataException"/> that registering it throws: a table every font needs is missing, or its
    /// <c>name</c>, <c>head</c> or <c>OS/2</c> table or <c>cmap</c>'s encoding records are damaged. Damage in parts the
    /// listing doesn't read is found only by <c>Register</c>, which may meet it first and name it instead.
    /// </summary>
    public string? DamageReason { get; }
}
