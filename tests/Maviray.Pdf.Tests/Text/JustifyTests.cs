using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// Justification (spec TX-02; P2.19 plan, rulings 2 to 4), at size 10 on the layout test font: a letter is 5 pt, a space
// 2.5 pt, U+2010 3.2 pt. A justified line keeps its lines and widths, and its spaces between words share the rest.
public sealed class JustifyTests
{
    private const string Nbsp = "\u00A0";
    private const string NarrowNbsp = "\u202F";
    private const string SoftHyphen = "\u00AD";

    [Fact]
    public void AWrappedLineFillsTheWidth()
    {
        var layout = Fill("aa bb cc dd ee", 40);

        var first = Glyphs(layout, 0);
        Assert.Equal(2.5, first[2].ExtraAdvance, 9);
        Assert.Equal(15, first[3].X, 9);
        Assert.Equal(2.5, first[5].ExtraAdvance, 9);
        Assert.Equal(30, first[6].X, 9);
        Assert.Equal(40, first[^1].X + 5, 9);
        Assert.Equal(35, layout.Lines[0].Width, 9);
        Assert.Equal(0, layout.Lines[0].Offset);

        var last = Glyphs(layout, 1);
        Assert.Equal(12.5, last[3].X, 9);
        Assert.All(last, glyph => Assert.Equal(0, glyph.ExtraAdvance));
    }

    [Fact]
    public void TheLastLineAndARequiredBreakStayLeft()
    {
        var layout = Fill("aa bb\ncc dd ee ff", 40);

        var first = Glyphs(layout, 0);
        Assert.Equal(12.5, first[3].X, 9);
        Assert.All(first, glyph => Assert.Equal(0, glyph.ExtraAdvance));
    }

    [Fact]
    public void NoBreakSpacesStretchAndNarrowOnesDont()
    {
        var layout = Fill("aa" + Nbsp + "bb" + NarrowNbsp + "cc dd", 40);

        Assert.Equal("aa" + Nbsp + "bb" + NarrowNbsp + "cc ", Text(layout, 0));
        var first = Glyphs(layout, 0);
        Assert.Equal(5, first[2].ExtraAdvance, 9);
        Assert.Equal(17.5, first[3].X, 9);
        Assert.Equal(0, first[5].ExtraAdvance);
        Assert.Equal(30, first[6].X, 9);
    }

    // TX-02, amended in P2.23: a widened U+00A0 keeps its glyph but copies out as U+0020, because PDFium copies a wide
    // gap beside anything but U+0020 with a space of its own. A U+00A0 that isn't widened keeps its code point.
    [Fact]
    public void AWidenedNoBreakSpaceCopiesAsASpace()
    {
        var widened = Glyphs(Fill("aa" + Nbsp + "bb" + NarrowNbsp + "cc dd", 40), 0);
        var left = Glyphs(Fill("aa" + Nbsp + "bb" + NarrowNbsp + "cc dd", 40, TextAlignment.Left), 0);

        Assert.Equal(0x0020, widened[2].CodePoint);
        Assert.Equal(left[2].GlyphId, widened[2].GlyphId);
        Assert.Equal(0x00A0, left[2].CodePoint);
        Assert.Equal(0x202F, widened[5].CodePoint);
        Assert.Equal(0x00A0, Glyphs(Fill("aa bb cc dd" + Nbsp + "ee", 40), 1)[2].CodePoint);
    }

    [Fact]
    public void LeadingSpacesKeepTheirWidth()
    {
        var layout = Fill("a\n  bb cc dd", 30);

        Assert.Equal("  bb cc ", Text(layout, 1));
        var line = Glyphs(layout, 1);
        Assert.Equal(0, line[0].ExtraAdvance);
        Assert.Equal(0, line[1].ExtraAdvance);
        Assert.Equal(5, line[2].X, 9);
        Assert.Equal(2.5, line[4].ExtraAdvance, 9);
        Assert.Equal(20, line[5].X, 9);
    }

    [Fact]
    public void ALineWithoutAStretchableSpaceStaysLeft()
    {
        var layout = Fill("aaaaaaaa", 30);

        Assert.Equal(2, layout.Lines.Count);
        Assert.All(layout.Lines, line => Assert.Equal(0, line.Offset));
        Assert.All(Glyphs(layout, 0).Concat(Glyphs(layout, 1)), glyph => Assert.Equal(0, glyph.ExtraAdvance));
    }

    [Fact]
    public void InfiniteWidthsAndOverflowsStayLeft()
    {
        foreach (var (text, width) in new[] { ("aa bb cc dd ee", double.PositiveInfinity), ("W W", 5.0), ("aa bb\ncc dd", double.PositiveInfinity) })
        {
            var justified = Fill(text, width);
            var left = Fill(text, width, TextAlignment.Left);
            for (var i = 0; i < left.Lines.Count; i++)
            {
                Assert.Equal(Glyphs(left, i), Glyphs(justified, i));
            }
        }
    }

    [Fact]
    public void TheLinesAndWidthsDontChange()
    {
        string[] texts =
        [
            "aa bb cc dd ee",
            "aa bb\ncc dd ee ff",
            "aa" + Nbsp + "bb" + NarrowNbsp + "cc dd",
            "a\n  bb cc dd",
            "aaaaaaaa",
            "aa bbb" + SoftHyphen + "ccc",
        ];
        foreach (var text in texts)
        {
            foreach (var width in new[] { 20.0, 30.0, 40.0 })
            {
                var justified = Fill(text, width);
                var left = Fill(text, width, TextAlignment.Left);
                Assert.Equal(left.Width, justified.Width);
                Assert.Equal(left.Height, justified.Height);
                Assert.Equal(
                    left.Lines.Select(l => (l.Start, l.Length, l.Width, l.Offset, l.Top, l.Height, l.Baseline)),
                    justified.Lines.Select(l => (l.Start, l.Length, l.Width, l.Offset, l.Top, l.Height, l.Baseline)));
            }
        }
    }

    [Fact]
    public void LetterSpacingAddsToTheShare()
    {
        var layout = Fill("aa bb cc dd", 50, style: LayoutTestFont.Style(letterSpacing: 1));

        Assert.Equal("aa bb cc ", Text(layout, 0));
        Assert.Equal(42, layout.Lines[0].Width, 9);
        var first = Glyphs(layout, 0);
        Assert.Equal(5, first[2].ExtraAdvance, 9);
        Assert.Equal(5, first[5].ExtraAdvance, 9);
        Assert.Equal(50, first[^1].X + 5, 9);
    }

    [Fact]
    public void DecorationsRunAcrossStretchedSpaces()
    {
        var layout = Fill("aa bb cc dd ee", 40, style: LayoutTestFont.Style(underline: true));

        var underline = Assert.Single(layout.Lines[0].Decorations);
        Assert.Equal(0, underline.X, 9);
        Assert.Equal(40, underline.Width, 9);
    }

    // An underlined span that ends at a stretched space: its underline covers the space's share too (TX-02; P2.19
    // review). Line 1 is "aa bb cc ", 35 pt, and each of its two spaces takes 2.5.
    [Fact]
    public void AnUnderlineEndingAtAStretchedSpaceCoversItsShare()
    {
        var spans = new[] { new TextSpan("aa ", LayoutTestFont.Style(underline: true)), new TextSpan("bb cc dd ee", LayoutTestFont.Style()) };
        var layout = PreparedParagraph.Prepare(new Paragraph(spans, TextAlignment.Justify)).Fill(40);

        var underline = Assert.Single(layout.Lines[0].Decorations);
        Assert.Equal(0, underline.X, 9);
        Assert.Equal(15, underline.Width, 9);
    }

    [Fact]
    public void ASoftHyphenLineEndsAtTheEdge()
    {
        var layout = Fill("aa bbb" + SoftHyphen + "ccc", 33);

        var first = Glyphs(layout, 0);
        Assert.Equal(2.3, first[2].ExtraAdvance, 9);
        Assert.Equal(LayoutTestFont.Hyphen, first[^1].GlyphId);
        Assert.Equal(33, first[^1].X + 3.2, 9);
    }

    [Fact]
    public void ParagraphRefusesAnUnknownAlignment()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => new Paragraph([new TextSpan("a", LayoutTestFont.Style())], (TextAlignment)9));

        Assert.StartsWith("The alignment must be Left, Center, Right or Justify.", error.Message, StringComparison.Ordinal);
    }

    private static TextLayout Fill(string text, double width, TextAlignment alignment = TextAlignment.Justify, SpanStyle? style = null) =>
        PreparedParagraph.Prepare(new Paragraph([new TextSpan(text, style ?? LayoutTestFont.Style())], alignment)).Fill(width);

    private static List<PositionedGlyph> Glyphs(TextLayout layout, int line) => [.. layout.Lines[line].Runs.SelectMany(r => r.Glyphs)];

    private static string Text(TextLayout layout, int line) =>
        layout.Source.Text.Substring(layout.Lines[line].Start, layout.Lines[line].Length);
}
