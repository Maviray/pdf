using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A page of a TIFF file, read at the call (specs TF-01 to TF-05): its fields and all of its data are checked, and what the PDF
/// needs is kept: its strips or tiles as they are stored, its palette and its colour profile. It is written at its own depth,
/// as grey, a palette, RGB or CMYK, with a soft mask where a pixel is transparent. A derived class writes one of fax or JPEG
/// data.
/// </summary>
internal class TiffImage : DecodedImage
{
    protected TiffImage(TiffSource source)
        : base(
            source.Digest, source.Page.Width, source.Page.Height, source.Page.Orientation, source.Page.HorizontalResolution,
            source.Page.VerticalResolution, source.Page.Profile, source.Page.IgnoredProfileReason) => Source = source;

    public override string Format => "TIFF";

    public override SampleLayout Layout => Source.Layout;

    public override int PagesLeftOut => Source.PagesLeftOut;

    public override string FileDigest => Source.FileDigest;

    protected TiffSource Source { get; }

    /// <summary>
    /// Reads the first page of <paramref name="file"/>, which must start with a TIFF's signature. Its others are left out.
    /// </summary>
    /// <inheritdoc cref="Read(byte[], int)"/>
    public static new TiffImage Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var pages = TiffPages.Read(file);
        return Read(file, pages[0], pages.Count - 1);
    }

    /// <summary>Reads a page of <paramref name="file"/>, which must start with a TIFF's signature.</summary>
    /// <param name="file">The file.</param>
    /// <param name="page">The page's number, from 1 to the number of pages.</param>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The file has no page <paramref name="page"/>.</exception>
    /// <exception cref="NotSupportedException">The file or the page is of a kind the library doesn't read, or the page takes
    /// more than 256 MiB decoded.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public static TiffImage Read(byte[] file, int page)
    {
        ArgumentNullException.ThrowIfNull(file);
        var pages = TiffPages.Read(file);
        return page >= 1 && page <= pages.Count
            ? Read(file, pages[page - 1], 0)
            : throw new ArgumentOutOfRangeException(
                nameof(page), page, $"The TIFF has {(pages.Count == 1 ? "1 page" : $"{pages.Count} pages")}, and they count from 1.");
    }

    public override (byte[] Colour, byte[]? Mask) Decode() => Source.Pixels.Decode(Layout);

    private static TiffImage Read(byte[] file, TiffDirectory directory, int pagesLeftOut)
    {
        var page = TiffPage.Read(file, directory);
        var segments = Copy(file, page);
        var pixels = new TiffPixels(page, segments);

        // The whole file is hashed only where it is to be told apart by more than its first page (P4.13 plan, ruling 12).
        var digest = DigestOf(page, segments);
        var fileDigest = pagesLeftOut == 0 ? digest : Convert.ToHexStringLower(SHA256.HashData(file));
        var source = new TiffSource(page, segments, pixels, page.Layout, digest, pagesLeftOut, fileDigest);
        if (TiffFaxImage.Fits(page))
        {
            return new TiffFaxImage(source, TiffFaxImage.Keep(page, segments, pixels));
        }

        if (page.MayBeOneJpeg)
        {
            if (TiffWholeJpeg.Of(page, segments) is not null)
            {
                return new TiffJpegImage(source);
            }

            DecodedImage.CheckSize("TIFF", page.DecodedBytes);
        }

        source = pixels.IsOpaque() ? source with { Layout = page.Layout with { MaskBits = 0 } } : source;
        return page.Compression == TiffPage.Jpeg ? new TiffLossyImage(source) : new TiffImage(source);
    }

    // The strips or tiles, one after another in an array of their own, with the first bit of each byte as its highest.
    private static ReadOnlyMemory<byte>[] Copy(byte[] file, TiffPage page)
    {
        var places = page.Segments;
        var data = new byte[places.Sum(place => place.Length)];
        var segments = new ReadOnlyMemory<byte>[places.Count];
        var at = 0;
        for (var i = 0; i < segments.Length; i++)
        {
            var (start, length) = places[i];
            file.AsSpan(start, length).CopyTo(data.AsSpan(at));
            segments[i] = data.AsMemory(at, length);
            at += length;
        }

        if (page.HasTurnedBits)
        {
            TurnBits(data);
        }

        return segments;
    }

    private static void TurnBits(Span<byte> bytes)
    {
        for (var i = 0; i < bytes.Length; i++)
        {
            var bits = (uint)bytes[i];
            bits = ((bits & 0x55) << 1) | ((bits >> 1) & 0x55);
            bits = ((bits & 0x33) << 2) | ((bits >> 2) & 0x33);
            bytes[i] = (byte)((bits << 4) | (bits >> 4));
        }
    }

    // Tells the page apart by what its picture is made of, and not by the whole file, which would be hashed again for each page
    // of a long scan (P4.13 plan, ruling 11). Each part has its length before it, so that none can pass for another.
    private static string DigestOf(TiffPage page, ReadOnlyMemory<byte>[] segments)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Add(Encoding.UTF8.GetBytes(string.Create(
            CultureInfo.InvariantCulture,
            $"TIFF {page.Width} {page.Height} {page.Bits} {page.Channels} {(int)page.Colours} {page.AlphaChannel} {page.IsAssociated} "
            + $"{page.Compression} {page.IsTwoDimensional} {page.HasPredictor} {page.InPlanes} {page.IsTiled} {page.SegmentWidth} "
            + $"{page.SegmentHeight} {page.BigEndian} "
            + $"{page.Orientation} {page.HorizontalResolution:R} {page.VerticalResolution:R} {page.IgnoredProfileReason}")));
        Add(page.Layout.Palette.Span);
        Add(page.JpegTables.Span);
        Add(page.Profile is { } profile ? profile.Bytes.Span : []);
        foreach (var segment in segments)
        {
            Add(segment.Span);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());

        void Add(ReadOnlySpan<byte> part)
        {
            Span<byte> length = stackalloc byte[sizeof(int)];
            BinaryPrimitives.WriteInt32LittleEndian(length, part.Length);
            hash.AppendData(length);
            hash.AppendData(part);
        }
    }
}
