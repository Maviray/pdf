using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

// The passes that settle sections' and headings' places (spec TC-02): each pass is given what the pass before ended
// with, and they settle when one ends with what it was given. The pages are 595 × 842 with 50 pt margins.
public sealed class PlacesPassTests
{
    private static readonly RgbColor Black = new(0, 0, 0);

    private static readonly FontRegistry Fonts = new FontRegistry().RegisterNotoSans();

    [Fact]
    public void AHeadingsPlaceIsKnownToTheNextPass()
    {
        var probe = new KnownProbe("Probe");
        var content = new Column([Block(100), new HeadingElement(Block(10), "T", 2, null), probe], 0);

        LayoutEngine.Generate([Set(content, listsPlaces: true)], new RecordingCanvas());

        Assert.Equal([false, false, true], probe.Draws.Select(draw => draw.Render));
        var known = Assert.IsType<NavigationRecorder>(probe.Draws[^1].Known);
        Assert.Equal([new PlacedHeading("T", 2, null, 1, 692)], known.Headings);
    }

    [Fact]
    public void ASectionsPageIsKnownToTheNextPass()
    {
        var probe = new KnownProbe("Probe");
        var content = new Column([Block(742), new SectionElement(Block(10), "s"), probe], 0);

        LayoutEngine.Generate([Set(content, listsPlaces: true)], new RecordingCanvas());

        Assert.Null(probe.Draws[0].Known);
        Assert.Equal(2, probe.Draws[^1].Known?.PageOf("s"));
    }

    // The probe is 400 pt tall while the count is 1, which pushes the block and what follows it to page 2, and makes the
    // count 2, which hides the probe again.
    [Fact]
    public void ASectionThatKeepsMovingNamesItself()
    {
        var content = Swinging(new SectionElement(Block(10), "s"));

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([Set(content, listsPlaces: true)], new RecordingCanvas()));

        Assert.Equal("Document: the section 's' keeps changing the layout: the passes ended it on pages 2, 1, 2 and 1.", error.Message);
    }

    [Fact]
    public void AHeadingThatKeepsMovingNamesItself()
    {
        var content = Swinging(new HeadingElement(Block(10), "H", 1, null));

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([Set(content, listsPlaces: true)], new RecordingCanvas()));

        Assert.Equal("Document: the heading 'H' keeps changing the layout: the passes ended it on pages 2, 1, 2 and 1.", error.Message);
    }

    // RG-01: a set that only uses page information names what CO-04 named, before its places.
    [Fact]
    public void PageInformationAloneKeepsItsMessage()
    {
        var content = Swinging(new SectionElement(Block(10), "s"));

        var error = Assert.Throws<LayoutException>(() => LayoutEngine.Generate([Set(content, usesPageInfo: true)], new RecordingCanvas()));

        Assert.Equal("Document: the page count keeps changing the layout: the passes ended with 2, 1, 2 and 1 pages.", error.Message);
    }

    // The first pass finds the heading in the second set, and the second lists it, which moves nothing.
    [Fact]
    public void AContentsSettlesInTwoPassesWhenItMovesNoPage()
    {
        var probe = new SinkProbe("Probe");
        var body = new Column([new HeadingElement(Block(10), "H", 1, null), probe], 0);

        LayoutEngine.Generate([Set(Contents(), listsPlaces: true), Set(body)], new RecordingCanvas());

        Assert.Equal(3, probe.Draws.Count);
    }

    // The first pass fits all on page 1. The second lists the heading, whose entry pushes the block and the heading to
    // page 2, and the third lists it there.
    [Fact]
    public void AContentsThatMovesAPageSettlesInThreePasses()
    {
        var probe = new SinkProbe("Probe");
        var content = new Column([Contents(), Block(730), new HeadingElement(Block(10), "H", 1, null), probe], 0);

        LayoutEngine.Generate([Set(content, listsPlaces: true)], new RecordingCanvas());

        Assert.Equal(4, probe.Draws.Count);
    }

    private static TableOfContentsElement Contents() => new(3, 12, 0, [.. Enumerable.Repeat(new TextStyle(), 6)], new TextStyle(), Fonts);

    private static Column Swinging(Element marked) => new([new PageProbe("Probe", page => page.Count == 1 ? 400 : 0), Block(400), marked], 0);

    private static FixedBlock Block(double height) => new("Block", 495, height, Black);

    private static PageSet Set(Element content, bool usesPageInfo = false, bool listsPlaces = false) =>
        new(595, 842, new Margins(50, 50, 50, 50), null, null, content, null, usesPageInfo, listsPlaces);
}
