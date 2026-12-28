namespace Maviray.Pdf.Imaging;

/// <summary>
/// How a part of a lossy WebP is predicted from the samples above it and to its left (RFC 6386, sections 8 and 11.2). A
/// macroblock's luma and its chroma take one of the first four, and each subblock of luma one of the first ten.
/// </summary>
internal enum Vp8Mode : byte
{
    /// <summary>Their average.</summary>
    Dc,

    /// <summary>The sample above plus the one to the left, less the one between them.</summary>
    TrueMotion,

    /// <summary>The samples above, down.</summary>
    Vertical,

    /// <summary>The samples to the left, across.</summary>
    Horizontal,

    /// <summary>Down to the left, at 45 degrees.</summary>
    LeftDown,

    /// <summary>Down to the right, at 45 degrees.</summary>
    RightDown,

    /// <summary>Down, a little to the right.</summary>
    VerticalRight,

    /// <summary>Down, a little to the left.</summary>
    VerticalLeft,

    /// <summary>To the right, a little down.</summary>
    HorizontalDown,

    /// <summary>To the right, a little up.</summary>
    HorizontalUp,

    /// <summary>For a macroblock's luma: each of its subblocks has a mode of its own.</summary>
    Subblocks,
}
