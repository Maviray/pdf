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

    // P4.2 plan, ruling 6: a profile is written before the image that first uses it, under a number reserved after the
    // image's, and later images and calls get the same object.
    [Fact]
    public void AProfileIsWrittenWithTheFirstImageThatUsesIt()
    {
        var plain = new TestJpegBuilder().Tables().Frame(48, 32).Scan(1).End().Build();
        var other = new TestJpegBuilder().Tables().Frame(48, 32).Scan(2).End().Build();
        var profiled = RasterImage.Read(ProfiledImages.Jpeg(plain, TestProfiles.DisplayP3V4));
        var destination = new MemoryStream();
        PdfReference profile;
        (PdfName Name, PdfReference Reference) first;
        (PdfName Name, PdfReference Reference) second;
        using (var file = new PdfFileWriter(destination, new PdfWriterOptions()))
        {
            var images = new ImageResources(file);

            first = images.Use(profiled);
            second = images.Use(RasterImage.Read(ProfiledImages.Jpeg(other, TestProfiles.DisplayP3V4)));
            images.Use(RasterImage.Read(plain));
            profile = images.UseProfile(profiled.Profile!);

            // Each was written at its first use: closing now would throw for an object reserved and not yet written.
            file.Close(first.Reference);
        }

        var structure = PdfFileStructure.Parse(destination.ToArray());
        Assert.Equal(5, structure.Offsets.Count); // the free entry, three images and one profile
        Assert.True(structure.Offsets[profile.ObjectNumber] < structure.Offsets[first.Reference.ObjectNumber]);
        Assert.Contains($"/ColorSpace [/ICCBased {profile.ObjectNumber} 0 R]", structure.ObjectText(first.Reference.ObjectNumber), StringComparison.Ordinal);
        Assert.Contains($"/ColorSpace [/ICCBased {profile.ObjectNumber} 0 R]", structure.ObjectText(second.Reference.ObjectNumber), StringComparison.Ordinal);
    }
}
