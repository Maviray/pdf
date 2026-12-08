using System.Globalization;
using System.Text;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Tests.Text;

// The measured width round-trips (spec T-09): filling a paragraph at the widest line width of an earlier fill gives the
// same lines, whenever no line of the earlier fill was wider than its width. Random paragraphs from a logged seed.
public sealed class RoundTripTests(ITestOutputHelper output)
{
    private const int Paragraphs = 2000;

    // Half the spans use a font without U+2010, so a soft hyphen draws U+002D.
    private static readonly Lazy<Maviray.Pdf.Fonts.TrueTypeFont> WithoutHyphen = new(() => LayoutTestFont.Create(mapHyphen: false));

    // The same two fonts kerned, with pairs large enough that a line can narrow as it grows (P3.3 plan, Task 2).
    private static readonly Lazy<Maviray.Pdf.Fonts.TrueTypeFont> Kerned = new(() => LayoutTestFont.Create(b => b.Table("GPOS", KerningGpos())));

    private static readonly Lazy<Maviray.Pdf.Fonts.TrueTypeFont> KernedWithoutHyphen = new(() => LayoutTestFont.Create(b => b.Table("GPOS", KerningGpos()), mapHyphen: false));

    // The kerned fonts with their own f, i and l, and the standard ligatures (P3.4 plan, Task 2).
    private static readonly Lazy<Maviray.Pdf.Fonts.TrueTypeFont> Shaped = new(() => LigatureTestFont.Create(LigatureTestFont.StandardGsub, b => b.Table("GPOS", KerningGpos())));

    private static readonly Lazy<Maviray.Pdf.Fonts.TrueTypeFont> ShapedWithoutHyphen = new(() => LigatureTestFont.Create(LigatureTestFont.StandardGsub, b => b.Table("GPOS", KerningGpos()), mapHyphen: false));

    // Letters, W, '.', ',', spaces, a tab, U+00A0, U+00AD, '-', U+2010, U+0301, U+200B, CR, LF and U+2028, by code point.
    private static readonly int[] Alphabet =
    [
        'a', 'b', 'c', 'd', 'e', 'f', 'g', 'h', 'i', 'k', 'l', 'm', 'n', 'o', 'p', 'r', 's', 't', 'u', 'W',
        '.', ',', ' ', ' ', ' ', ' ', 0x0009, 0x00A0, 0x00AD, '-', 0x2010, 0x0301, 0x200B, '\r', '\n', 0x2028,
    ];

    [Fact]
    public void FillingAtTheMeasuredWidthGivesTheSameLines() => Check(kerned: false, shaped: false);

    // KL-02: a kerned line refilled at its own width keeps its breaks.
    [Fact]
    public void KernedTextRoundTripsToo() => Check(kerned: true, shaped: false);

    // KL-02: kerned and ligated text refilled at its own width keeps its breaks. Half the spans have no letter spacing,
    // so ligatures form in them.
    [Fact]
    public void ShapedTextRoundTripsToo() => Check(kerned: true, shaped: true);

    private static byte[] KerningGpos() => new Fonts.Layout.TestLayoutTable()
        .Lookup(2, 0, Fonts.Layout.TestLayoutBytes.KernPairs(
            (LayoutTestFont.Space, LayoutTestFont.Letter, -100),
            (LayoutTestFont.Letter, LayoutTestFont.Space, -150),
            (LayoutTestFont.Letter, LayoutTestFont.WideW, -300),
            (LayoutTestFont.WideW, LayoutTestFont.Letter, -600),
            (LayoutTestFont.WideW, LayoutTestFont.WideW, 120)))
        .Feature("kern", [0], "latn")
        .Build();

    private void Check(bool kerned, bool shaped)
    {
        var seed = int.TryParse(Environment.GetEnvironmentVariable("SEED"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var given)
            ? given
            : Random.Shared.Next();
        output.WriteLine($"re-run with SEED={seed}");
        var random = new Random(seed);
        var failures = new List<string>();

        for (var n = 0; n < Paragraphs && failures.Count < 5; n++)
        {
            var paragraph = RandomParagraph(random, kerned, shaped);
            var prepared = PreparedParagraph.Prepare(paragraph);
            foreach (var width in new[] { 1 + (random.NextDouble() * 299), double.PositiveInfinity })
            {
                var first = prepared.Fill(width);
                if (first.Width == 0 || first.Lines.Any(line => line.Width > width + 1e-6))
                {
                    continue;
                }

                var again = prepared.Fill(first.Width);
                if (!Ranges(first).SequenceEqual(Ranges(again)))
                {
                    failures.Add($"paragraph {n} at {width.ToString("R", CultureInfo.InvariantCulture)}: {Describe(paragraph)}");
                }
            }
        }

        Assert.True(failures.Count == 0, $"SEED={seed}: {failures.Count} failures:\n{string.Join("\n", failures)}");
    }

    private static Paragraph RandomParagraph(Random random, bool kerned, bool shaped)
    {
        var spans = new List<TextSpan>();
        var count = 1 + random.Next(4);
        for (var s = 0; s < count; s++)
        {
            var text = new StringBuilder();
            var length = random.Next(41);
            for (var i = 0; i < length; i++)
            {
                text.Append(char.ConvertFromUtf32(Alphabet[random.Next(Alphabet.Length)]));
            }

            // The awkward values by construction: every paragraph has a soft hyphen and a run of spaces.
            if (s == 0)
            {
                text.Insert(random.Next(text.Length + 1), "aa" + (char)0x00AD + "bb");
                text.Insert(random.Next(text.Length + 1), "   ");
            }

            var style = LayoutTestFont.Style(
                size: 6 + (random.NextDouble() * 14),
                lineHeight: random.Next(3) == 0 ? 0.8 + random.NextDouble() : null,
                letterSpacing: shaped && random.Next(2) == 0 ? 0 : -0.5 + (random.NextDouble() * 2.5),
                underline: random.Next(3) == 0,
                strikethrough: random.Next(4) == 0,
                font: (random.Next(2) == 0, kerned, shaped) switch
                {
                    (true, _, true) => Shaped.Value,
                    (false, _, true) => ShapedWithoutHyphen.Value,
                    (true, false, false) => LayoutTestFont.Font,
                    (false, false, false) => WithoutHyphen.Value,
                    (true, true, false) => Kerned.Value,
                    (false, true, false) => KernedWithoutHyphen.Value,
                },
                kerning: kerned,
                ligatures: shaped);
            spans.Add(new TextSpan(text.ToString(), style));
        }

        return new Paragraph(spans, (TextAlignment)random.Next(3));
    }

    private static IEnumerable<(int Start, int Length)> Ranges(TextLayout layout) => layout.Lines.Select(l => (l.Start, l.Length));

    private static string Describe(Paragraph paragraph) => string.Join(
        " | ",
        paragraph.Spans.Select(s =>
            $"size {s.Style.Size:F3}, spacing {s.Style.LetterSpacing:F3}: " +
            string.Join(" ", s.Text.EnumerateRunes().Select(r => r.Value.ToString("X4", CultureInfo.InvariantCulture)))));
}
