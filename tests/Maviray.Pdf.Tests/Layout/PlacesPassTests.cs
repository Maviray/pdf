using Maviray.Pdf.Elements;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Tests.Drawing;
using Maviray.Pdf.Text;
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

    // A restarted set's labels reach the next pass with its places (P3.9 plan, ruling 7).
    [Fact]
    public void APagesLabelIsKnownToTheNextPass()
    {
        var probe = new KnownProbe("Probe");
        var content = new Column([Block(742), Block(10), probe], 0);
        var set = new PageSet(595, 842, new Margins(50, 50, 50, 50), null, null, content, null, listsPlaces: true, restart: new NumberingRestart(NumberFormat.LowerRoman, 1));

        LayoutEngine.Generate([set], new RecordingCanvas());

        var known = Assert.IsType<NavigationRecorder>(probe.Draws[^1].Known);
        Assert.Equal(new PageLabel(2, NumberFormat.LowerRoman), known.LabelOf(2));
        Assert.Equal("ii", known.LabelOf(2).ToString());
    }

    [Fact]
    public void WithoutARestartNoLabelIsKept()
    {
        var probe = new KnownProbe("Probe");
        var content = new Column([Block(742), Block(10), probe], 0);

        LayoutEngine.Generate([Set(content, listsPlaces: true)], new RecordingCanvas());

        Assert.Equal(new PageLabel(2, NumberFormat.Decimal), probe.Draws[^1].Known?.LabelOf(2));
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

    // P3.8 review, Important 1: CO-04's values settle at the fourth pass while the heading's page still swings. Nothing
    // lists places, so the heading doesn't hold the passes back, and the document generates as on 97106b9.
    [Fact]
    public void AHeadingNothingListsDoesntHoldPageInformationBack()
    {
        double[] first = [742, 35, 0, 0, 0];
        double[] second = [0, 742, 742, 0, 0];
        var content = new Column(
            [new PageProbe("First", page => first[page.Count - 1]), Block(700), new HeadingElement(Block(10), "H", 1, null), Block(40), new PageProbe("Second", page => second[page.Count - 1])],
            0);

        var count = LayoutEngine.Generate([Set(content, usesPageInfo: true)], new RecordingCanvas());

        Assert.Equal(3, count);
    }

    // A contents a page component composes lists places as one built with the set does: the second pass's entry pushes
    // the heading to page 2 with the count unchanged, and a third pass lists it there.
    [Fact]
    public void AContentsAPageComponentComposesSettlesItsPlaces()
    {
        var probe = new SinkProbe("Probe");
        var content = new Column([new PageComponent(_ => Contents()), Block(725), new HeadingElement(Block(10), "H", 1, null), Block(300), probe], 0);

        LayoutEngine.Generate([Set(content, usesPageInfo: true)], new RecordingCanvas());

        Assert.Equal(4, probe.Draws.Count);
    }

    [Fact]
    public void WhatListsPlacesMarksItsPass()
    {
        var contents = new NavigationRecorder();
        var pageNumberOf = new NavigationRecorder();
        var pageNumber = new NavigationRecorder();
        var space = new Size(495, 742);

        _ = Contents().Measure(space, new PageContext(1, 1, isRenderPass: false, navigation: contents));
        _ = Text(TextRunKind.PageNumberOf, "s").Measure(space, new PageContext(1, 1, isRenderPass: false, navigation: pageNumberOf));
        _ = Text(TextRunKind.PageNumber, "").Measure(space, new PageContext(1, 1, isRenderPass: false, navigation: pageNumber));

        Assert.Equal((true, true, false), (contents.ListsPlaces, pageNumberOf.ListsPlaces, pageNumber.ListsPlaces));
    }

    private static TextElement Text(TextRunKind kind, string text) =>
        new([new TextRun(kind, text, new TextStyle())], new TextStyle(), new TextStyle(), TextAlignment.Left, Fonts);

    private static TableOfContentsElement Contents() => new(3, 12, 0, [.. Enumerable.Repeat(new TextStyle(), 6)], new TextStyle(), Fonts);

    private static Column Swinging(Element marked) => new([new PageProbe("Probe", page => page.Count == 1 ? 400 : 0), Block(400), marked], 0);

    private static FixedBlock Block(double height) => new("Block", 495, height, Black);

    private static PageSet Set(Element content, bool usesPageInfo = false, bool listsPlaces = false) =>
        new(595, 842, new Margins(50, 50, 50, 50), null, null, content, null, usesPageInfo, listsPlaces);
}
