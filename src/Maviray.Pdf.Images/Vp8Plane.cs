namespace Maviray.Pdf.Imaging;

/// <summary>
/// One plane of a WebP's lossy image, as it is built from the top (RFC 6386, sections 12 and 15): the last three rows of
/// macroblocks. A macroblock is built in a block of its own, together with the samples around it that predict it, which the loop
/// filter hasn't changed yet.
/// </summary>
/// <param name="size">The side of a macroblock in samples: 16, or 8 for chroma.</param>
/// <param name="columns">The macroblocks in a row.</param>
internal sealed class Vp8Plane(int size, int columns)
{
    /// <summary>The distance from a row of <see cref="Block"/> to the next.</summary>
    public const int BlockStride = 32;

    // The last subblock in a row takes this many samples more from the row above.
    private const int Beyond = 4;

    // What is taken to be around the image. The corner of the first macroblock in each lower row is as what is on its left.
    private const byte OutsideAbove = 127;
    private const byte OutsideLeft = 129;

    private const int KeptRows = 3;

    // The corner, and then the last line of the row above, without the filter.
    private readonly byte[] _above = Outside(1 + (size * columns) + Beyond);
    private int _top = -KeptRows * size;

    /// <summary>The samples, from the row before the last but one. The last row's start at <see cref="LastRow"/>.</summary>
    public byte[] Samples { get; } = new byte[KeptRows * size * size * columns];

    /// <summary>The samples in a line.</summary>
    public int Stride { get; } = size * columns;

    /// <summary>Where the last row of macroblocks starts in <see cref="Samples"/>.</summary>
    public int LastRow { get; } = (KeptRows - 1) * size * size * columns;

    /// <summary>The macroblock that is being built. Its first line is what is above it, and the first of each line what is on its
    /// left.</summary>
    public byte[] Block { get; } = new byte[BlockStride * (size + 1)];

    /// <summary>A line of samples of the image. Only those of the last three rows of macroblocks are kept.</summary>
    public ReadOnlySpan<byte> Line(int line) => Samples.AsSpan(Stride * (line - _top), Stride);

    /// <summary>Starts a row of macroblocks below the last one.</summary>
    public void StartRow()
    {
        Samples.AsSpan(size * Stride).CopyTo(Samples);
        _top += size;
        for (var y = 1; y <= size; y++)
        {
            Block[y * BlockStride] = OutsideLeft;
        }
    }

    /// <summary>Puts what is above the row's next macroblock into <see cref="Block"/>. What is on its left is there.</summary>
    public void StartBlock(int column) => _above.AsSpan(column * size, 1 + size + Beyond).CopyTo(Block);

    /// <summary>Takes the macroblock from <see cref="Block"/>.</summary>
    public void EndBlock(int column)
    {
        for (var y = 0; y < size; y++)
        {
            var row = Block.AsSpan((y + 1) * BlockStride, 1 + size);
            row[1..].CopyTo(Samples.AsSpan(LastRow + (y * Stride) + (column * size)));
            row[0] = row[size];
        }
    }

    /// <summary>Keeps the row's last line for the next row, before the filter changes it.</summary>
    public void EndRow()
    {
        Samples.AsSpan(Samples.Length - Stride).CopyTo(_above.AsSpan(1));
        _above[0] = OutsideLeft;
        _above.AsSpan(1 + Stride).Fill(Samples[^1]);
    }

    private static byte[] Outside(int length)
    {
        var line = new byte[length];
        Array.Fill(line, OutsideAbove);
        return line;
    }
}
