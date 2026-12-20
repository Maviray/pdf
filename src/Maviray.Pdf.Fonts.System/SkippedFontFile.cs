namespace Maviray.Pdf;

/// <summary>
/// A folder, font file or face that a <see cref="FontCatalog"/> left out, and why (spec SF-03).
/// </summary>
public sealed class SkippedFontFile
{
    internal SkippedFontFile(string path, int? index, string reason)
    {
        Path = path;
        Index = index;
        Reason = reason;
    }

    /// <summary>The full path of the folder or font file.</summary>
    public string Path { get; }

    /// <summary>The face's index in the file, or null when a whole folder or file was left out.</summary>
    public int? Index { get; }

    /// <summary>
    /// Why it was left out: the message of the exception that listing the folder or reading the file threw, the face's
    /// <see cref="FontFaceInfo.NotSupportedReason"/> or <see cref="FontFaceInfo.DamageReason"/>, that the font names no
    /// family, that the catalog lists a face with the same family, weight and style, or that no folder exists at a path
    /// given to <see cref="FontCatalog.Scan(IEnumerable{string})"/>.
    /// </summary>
    public string Reason { get; }
}
