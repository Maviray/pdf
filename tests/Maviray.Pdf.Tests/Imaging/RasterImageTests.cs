using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class RasterImageTests
{
    private const string Neither = "The image is neither a JPEG nor a PNG file.";

    [Fact]
    public void ItKnowsTheFormatBySignature()
    {
        var jpeg = new TestJpegBuilder().Tables().Frame(48, 32).Scan(1, 2, 3).End().Build();
        Assert.IsType<JpegImage>(RasterImage.Read(jpeg));

        var png = new TestPngBuilder(4, 2, 2, 8).Build();
        Assert.IsType<PngImage>(RasterImage.Read(png));
        Assert.Equal(Neither, Assert.Throws<NotSupportedException>(() => RasterImage.Read(png[..7])).Message);

        Assert.Equal(Neither, Assert.Throws<NotSupportedException>(() => RasterImage.Read("GIF89a\x01\x00\x01\x00"u8.ToArray())).Message);
        Assert.Equal(Neither, Assert.Throws<NotSupportedException>(() => RasterImage.Read([])).Message);
        Assert.Equal(Neither, Assert.Throws<NotSupportedException>(() => RasterImage.Read([0xFF, 0xD8])).Message);
        Assert.Throws<ArgumentNullException>(() => RasterImage.Read(null!));
    }
}
