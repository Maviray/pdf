using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// A linked span's area on each line (spec LK-02; P3.6 plan, ruling 7) is measured as its underline is, at size 10 on the
// layout test font: a letter is 5 pt, a space 2.5 pt, and a hyphen drawn at a soft hyphen 3.2 pt.
public sealed class LinkAreaTests
{
    private static readonly string SoftHyphen = ((char)0x00AD).ToString();

    [Fact]
    public void ALinkedSpansAreaIsItsUnderlinesExtent()
    {
        var line = Fill(TextAlignment.Left, 1000, ("ab ", Plain), ("cd ef", Linked), (" gh", Plain)).Lines[0];

        var area = Assert.Single(line.LinkAreas);
        var underline = Assert.Single(line.Decorations);
        Assert.Equal(new LinkArea(1, 12.5, 22.5), area);
        Assert.Equal((underline.X, underline.Width), (area.X, area.Width));
    }

    [Fact]
    public void AnUnlinkedLineHasNoAreas()
    {
        var layout = Fill(TextAlignment.Left, 20, ("ab cd ef", Plain));

        Assert.Empty(layout.Lines[0].LinkAreas);
        Assert.Same(layout.Lines[0].LinkAreas, layout.Lines[1].LinkAreas);
    }

    [Fact]
    public void AJustifiedLinkCoversItsStretchedSpaces()
    {
        // The first line, "aa bb cc dd ee", is 60 pt in 62: each of its four spaces gets 0.5 pt more.
        var line = Fill(TextAlignment.Justify, 62, ("aa ", Plain), ("bb cc dd", Linked), (" ee ff gg", Plain)).Lines[0];

        var area = Assert.Single(line.LinkAreas);
        var underline = Assert.Single(line.Decorations);
        Assert.Equal(13, area.X, 9);
        Assert.Equal(36, area.Width, 9);
        Assert.Equal((underline.X, underline.Width), (area.X, area.Width));
    }

    [Fact]
    public void ALinkBrokenAtASoftHyphenCoversTheHyphen()
    {
        var layout = Fill(TextAlignment.Left, 18.5, ("aaa" + SoftHyphen + "bbb", Linked));

        Assert.Equal([new LinkArea(0, 0, 18.2)], layout.Lines[0].LinkAreas.Select(Rounded));
        Assert.Equal([new LinkArea(0, 0, 15)], layout.Lines[1].LinkAreas.Select(Rounded));
    }

    private static SpanStyle Plain => LayoutTestFont.Style();

    private static SpanStyle Linked => new(LayoutTestFont.Font, 10, underline: true, linked: true);

    private static LinkArea Rounded(LinkArea area) => area with { X = Math.Round(area.X, 9), Width = Math.Round(area.Width, 9) };

    private static TextLayout Fill(TextAlignment alignment, double width, params (string Text, SpanStyle Style)[] spans) =>
        PreparedParagraph.Prepare(new Paragraph(spans.Select(span => new TextSpan(span.Text, span.Style)), alignment)).Fill(width);
}
