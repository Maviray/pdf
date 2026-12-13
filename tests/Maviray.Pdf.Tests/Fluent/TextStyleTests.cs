using Maviray.Pdf.Elements;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Fluent;

// Text styles (spec L-08): immutable, inherited where not set, and resolved from the span down to the built-in default.
public sealed class TextStyleTests
{
    [Fact]
    public void EachMethodSetsOneValueAndReturnsANewStyle()
    {
        var plain = new TextStyle();
        var styled = plain.FontFamily("Inter").FontSize(14).Bold().Italic().FontColor(Color.White).Underline().Strikethrough().LetterSpacing(0.05).LineHeight(1.4);

        Assert.NotSame(plain, styled);
        Assert.Equal(ResolvedTextStyle.BuiltIn, ResolvedTextStyle.Resolve(plain, plain, plain));
        Assert.Equal(
            new ResolvedTextStyle("Inter", 14, 700, true, Color.White, true, true, 0.05, 1.4, [], true, true, null, true),
            ResolvedTextStyle.Resolve(styled, new TextStyle(), new TextStyle()));
    }

    [Fact]
    public void TheSpanWinsOverTheElementOverTheInheritedOverTheBuiltIn()
    {
        var span = new TextStyle().FontSize(20);
        var element = new TextStyle().FontSize(15).FontFamily("Element");
        var inherited = new TextStyle().FontSize(10).FontFamily("Inherited").Weight(FontWeight.Light);

        var resolved = ResolvedTextStyle.Resolve(span, element, inherited);

        Assert.Equal((20.0, "Element", 300), (resolved.Size, resolved.Family, resolved.Weight));
        Assert.Equal(ResolvedTextStyle.BuiltIn.Color, resolved.Color);
    }

    [Fact]
    public void ANearerDefaultWinsOverAFartherOne()
    {
        var page = new TextStyle().FontSize(10).FontColor(Color.FromHex("#1F4E79"));
        var container = new TextStyle().FontSize(11);

        var inherited = container.Over(page);

        var resolved = ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle(), inherited);
        Assert.Equal((11.0, Color.FromHex("#1F4E79")), (resolved.Size, resolved.Color));
    }

    // A style that sets nothing changes neither a style it's laid over nor one laid over it, so that style is kept
    // rather than copied, and a span or element without a style of its own makes none (#153's review).
    [Fact]
    public void AStyleThatSetsNothingKeepsTheOther()
    {
        var page = new TextStyle().FontSize(10);
        var empty = new TextStyle();

        Assert.Same(page, empty.Over(page));
        Assert.Same(page, page.Over(empty));
        Assert.NotSame(page, new TextStyle().FontSize(11).Over(page));
    }

    [Fact]
    public void ASpanCanUndoAnInheritedDecorationAndStyle()
    {
        var inherited = new TextStyle().Underline().Strikethrough().Italic();

        var resolved = ResolvedTextStyle.Resolve(new TextStyle().Underline(false).Strikethrough(false).Italic(false), new TextStyle(), inherited);

        Assert.Equal((false, false, false), (resolved.Underline, resolved.Strikethrough, resolved.Italic));
    }

    [Fact]
    public void TheBuiltInDefault() =>
        Assert.Equal(new ResolvedTextStyle("Noto Sans", 12, 400, false, Color.Black, false, false, 0, null, [], true, true, null, true), ResolvedTextStyle.BuiltIn);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1000.5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RefusesABadSize(double size) => Assert.Throws<ArgumentOutOfRangeException>(() => new TextStyle().FontSize(size));

    // KL-01: ligatures are inherited like any value, a span's Ligatures(false) undoes them, and nothing set means them, as
    // the 0.7.0 gate turns them on (RG-01).
    [Fact]
    public void LigaturesAreInheritedAndUndone()
    {
        var inherited = new TextStyle().Ligatures(false);

        Assert.False(ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle(), inherited).Ligatures);
        Assert.True(ResolvedTextStyle.Resolve(new TextStyle().Ligatures(), new TextStyle(), inherited).Ligatures);
        Assert.False(ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle().Ligatures(false), new TextStyle()).Ligatures);
        Assert.True(ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle(), new TextStyle()).Ligatures);
        Assert.NotEqual(ResolvedTextStyle.BuiltIn, ResolvedTextStyle.Resolve(new TextStyle().Ligatures(false), new TextStyle(), new TextStyle()));
    }

    // KL-01: kerning is inherited like any value, a span's Kerning(false) undoes it, and nothing set means kerning, as the
    // 0.7.0 gate turns it on (RG-01).
    [Fact]
    public void KerningIsInheritedAndUndone()
    {
        var inherited = new TextStyle().Kerning(false);

        Assert.False(ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle(), inherited).Kerning);
        Assert.True(ResolvedTextStyle.Resolve(new TextStyle().Kerning(), new TextStyle(), inherited).Kerning);
        Assert.False(ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle().Kerning(false), new TextStyle()).Kerning);
        Assert.True(ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle(), new TextStyle()).Kerning);
        Assert.NotEqual(ResolvedTextStyle.BuiltIn, ResolvedTextStyle.Resolve(new TextStyle().Kerning(false), new TextStyle(), new TextStyle()));
    }

    // A span's language and Hyphenate inherit as any style value (spec NA-01, HY-01): with no language set anywhere, the
    // document's applies, and hyphenation is on unless a style turns it off.
    [Fact]
    public void LanguageAndHyphenateAreInheritedAndUndone()
    {
        var inherited = new TextStyle().Language("de-DE").Hyphenate(false);

        Assert.Equal(("de-DE", false), Values(ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle(), inherited)));
        Assert.Equal(("en", true), Values(ResolvedTextStyle.Resolve(new TextStyle().Language("en").Hyphenate(), new TextStyle(), inherited)));
        Assert.Equal(("tr", false), Values(ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle().Language("tr").Hyphenate(false), new TextStyle())));
        Assert.Equal((null, true), Values(ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle(), new TextStyle())));
        Assert.NotEqual(ResolvedTextStyle.BuiltIn, ResolvedTextStyle.Resolve(new TextStyle().Language("en"), new TextStyle(), new TextStyle()));

        static (string?, bool) Values(ResolvedTextStyle style) => (style.Language, style.Hyphenate);
    }

    // A script is one value (spec SP-01; P3.13 plan, ruling 8): the nearer one wins, and either one's false returns the
    // text to the baseline.
    [Fact]
    public void AScriptIsOneValueInheritedAndUndone()
    {
        var inherited = new TextStyle().Superscript();

        Assert.Equal(ScriptPosition.Superscript, Script(new TextStyle(), inherited));
        Assert.Equal(ScriptPosition.Subscript, Script(new TextStyle().Subscript(), inherited));
        Assert.Equal(ScriptPosition.None, Script(new TextStyle().Superscript(false), inherited));
        Assert.Equal(ScriptPosition.None, Script(new TextStyle().Subscript(false), inherited));
        Assert.Equal(ScriptPosition.Subscript, Script(new TextStyle().Superscript().Subscript(), new TextStyle()));
        Assert.Equal(ScriptPosition.None, ResolvedTextStyle.BuiltIn.Script);
        Assert.NotEqual(ResolvedTextStyle.BuiltIn, ResolvedTextStyle.Resolve(new TextStyle().Superscript(), new TextStyle(), new TextStyle()));

        static ScriptPosition Script(TextStyle span, TextStyle inherited) => ResolvedTextStyle.Resolve(span, new TextStyle(), inherited).Script;
    }

    // A line's style and colour are set together and inherit together, and turning the line off and on keeps them
    // (spec SP-03; P3.13 plan, ruling 8). A style set without a colour takes the text's.
    [Fact]
    public void ALineStyleAndColourInheritTogether()
    {
        var red = Color.FromHex("#CC0000");
        var underlined = new TextStyle().Underline(TextLineStyle.Wavy, red);
        var struck = new TextStyle().Strikethrough(TextLineStyle.Wavy, red);

        Assert.Equal((true, TextLineStyle.Wavy, (Color?)red), Underline(new TextStyle(), new TextStyle(), underlined));
        Assert.Equal((false, TextLineStyle.Wavy, (Color?)red), Underline(new TextStyle().Underline(false), new TextStyle(), underlined));
        Assert.Equal((true, TextLineStyle.Wavy, (Color?)red), Underline(new TextStyle().Underline(), new TextStyle().Underline(false), underlined));
        Assert.Equal((true, TextLineStyle.Dotted, (Color?)null), Underline(new TextStyle().Underline(TextLineStyle.Dotted), new TextStyle(), underlined));

        Assert.Equal((true, TextLineStyle.Wavy, (Color?)red), Strikethrough(new TextStyle(), new TextStyle(), struck));
        Assert.Equal((false, TextLineStyle.Wavy, (Color?)red), Strikethrough(new TextStyle().Strikethrough(false), new TextStyle(), struck));
        Assert.Equal((true, TextLineStyle.Wavy, (Color?)red), Strikethrough(new TextStyle().Strikethrough(), new TextStyle().Strikethrough(false), struck));
        Assert.Equal((true, TextLineStyle.Dotted, (Color?)null), Strikethrough(new TextStyle().Strikethrough(TextLineStyle.Dotted), new TextStyle(), struck));

        static (bool, TextLineStyle, Color?) Underline(TextStyle span, TextStyle element, TextStyle inherited)
        {
            var style = ResolvedTextStyle.Resolve(span, element, inherited);
            return (style.Underline, style.UnderlineStyle, style.UnderlineColor);
        }

        static (bool, TextLineStyle, Color?) Strikethrough(TextStyle span, TextStyle element, TextStyle inherited)
        {
            var style = ResolvedTextStyle.Resolve(span, element, inherited);
            return (style.Strikethrough, style.StrikethroughStyle, style.StrikethroughColor);
        }
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void RefusesAnUnknownLineStyle(int value)
    {
        var style = (TextLineStyle)value;
        var span = new ContainerSlot().Text("x");

        Assert.Throws<ArgumentOutOfRangeException>(() => new TextStyle().Underline(style));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextStyle().Strikethrough(style));
        Assert.Throws<ArgumentOutOfRangeException>(() => span.Underline(style));
        Assert.Throws<ArgumentOutOfRangeException>(() => span.Strikethrough(style));
    }

    // A background is set or not, and a null one removes an inherited one (spec SP-02; P3.13 plan, ruling 8).
    [Fact]
    public void ABackgroundIsInheritedAndRemoved()
    {
        var yellow = Color.FromHex("#FFFF00");
        var blue = Color.FromHex("#0000FF");
        var inherited = new TextStyle().BackgroundColor(yellow);

        Assert.Equal((Color?)yellow, ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle(), inherited).Background);
        Assert.Null(ResolvedTextStyle.Resolve(new TextStyle().BackgroundColor(null), new TextStyle(), inherited).Background);
        Assert.Equal((Color?)blue, ResolvedTextStyle.Resolve(new TextStyle().BackgroundColor(blue), new TextStyle().BackgroundColor(null), inherited).Background);
        Assert.Null(ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle().BackgroundColor(null), inherited).Background);
        Assert.Null(ResolvedTextStyle.BuiltIn.Background);
    }

    [Fact]
    public void ALanguageIsCheckedAsTheMetadatasIs()
    {
        var error = Assert.Throws<ArgumentException>(() => new TextStyle().Language("de DE"));

        Assert.Equal("tag", error.ParamName);
        Assert.StartsWith("'de DE' isn't a language tag: write letters and digits in parts of 1 to 8, joined by hyphens, such as de-DE.", error.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => new TextStyle().Language(null!));
    }

    // A page that turns shaping off, and a span that turns it back on: the span shapes, and its sibling doesn't (Review
    // Focus 1).
    [Fact]
    public void ASpanTurnsShapingBackOn()
    {
        var inherited = new TextStyle().Kerning(false).Ligatures(false);

        var on = ResolvedTextStyle.Resolve(new TextStyle().Kerning().Ligatures(), new TextStyle(), inherited);
        var sibling = ResolvedTextStyle.Resolve(new TextStyle(), new TextStyle(), inherited);

        Assert.Equal((true, true), (on.Kerning, on.Ligatures));
        Assert.Equal((false, false), (sibling.Kerning, sibling.Ligatures));
    }

    [Fact]
    public void AcceptsTheLargestSize() => Assert.Equal(1000, ResolvedTextStyle.Resolve(new TextStyle().FontSize(1000), new TextStyle(), new TextStyle()).Size);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RefusesABadLineHeight(double multiple) => Assert.Throws<ArgumentOutOfRangeException>(() => new TextStyle().LineHeight(multiple));

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RefusesABadLetterSpacing(double em) => Assert.Throws<ArgumentOutOfRangeException>(() => new TextStyle().LetterSpacing(em));

    [Fact]
    public void AcceptsANegativeLetterSpacing() =>
        Assert.Equal(-0.02, ResolvedTextStyle.Resolve(new TextStyle().LetterSpacing(-0.02), new TextStyle(), new TextStyle()).LetterSpacing);

    [Fact]
    public void AFamilyWithFallbacksResolvesToItsList()
    {
        var resolved = ResolvedTextStyle.Resolve(new TextStyle().FontFamily("A", "B", "C"), new TextStyle(), new TextStyle());

        Assert.Equal("A", resolved.Family);
        Assert.Equal(["B", "C"], resolved.Fallbacks);
    }

    [Fact]
    public void AFamilySetWithoutFallbacksDropsTheInheritedOnes()
    {
        var resolved = ResolvedTextStyle.Resolve(new TextStyle().FontFamily("X"), new TextStyle(), new TextStyle().FontFamily("A", "B"));

        Assert.Equal("X", resolved.Family);
        Assert.Empty(resolved.Fallbacks);
    }

    [Fact]
    public void AStyleThatSetsNoFamilyInheritsTheList()
    {
        var resolved = ResolvedTextStyle.Resolve(new TextStyle().FontSize(9), new TextStyle(), new TextStyle().FontFamily("A", "B"));

        Assert.Equal(("A", 9.0), (resolved.Family, resolved.Size));
        Assert.Equal(["B"], resolved.Fallbacks);
        Assert.Empty(ResolvedTextStyle.BuiltIn.Fallbacks);
    }

    [Fact]
    public void RefusesFallbacksThatArentFamilies()
    {
        Assert.Equal("fallbacks", Assert.Throws<ArgumentNullException>(() => new TextStyle().FontFamily("A", null!)).ParamName);
        Assert.Equal("fallbacks", Assert.Throws<ArgumentException>(() => new TextStyle().FontFamily("A", "B", null!)).ParamName);
        Assert.Equal("fallbacks", Assert.Throws<ArgumentException>(() => new TextStyle().FontFamily("A", " ")).ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RefusesABlankFamily(string family) => Assert.Throws<ArgumentException>(() => new TextStyle().FontFamily(family));

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public void RefusesAWeightOutOfRange(int weight) => Assert.Throws<ArgumentOutOfRangeException>(() => new TextStyle().Weight((FontWeight)weight));
}
