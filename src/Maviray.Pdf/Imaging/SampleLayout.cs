namespace Maviray.Pdf.Imaging;

/// <summary>
/// How a <see cref="DecodedImage"/>'s samples are stored: rows from the top, each padded to the byte with 0 bits, and a soft
/// mask, if any, apart from them.
/// </summary>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="Channels">The samples of a pixel: 1 for grey or a palette's index, 3 for RGB, 4 for CMYK with 0 as no ink.</param>
/// <param name="BitDepth">The bits of a sample: 1, 2, 4, 8, or 16 big-endian.</param>
/// <param name="MaskBits">The bits of the mask's sample: 8, 16 big-endian, or 0 without a mask.</param>
/// <param name="Palette">A palette's colours, three bytes each, or empty.</param>
internal readonly record struct SampleLayout(int Width, int Height, int Channels, int BitDepth, int MaskBits, ReadOnlyMemory<byte> Palette)
{
    /// <summary>
    /// How the samples are held once expanded to be scaled (spec DS-05): those of 16 bits as they are, and all others at 8
    /// bits, with the colours of a palette in place of its indices.
    /// </summary>
    public SampleFormat Expanded => new(Palette.IsEmpty ? Channels : 3, BitDepth == 16 ? 2 : 1, MaskBits / 8);

    /// <summary>The bytes of a row, without the mask.</summary>
    public long RowBytes => (((long)Width * Channels * BitDepth) + 7) / 8;

    /// <summary>The bytes of every row and of the mask. No size that a header gives overflows it.</summary>
    public UInt128 Size => (UInt128)(uint)Height * ((ulong)RowBytes + ((ulong)(uint)Width * (uint)(MaskBits / 8)));
}
