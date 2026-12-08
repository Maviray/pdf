using Maviray.Pdf.Drawing;
using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;

namespace Maviray.Pdf.Tests.Layout;

// Sections and links run no layout pass (spec TC-02, LK-04): a link points at a named destination, which the file
// resolves when it closes.
public sealed class NavigationPassTests
{
    [Fact]
    public void ALinkAddsNoPass()
    {
        var probe = new SinkProbe("Probe");
        var content = new Column([new SectionElement(probe, "a"), new LinkElement(new SinkProbe("Other"), new SectionTarget("a"))], 0);
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null)], canvas);

        Assert.Equal([(true, false)], probe.Draws);
        var destination = Assert.Single(canvas.Pages[0].Calls, call => call.Kind == "Destination");
        Assert.Equal(("a", 50.0), (destination.Name, destination.Y));
    }

    [Fact]
    public void AHeadingAddsNoPass()
    {
        var probe = new SinkProbe("Probe");
        var canvas = new RecordingCanvas();

        LayoutEngine.Generate([new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, new HeadingElement(probe, "Title", 1, null), null)], canvas);

        Assert.Equal([(true, false)], probe.Draws);
        var heading = Assert.Single(canvas.Pages[0].Calls, call => call.Kind == "Heading");
        Assert.Equal(("Title", 50.0), (heading.Name, heading.Y));
    }
}
