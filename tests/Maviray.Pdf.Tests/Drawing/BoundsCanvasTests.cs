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

    private static (RecordingCanvas Recording, BoundsCanvas Bounds) Open()
    {
        var recording = new RecordingCanvas();
        recording.BeginPage(595, 842);
        return (recording, new BoundsCanvas(recording));
    }
}
