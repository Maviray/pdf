namespace Maviray.Pdf.Imaging;

/// <summary>
/// What a writer did to a picture's pixels so that they take less data (RFC 9649, section 3.5), undone a row at a time from
/// the top.
/// </summary>
/// <param name="width">The width of the rows that it gives.</param>
internal abstract class Vp8lTransform(int width)
{
    /// <summary>The width of the rows that it gives.</summary>
    public int Width { get; } = width;

    /// <summary>The width of the rows that it takes, no larger.</summary>
    public virtual int StoredWidth => Width;

    /// <summary>Undoes row <paramref name="y"/>, whose first <see cref="StoredWidth"/> pixels are the ones to undo.</summary>
    public abstract void Undo(Span<uint> row, int y);

    /// <summary>The blocks along a side of <paramref name="size"/> pixels, when a block's side is 2 to the power of
    /// <paramref name="bits"/>. The last can reach past the picture.</summary>
    internal static int Blocks(int size, int bits) => (size + (1 << bits) - 1) >> bits;

    /// <summary>The sums of two pixels' four values, each modulo 256.</summary>
    protected static uint Add(uint a, uint b) =>
        (((a & 0xFF00FF00) + (b & 0xFF00FF00)) & 0xFF00FF00) | (((a & 0x00FF00FF) + (b & 0x00FF00FF)) & 0x00FF00FF);
}
