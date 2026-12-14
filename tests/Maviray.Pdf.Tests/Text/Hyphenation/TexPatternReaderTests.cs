using Maviray.Pdf.Text.Hyphenation;

namespace Maviray.Pdf.Tests.Text.Hyphenation;

// A hyph-utf8 pattern file (spec HY-02; P3.11 plan, rulings 1 and 2): its patterns, its exceptions and its typesetting
// minimums, with comments, \message and what follows \endinput skipped. A malformed file throws, naming the line.
public sealed class TexPatternReaderTests
{
    [Fact]
    public void ReadsThePatternsAndExceptions()
    {
        var file = TexPatternReader.Read(TestHyphenationPatterns.Tex);

        Assert.Equal(["hy3ph", "he2n", "hena4", "hen5at", "1na", "n2at", "1tio", "2io", "o2n", "f1f"], file.Patterns);
        Assert.Equal(["ta-ble"], file.Exceptions);
        Assert.Equal((2, 3), (file.LeftMin, file.RightMin));
    }

    // The German file gives generation minimums too, before its typesetting ones; only the typesetting ones count.
    [Fact]
    public void ReadsTheTypesettingMinimums()
    {
        const string header = """
            % hyphenmins:
            %     generation:
            %         left:  3
            %         right: 4
            %     typesetting:
            %         left:  2
            %         right: 2
            % changes:
            %     left: 9
            """;

        var file = TexPatternReader.Read(header + "\n\\patterns{ a1b }");

        Assert.Equal((2, 2), (file.LeftMin, file.RightMin));
    }

    // A string read from a file saved with a byte order mark starts with U+FEFF, which the stream overload drops too
    // (P3.11 review).
    [Fact]
    public void AByteOrderMarkIsSkipped()
    {
        var file = TexPatternReader.Read("\uFEFF" + TestHyphenationPatterns.Header(1, 1) + "\\patterns{ a1b }");

        Assert.Equal(["a1b"], file.Patterns);
        Assert.Equal((1, 1), (file.LeftMin, file.RightMin));
    }

    // TeX reads a minimum below 1 as 1, so no point stands before a word's first letter or after its last, even an
    // exception's (P3.11 review).
    [Fact]
    public void AMinimumBelowOneIsOne()
    {
        var content = TestHyphenationPatterns.Header(0, 0) + "\\patterns{ a1b }\n\\hyphenation{ -abc- }";

        var file = TexPatternReader.Read(content);

        Assert.Equal((1, 1), (file.LeftMin, file.RightMin));
        Assert.Empty(HyphenationPatterns.FromTex("en", content).Table.Points("abc"));
    }

    [Fact]
    public void WithoutMinimumsTheyAreTwoAndThree()
    {
        var file = TexPatternReader.Read("\\patterns{ a1b }");

        Assert.Equal((2, 3), (file.LeftMin, file.RightMin));
        Assert.Empty(file.Exceptions);
    }

    [Fact]
    public void SkipsCommentsMessagesAndWhatFollowsEndinput()
    {
        const string content = """
            \message{German Hyphenation Patterns {nested} `dehyphn-x' 2024}
            \patterns{ % just type <return> if you're not using INITEX
            a1b % a comment after a pattern
            % c1d
            }
            \endinput
            \patterns{ e1f }
            """;

        Assert.Equal(["a1b"], TexPatternReader.Read(content).Patterns);
    }

    // The Russian file has patterns that hold a hyphen. No word of letters holds one, so they never match.
    [Fact]
    public void APatternMayHoldAHyphen() =>
        Assert.Equal(["-1a", "b1-"], TexPatternReader.Read("\\patterns{ -1a b1- }").Patterns);

    [Theory]
    [InlineData("% no patterns here\n", 1)]
    [InlineData("\\patterns{\n}", 2)]
    [InlineData("\\patterns{\na12b\n}", 2)]
    [InlineData("\\patterns{\nab.c\n}", 2)]
    [InlineData("\\patterns{\n1\n}", 2)]
    [InlineData("\\patterns{ a1b }\n\\hyphenation{\nta1-ble\n}", 3)]
    [InlineData("\\lccode`\\^^M=13\n\\patterns{ a1b }", 1)]
    [InlineData("\\patterns{ a1b }\n\\patterns{ c1d }", 2)]
    [InlineData("\\patterns{ a1b", 1)]
    [InlineData("\\patterns{ a1b }\nstray", 2)]
    public void AMalformedFileThrowsNamingTheLine(string content, int line)
    {
        var error = Assert.Throws<FormatException>(() => TexPatternReader.Read(content));

        Assert.StartsWith($"Line {line}: ", error.Message, StringComparison.Ordinal);
    }
}
