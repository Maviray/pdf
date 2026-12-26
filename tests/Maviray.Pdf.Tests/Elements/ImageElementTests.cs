using System.Diagnostics;
using System.Reflection;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Layout;

namespace Maviray.Pdf.Tests.Elements;

// The Image element (spec IM-03, IM-04): its size by its fit, its own size, and how it pages.
public sealed class ImageElementTests
{
    private static RasterImage Jpeg(int width = 48, int height = 32, ushort xDpi = 72, ushort yDpi = 72, ushort? orientation = null)
    {
        var builder = new TestJpegBuilder().Jfif(1, xDpi, yDpi);
        if (orientation is { } turn)
        {
            builder.Exif(turn);
        }

        return RasterImage.Read(builder.Tables().Frame(width, height).Scan(1).End().Build());
    }

    [Fact]
    public void EachFitInAFixedSpace()
    {
        var image = Jpeg();

        var (tall, tallCalls) = ElementCanvas.Draw(new ImageElement(image, ImageFit.Width), new Size(100, 70));
        Assert.Equal(Fit.Full, tall.Fit);
        Assert.Equal(100, tall.Size.Width);
        Assert.Equal(100 * 32 / 48.0, tall.Size.Height, 9);
        var call = Assert.Single(tallCalls);
        Assert.Equal(("Image", 0d, 0d, 100d), (call.Kind, call.X, call.Y, call.Width));
        Assert.Equal(100 * 32 / 48.0, call.Height, 9);
        Assert.Same(image, call.Image);

        var short_ = new ImageElement(image, ImageFit.Width).Measure(new Size(100, 40), new PageContext(1, 1, isRenderPass: true));
        Assert.Equal(Fit.None, short_.Fit);
        Assert.Equal(100 * 32 / 48.0, short_.Needed!.Value.Height, 9);

        var (contain, containCalls) = ElementCanvas.Draw(new ImageElement(image, ImageFit.Contain), new Size(100, 40));
        Assert.Equal((Fit.Full, new Size(60, 40)), (contain.Fit, contain.Size));
        Assert.Equal(("Image", 0d, 0d, 60d, 40d), Box(Assert.Single(containCalls)));

        var (stretch, stretchCalls) = ElementCanvas.Draw(new ImageElement(image, ImageFit.Stretch), new Size(100, 40));
        Assert.Equal((Fit.Full, new Size(100, 40)), (stretch.Fit, stretch.Size));
        Assert.Equal(("Image", 0d, 0d, 100d, 40d), Box(Assert.Single(stretchCalls)));
    }

    [Fact]
    public void AtAnInfiniteWidthTheOwnSize()
    {
        var space = new Size(double.PositiveInfinity, 742);

        Assert.Equal(new Size(48, 32), new ImageElement(Jpeg(), ImageFit.Width).Measure(space, Page()).Size);
        Assert.Equal(new Size(24, 16), new ImageElement(Jpeg(xDpi: 144, yDpi: 144), ImageFit.Width).Measure(space, Page()).Size);
        Assert.Equal(new Size(48, 32), new ImageElement(Jpeg(), ImageFit.Contain).Measure(space, Page()).Size);
        Assert.Equal(new Size(48, 742), new ImageElement(Jpeg(), ImageFit.Stretch).Measure(space, Page()).Size);
    }

    [Fact]
    public void OrientationSixSwapsTheAxesWithTheirResolutions()
    {
        var element = new ImageElement(Jpeg(xDpi: 72, yDpi: 144, orientation: 6), ImageFit.Width);

        Assert.Equal(new Size(16, 48), element.OwnSize);
        Assert.Equal(new Size(16, 48), element.Measure(new Size(double.PositiveInfinity, 742), Page()).Size);
    }

    [Theory]
    [InlineData(ImageFit.Contain)]
    [InlineData(ImageFit.Stretch)]
    public void ContainAndStretchMoveOnWithNoHeight(ImageFit fit)
    {
        var element = new ImageElement(Jpeg(), fit);

        foreach (var height in new[] { 0, 1e-7 })
        {
            var measurement = element.Measure(new Size(100, height), Page());
            Assert.Equal(Fit.None, measurement.Fit);
            Assert.Same(element, measurement.Source);
            Assert.Equal(new Size(100, 100 * 32 / 48.0), measurement.Needed);
        }

        var low = element.Measure(new Size(100, 5), Page());
        Assert.Equal((Fit.Full, 5d), (low.Fit, low.Size.Height));
    }

    [Fact]
    public void ASizeThatRoundsToZeroDrawsNothing()
    {
        var (tiny, tinyCalls) = ElementCanvas.Draw(new ImageElement(Jpeg(), ImageFit.Stretch), new Size(0.00004, 40));
        Assert.Equal(Fit.Full, tiny.Fit);
        Assert.Empty(tinyCalls);

        var (_, calls) = ElementCanvas.Draw(new ImageElement(Jpeg(), ImageFit.Stretch), new Size(0.00005, 40));
        Assert.Single(calls);
    }

    // P4.2 review, minor 1: an image with no ignored colour profile draws without building the element path that only
    // the diagnostic needs (IC-05). In a document that scales images down, only a file's first draw does (P4.8 plan,
    // ruling 8).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADrawWithNoIgnoredProfileAllocatesNothing(bool keepsImagePlaces)
    {
        SkipUnlessOptimized();
        var element = new ImageElement(Jpeg(), ImageFit.Width);
        var page = new PageContext(1, 1, isRenderPass: true, new DiagnosticSink(_ => { }, keepsImagePlaces: keepsImagePlaces));
        element.Draw(new Size(100, 70), NullCanvas.Instance, page);

        var before = GC.GetAllocatedBytesForCurrentThread();
        element.Draw(new Size(100, 70), NullCanvas.Instance, page);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData(ImageFit.Width)]
    [InlineData(ImageFit.Contain)]
    [InlineData(ImageFit.Stretch)]
    public void ItSatisfiesTheElementContract(ImageFit fit) =>
        ElementContract.Check(() => new ImageElement(Jpeg(), fit), new Size(495, 742), new Size(200, 95), new Size(495, 15));

    [Fact]
    public void ItIsNamedImage() => Assert.Equal("Image", new ImageElement(Jpeg(), ImageFit.Width).Name);

    private static PageContext Page() => new(1, 1, isRenderPass: true);

    private static void SkipUnlessOptimized() =>
        Assert.SkipWhen(
            typeof(ImageElement).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled == true,
            "Maviray.Pdf was built without optimization; run the tests with -c Release to measure allocations.");

    private static (string, double, double, double, double) Box(Drawing.CanvasCall call) => (call.Kind, call.X, call.Y, call.Width, call.Height);
}
