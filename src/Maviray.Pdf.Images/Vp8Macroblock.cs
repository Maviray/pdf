namespace Maviray.Pdf.Imaging;

/// <summary>What a WebP's lossy data says of a macroblock, which is 16 by 16 pixels: how it is predicted, and what is added to
/// that. One object holds each in turn.</summary>
internal sealed class Vp8Macroblock
{
    /// <summary>The blocks of 4 by 4 samples: 16 of luma, 4 of blue chroma and 4 of red.</summary>
    public const int Blocks = 24;

    /// <summary>The coefficients of a block.</summary>
    public const int BlockLength = 16;

    /// <summary>The segment, from 0 to 3, which decides the quantizers and the loop filter's level.</summary>
    public int Segment { get; set; }

    /// <summary>Whether it is marked as without coefficients.</summary>
    public bool IsSkipped { get; set; }

    /// <summary>How luma is predicted: as a whole, or by <see cref="Subblocks"/>.</summary>
    public Vp8Mode Luma { get; set; }

    /// <summary>How both planes of chroma are predicted.</summary>
    public Vp8Mode Chroma { get; set; }

    /// <summary>How each block of luma is predicted, where <see cref="Luma"/> is <see cref="Vp8Mode.Subblocks"/>.</summary>
    public Vp8Mode[] Subblocks { get; } = new Vp8Mode[16];

    /// <summary>The coefficients of each block, multiplied by their quantizers, in rows from the top.</summary>
    public short[] Coefficients { get; } = new short[Blocks * BlockLength];

    /// <summary>A bit for each block, the lowest for the first: whether it has coefficients. A block that writes out sixteen
    /// zeros has.</summary>
    public int Coded { get; set; }

    /// <summary>Whether luma has a mode for each subblock.</summary>
    public bool HasSubblocks => Luma == Vp8Mode.Subblocks;
}
