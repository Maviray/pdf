namespace Maviray.Pdf.Imaging;

/// <summary>
/// The strips or tiles of a JPEG page (spec TF-05, after Adobe's TIFF Technical Note 2): each a JPEG file, whose tables can be in
/// the page's <c>JPEGTables</c>. The page's fields say what its components hold, and nothing in the JPEG does.
/// </summary>
/// <param name="page">The page.</param>
internal sealed class TiffJpegData(TiffPage page) : TiffData(page.SegmentName)
{
    private JpegSamples? _samples;
    private int _row;

    /// <summary>A strip or tile as a JPEG file of its own, with the tables that it needs, and without metadata.</summary>
    /// <param name="page">The page.</param>
    /// <param name="data">The strip's bytes in the file.</param>
    /// <param name="segment">Its number, from 0.</param>
    /// <exception cref="NotSupportedException">It is of a kind that the library doesn't read.</exception>
    /// <exception cref="InvalidDataException">It is damaged, or isn't one of the page's.</exception>
    public static JpegImage Jpeg(TiffPage page, ReadOnlyMemory<byte> data, int segment)
    {
        if (!data.Span.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            throw Damaged("isn't a JPEG");
        }

        JpegImage jpeg;
        try
        {
            jpeg = JpegImage.WithoutMetadata([0xFF, 0xD8, .. page.JpegTables.Span, .. data.Span[2..]]);
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException($"{Unread(page, segment)}. {error.Message}", error);
        }
        catch (NotSupportedException error)
        {
            throw new NotSupportedException($"{Unread(page, segment)}. {error.Message}", error);
        }

        var (channels, rows) = (page.InPlanes ? 1 : page.Channels, page.RowsOf(segment));
        if (jpeg.Components != channels)
        {
            throw Damaged($"is a JPEG of {jpeg.Components} {(jpeg.Components == 1 ? "channel" : "channels")}, not {channels}");
        }

        if (jpeg.PixelWidth != page.SegmentWidth || jpeg.PixelHeight < rows || jpeg.PixelHeight > page.StoredRows)
        {
            throw Damaged($"is a JPEG of {jpeg.PixelWidth} by {jpeg.PixelHeight} pixels, not {page.SegmentWidth} by {rows}");
        }

        return jpeg;

        InvalidDataException Damaged(string problem) => TiffPages.Damaged($"its {page.SegmentName} {segment + 1} {problem}");
    }

    /// <summary>A strip or tile, decoded.</summary>
    /// <inheritdoc cref="Jpeg"/>
    public static JpegSamples Decode(TiffPage page, ReadOnlyMemory<byte> data, int segment)
    {
        var jpeg = Jpeg(page, data, segment);
        try
        {
            return JpegDecoder.Decode(jpeg, page.Colours == TiffColours.YCbCr ? JpegColours.YCbCr : JpegColours.AsStored);
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException($"{Unread(page, segment)}. The JPEG is damaged: {error.Message}.", error);
        }
        catch (NotSupportedException error)
        {
            throw new NotSupportedException($"{Unread(page, segment)}: {error.Message}.", error);
        }
    }

    public override void Read(Span<byte> bytes)
    {
        for (; !bytes.IsEmpty; bytes = bytes[page.SegmentRowBytes..])
        {
            _samples!.CopyRow(_row++, bytes[..page.SegmentRowBytes]);
        }
    }

    protected override void Start(ReadOnlyMemory<byte> data) => (_samples, _row) = (Decode(page, data, Segment), 0);

    private static string Unread(TiffPage page, int segment) => $"The TIFF's {page.SegmentName} {segment + 1} can't be read";
}
