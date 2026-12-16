using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Drawing;

// The canvas of the passes that settle places (P3.18 plan, ruling 6): a heading's top through a transform is the one the
// PDF canvas writes, so a contents entry links to where the heading is drawn.
public sealed class PlaceCanvasTests
{
    // The edge from (50, 50) to (150, 50), turned 30 degrees about (100, 70), rises highest at its right end, 814.3205 pt
    // up on an 842 pt page, as PdfCanvasTests' heading.
    [Fact]
    public void AHeadingInATransformIsPlacedAtItsTurnedTop()
    {
        var recorder = new NavigationRecorder();
        var canvas = new PlaceCanvas(recorder);

        canvas.BeginPage(595, 842);
        canvas.PushOffset(50, 50);
        canvas.PushTransform(Transform.Translation(-50, -20).Then(Transform.Rotation(30)).Then(Transform.Translation(50, 20)));
        canvas.AddHeading("A", 1, null, 0, 0, 100, 40, Transform.Identity);
        canvas.PopTransform();
        canvas.PopOffset();
        canvas.EndPage();

        var heading = Assert.Single(recorder.Headings);
        Assert.Equal(1, heading.Page);
        Assert.Equal(814.3205, heading.Top, 0.0001);
    }
}
