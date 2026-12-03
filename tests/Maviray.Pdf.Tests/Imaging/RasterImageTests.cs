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

        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13];
        Assert.Equal("The image is a PNG, which the library can't read yet.", Assert.Throws<NotSupportedException>(() => RasterImage.Read(png)).Message);

        Assert.Equal(Neither, Assert.Throws<NotSupportedException>(() => RasterImage.Read("GIF89a\x01\x00\x01\x00"u8.ToArray())).Message);
        Assert.Equal(Neither, Assert.Throws<NotSupportedException>(() => RasterImage.Read([])).Message);
        Assert.Equal(Neither, Assert.Throws<NotSupportedException>(() => RasterImage.Read([0xFF, 0xD8])).Message);
        Assert.Throws<ArgumentNullException>(() => RasterImage.Read(null!));
    }
}
