namespace Maviray.Pdf.Imaging;

/// <summary>A component of a JPEG's frame: its layout (T.81, A.1.1 and A.2), its tables, and its samples.</summary>
internal sealed class JpegComponent
{
    /// <summary>
    /// The component with sampling factors <paramref name="horizontal"/> and <paramref name="vertical"/>, in a frame of
    /// <paramref name="width"/> by <paramref name="height"/> pixels whose largest factors are <paramref name="widest"/> and
    /// <paramref name="highest"/>.
    /// </summary>
    public JpegComponent(byte id, int horizontal, int vertical, int quantizerTable, int width, int height, int widest, int highest)
    {
        Id = id;
        Horizontal = horizontal;
        Vertical = vertical;
        QuantizerTable = quantizerTable;
        HorizontalStep = widest / horizontal;
        VerticalStep = highest / vertical;
        Width = CeilingOf(width * horizontal, widest);
        Height = CeilingOf(height * vertical, highest);
        OwnBlocksWide = CeilingOf(Width, 8);
        OwnBlocksHigh = CeilingOf(Height, 8);
        BlocksWide = CeilingOf(width, 8 * widest) * horizontal;
        BlocksHigh = CeilingOf(height, 8 * highest) * vertical;
    }

    public byte Id { get; }

    public int Horizontal { get; }

    public int Vertical { get; }

    /// <summary>The number of its quantization table, as the frame header gives it, whether there is one or not.</summary>
    public int QuantizerTable { get; }

    public int HorizontalStep { get; }

    public int VerticalStep { get; }

    /// <summary>Its own samples in a row, without the padding to whole blocks.</summary>
    public int Width { get; }

    /// <summary>Its own rows, without the padding to whole blocks.</summary>
    public int Height { get; }

    /// <summary>The blocks across that hold its own samples: what a scan of it alone sends.</summary>
    public int OwnBlocksWide { get; }

    /// <summary>The blocks down that hold its own samples.</summary>
    public int OwnBlocksHigh { get; }

    /// <summary>The blocks across in whole MCUs.</summary>
    public int BlocksWide { get; }

    /// <summary>The blocks down in whole MCUs.</summary>
    public int BlocksHigh { get; }

    /// <summary>Its quantizers in zigzag order, as they stood at its first scan; null before one.</summary>
    public ushort[]? Quantizers { get; set; }

    /// <summary>Its samples in whole MCUs, once the frame is accepted.</summary>
    public byte[] Samples { get; private set; } = [];

    /// <summary>The DC table of the scan being read.</summary>
    public JpegHuffmanTable? DcTable { get; set; }

    /// <summary>The AC table of the scan being read.</summary>
    public JpegHuffmanTable? AcTable { get; set; }

    /// <summary>The DC value before, in the scan being read (T.81, F.1.1.5.1).</summary>
    public int Prediction { get; set; }

    public void Allocate() => Samples = new byte[BlocksWide * BlocksHigh * InverseDct.BlockSize];

    /// <summary>Writes the samples of a block, by its place in the grid of whole MCUs, from its coefficients.</summary>
    public void Transform(int block, ReadOnlySpan<short> coefficients)
    {
        var (down, across) = Math.DivRem(block, BlocksWide);
        var stride = BlocksWide * 8;
        InverseDct.Transform(coefficients, Quantizers, Samples.AsSpan((down * 8 * stride) + (across * 8)), stride);
    }

    public JpegPlane ToPlane() => new(Samples, BlocksWide * 8, Width, Height, HorizontalStep, VerticalStep);

    private static int CeilingOf(int value, int divisor) => (value + divisor - 1) / divisor;
}
