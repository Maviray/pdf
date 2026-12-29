using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class RasterImageTests
{
    private const string NotRead = "The image isn't a JPEG, PNG, WebP, GIF, BMP or TIFF file.";

    [Fact]
    public void ItKnowsTheFormatBySignature()
    {
        var jpeg = new TestJpegBuilder().Tables().Frame(48, 32).Scan(1, 2, 3).End().Build();
        Assert.IsType<JpegImage>(RasterImage.Read(jpeg));

        var png = new TestPngBuilder(4, 2, 2, 8).Build();
        Assert.IsType<PngImage>(RasterImage.Read(png));

        var webP = TestWebP.File(TestWebP.Chunk("VP8L", TestVp8lWriter.OneColour(1, 1, 0xFF336699)));
        Assert.Equal("LosslessWebPImage", RasterImage.Read(webP).GetType().Name);
        var gif = new TestGifBuilder(1, 1, (255, 0, 0), (0, 0, 255)).Pixels(1).Build();
        Assert.Equal("GifImage", RasterImage.Read(gif).GetType().Name);
        Assert.Equal("BmpImage", RasterImage.Read(new TestBmpBuilder(1, 1, 24).Values(0xFF0000).Build()).GetType().Name);
        var tiff = new TestTiffBuilder().Page(1, 1, 8, 1, 7).Build();
        Assert.Equal("TiffImage", RasterImage.Read(tiff).GetType().Name);

        foreach (var file in new byte[][] { [], png[..7], [0xFF, 0xD8], webP[..11], gif[..5], [(byte)'B'], tiff[..3], ImageFormatsTests.HeicStart() })
        {
            Assert.Equal(NotRead, Assert.Throws<NotSupportedException>(() => RasterImage.Read(file)).Message);
        }

        Assert.Throws<ArgumentNullException>(() => RasterImage.Read(null!));
    }
}
