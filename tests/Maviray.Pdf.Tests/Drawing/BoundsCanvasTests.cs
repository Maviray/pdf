using System.Diagnostics;
using System.Reflection;
using Maviray.Pdf.Drawing;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Drawing;

// The bounds of what a link's child draws, and the links it holds, through transforms (P3.18 plan, ruling 5).
public sealed class BoundsCanvasTests
{
    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly LinkTarget Target = new AddressTarget("https://example.com/");

    // Turned a quarter about its centre (50, 20), the 100 x 40 box stands 40 wide and 100 tall around the same centre.
    [Fact]
    public void TheBoundsOfATurnedFillAreItsTurnedBox()
    {
        var (recording, bounds) = Open();

        bounds.PushTransform(Transform.Translation(-50, -20).Then(Transform.Rotation(90)).Then(Transform.Translation(50, 20)));
        bounds.FillRectangle(0, 0, 100, 40, Red);
        bounds.PopTransform();

        Assert.Equal((30d, -30d, 40d, 100d), bounds.Box);
        Assert.Single(recording.Pages[0].Calls, call => call.Kind == "Rectangle");
    }

    // A quarter turn about the offset (5, 5) maps (x, y) to (10 - y, x): the link's own rectangle, with that map moved
    // by the offset, is what the outer canvas gets.
    [Fact]
    public void AHeldLinkKeepsTheTransformItWasAddedIn()
    {
        var (recording, bounds) = Open();

        bounds.PushOffset(5, 5);
        bounds.PushTransform(Transform.Rotation(90));
        bounds.AddLink(0, 0, 10, 20, Target, Transform.Identity);
        bounds.PopTransform();
        bounds.PopOffset();
        bounds.Flush();

        var link = Assert.Single(recording.Pages[0].Calls, call => call.Kind == "Link");
        Assert.Equal(new CanvasCall("Link", 0, 0, 10, 20, Target: Target, Transform: new Transform(0, 1, -1, 0, 5, 5)), link);
    }

    [Fact]
    public void AHeldLinkWithoutTransformsIsHeldAsToday()
    {
        var (recording, bounds) = Open();

        bounds.PushOffset(5, 5);
        bounds.AddLink(1, 2, 10, 20, Target, Transform.Identity);
        bounds.PopOffset();
        bounds.Flush();

        var link = Assert.Single(recording.Pages[0].Calls, call => call.Kind == "Link");
        Assert.Equal(new CanvasCall("Link", 6, 7, 10, 20, Target: Target, Transform: Transform.Identity), link);
    }

    // A path counts by the bounding box of its points (P3.19 plan, ruling 4).
    [Fact]
    public void APathCountsItsBoundingBox()
    {
        var (recording, bounds) = Open();

        bounds.PushOffset(5, 5);
        bounds.FillPath(RoundedBox.Path(0, 0, 100, 40, CornerRadii.Uniform(8)), Red);
        bounds.PopOffset();

        Assert.Equal((5d, 5d, 100d, 40d), bounds.Box);
        var path = Assert.Single(recording.Pages[0].Calls, call => call.Kind == "Path");
        Assert.Equal((5d, 5d), (path.X, path.Y));
    }

    // A clip passes on, and what is drawn inside it counts in full, as a link's area isn't clipped either.
    [Fact]
    public void AClipPassesOnAndLeavesTheBoundsAlone()
    {
        var (recording, bounds) = Open();

        bounds.PushClip(RoundedBox.Path(0, 0, 10, 10, CornerRadii.Uniform(2)));
        bounds.FillRectangle(0, 0, 100, 40, Red);
        bounds.PopClip();

        Assert.Equal((0d, 0d, 100d, 40d), bounds.Box);
        Assert.Equal(["Clip", "Rectangle", "EndClip"], recording.Pages[0].Calls.Select(call => call.Kind));
    }

    // A shadow takes no space (DC-02), so a link around a shadowed card covers the card, not its blur.
    [Fact]
    public void AShadowPassesOnAndTakesNoSpace()
    {
        var (recording, bounds) = Open();

        bounds.DrawShadow(new ShadowShape(-10, -10, 120, 60, 0, 6), Red, 1);
        bounds.FillRectangle(0, 0, 100, 40, Red);

        Assert.Equal((0d, 0d, 100d, 40d), bounds.Box);
        Assert.Single(recording.Pages[0].Calls, call => call.Kind == "Shadow");
    }

    // P3.19 review, minor 6: a path's box is counted without allocating, as a link around a rounded card counts each of
    // its paths. CI runs this in Release, which the package ships.
    [Fact]
    public void APathsBoxIsCountedWithoutAllocating()
    {
        SkipUnlessOptimized();
        var bounds = new BoundsCanvas(NullCanvas.Instance);
        var path = RoundedBox.Path(0, 0, 100, 40, CornerRadii.Uniform(8));
        bounds.FillPath(path, Red);

        var before = GC.GetAllocatedBytesForCurrentThread();
        bounds.FillPath(path, Red);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal((0d, 0d, 100d, 40d), bounds.Box);
        Assert.Equal(0, allocated);
    }

    private static void SkipUnlessOptimized() =>
        Assert.SkipWhen(
            typeof(BoundsCanvas).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled == true,
            "Maviray.Pdf was built without optimization; run the tests with -c Release to measure allocations.");

    private static (RecordingCanvas Recording, BoundsCanvas Bounds) Open()
    {
        var recording = new RecordingCanvas();
        recording.BeginPage(595, 842);
        return (recording, new BoundsCanvas(recording));
    }
}
