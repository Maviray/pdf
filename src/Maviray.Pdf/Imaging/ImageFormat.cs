namespace Maviray.Pdf.Imaging;

/// <summary>
/// An image format that the core knows by its signature and doesn't read (spec IF-01): the <c>Maviray.Pdf.Images</c> package
/// gives it a reader when the caller registers it. Without one, the error for such a file names the package.
/// </summary>
internal sealed class ImageFormat
{
    private readonly Func<ReadOnlySpan<byte>, bool> _starts;

    private ImageFormat(string name, Func<ReadOnlySpan<byte>, bool> starts) => (Name, _starts) = (name, starts);

    public static ImageFormat WebP { get; } =
        new("WebP", file => file.Length >= 12 && file.StartsWith("RIFF"u8) && file[8..].StartsWith("WEBP"u8));

    public static ImageFormat Gif { get; } = new("GIF", file => file.StartsWith("GIF87a"u8) || file.StartsWith("GIF89a"u8));

    public static ImageFormat Bmp { get; } = new("BMP", file => file.StartsWith("BM"u8));

    /// <summary>TIFF in either byte order, and BigTIFF, whose version is 43.</summary>
    public static ImageFormat Tiff { get; } = new("TIFF", file =>
        file.StartsWith("II*\0"u8) || file.StartsWith("MM\0*"u8) || file.StartsWith("II+\0"u8) || file.StartsWith("MM\0+"u8));

    // In the order in which messages name them.
    private static ImageFormat[] All { get; } = [WebP, Gif, Bmp, Tiff];

    /// <summary>The format's name in messages.</summary>
    public string Name { get; }

    /// <summary>
    /// Reads a file that has the format's signature, or is null until the package is registered. Every registration sets the
    /// same reader, so several, or several at once, change nothing.
    /// </summary>
    public Func<byte[], RasterImage>? Reader { get; set; }

    /// <summary>The format whose signature <paramref name="file"/> starts with, or null.</summary>
    public static ImageFormat? Of(ReadOnlySpan<byte> file)
    {
        foreach (var format in All)
        {
            if (format._starts(file))
            {
                return format;
            }
        }

        return null;
    }

    /// <summary>The error for a file of no known format, which names every format that is read.</summary>
    public static NotSupportedException Unknown()
    {
        string[] added = [.. All.Where(format => format.Reader is not null).Select(format => format.Name)];
        return new NotSupportedException(added.Length == 0
            ? RasterImage.NeitherJpegNorPng
            : $"The image isn't a {string.Join(", ", ["JPEG", "PNG", .. added[..^1]])} or {added[^1]} file.");
    }

    /// <summary>Reads <paramref name="file"/> with <see cref="Reader"/>.</summary>
    /// <exception cref="NotSupportedException">The format has no reader, or the reader refuses the file.</exception>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public RasterImage Read(byte[] file) => Reader is { } read
        ? read(file)
        : throw new NotSupportedException(
            $"The image is a {Name} file. The Maviray.Pdf.Images package reads it: add the package, and call ImageFormats.Register() once, when the application starts.");
}
