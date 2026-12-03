using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

public sealed class ImageResourcesTests
{
    [Fact]
    public void EachDigestIsWrittenOnceAndNamedByFirstUse()
    {
        var a = new TestJpegBuilder().Tables().Frame(48, 32).Scan(1).End().Build();
        var b = new TestJpegBuilder().Tables().Frame(48, 32).Scan(2).End().Build();
        var destination = new MemoryStream();
        using (var file = new PdfFileWriter(destination, new PdfWriterOptions()))
        {
            var images = new ImageResources(file);

            var first = images.Use(RasterImage.Read(a));
            var again = images.Use(RasterImage.Read(a));
            var second = images.Use(RasterImage.Read(b));

            Assert.Equal("Im1", first.Name.Value);
            Assert.Equal(first, again);
            Assert.Equal("Im2", second.Name.Value);
            Assert.NotEqual(first.Reference.ObjectNumber, second.Reference.ObjectNumber);

            // Each was written at its first use: closing now would throw for an object reserved and not yet written.
            file.Close(first.Reference);
        }

        var structure = PdfFileStructure.Parse(destination.ToArray());
        Assert.Equal(3, structure.Offsets.Count); // the free entry and two images
    }
}
