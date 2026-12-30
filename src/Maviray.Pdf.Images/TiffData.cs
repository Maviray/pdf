namespace Maviray.Pdf.Imaging;

/// <summary>
/// Gives the bytes of a TIFF page's strips or tiles in their order, decompressed (spec TF-02). One reads every strip of a
/// page, one after another, so that its tables are made once.
/// </summary>
/// <param name="segmentName">The page's <see cref="TiffPage.SegmentName"/>, for messages.</param>
internal abstract class TiffData(string segmentName) : IDisposable
{
    /// <summary>The number of the strip that is read, from 0.</summary>
    protected int Segment { get; private set; }

    /// <summary>What reads the data of <paramref name="page"/>.</summary>
    public static TiffData For(TiffPage page) => page.Compression switch
    {
        TiffPage.Huffman or TiffPage.Group3 or TiffPage.Group4 => new TiffFaxData(page),
        TiffPage.Jpeg => new TiffJpegData(page),
        var compression => For(compression, page.SegmentName),
    };

    /// <summary>What reads data of <paramref name="compression"/>, one that <see cref="TiffPage"/> lets through and that
    /// doesn't depend on its other fields.</summary>
    public static TiffData For(int compression, string segmentName) => compression switch
    {
        TiffPage.Lzw => new TiffLzwData(segmentName),
        TiffPage.Deflate or TiffPage.OldDeflate => new TiffInflatedData(segmentName),
        TiffPage.PackBits => new TiffPackedData(segmentName),
        _ => new TiffStoredData(segmentName),
    };

    /// <summary>Starts the next strip or tile.</summary>
    /// <param name="data">Its bytes in the file.</param>
    /// <param name="segment">Its number, from 0.</param>
    /// <exception cref="NotSupportedException">The data is of a kind that the library doesn't read.</exception>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public void Start(ReadOnlyMemory<byte> data, int segment)
    {
        Segment = segment;
        Start(data);
    }

    /// <summary>Fills <paramref name="bytes"/> with the next ones of the strip.</summary>
    /// <exception cref="InvalidDataException">The data ends before that, or is damaged.</exception>
    public abstract void Read(Span<byte> bytes);

    /// <summary>Looks at what follows the last byte that the page needs, where that can tell whether the data is whole.</summary>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public virtual void End()
    {
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected abstract void Start(ReadOnlyMemory<byte> data);

    protected virtual void Dispose(bool disposing)
    {
    }

    protected InvalidDataException EndsEarly() => TiffPage.EndsEarly(segmentName, Segment);

    /// <summary>The error for damaged data, with what is wrong with the strip.</summary>
    protected InvalidDataException Damaged(string problem) => TiffPages.Damaged($"its {segmentName} {Segment + 1} {problem}");
}
