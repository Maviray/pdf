using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Layout;

/// <summary>
/// A page's number in its run, and the run's format (spec PN-01, PN-02; P3.9 plan, ruling 2). Its text is what a
/// page-number span shows on the page, and what PDF's page labels show in the viewer's page box.
/// <list type="bullet">
/// <item><see cref="NumberFormat.Decimal"/>: ASCII digits, with no grouping.</item>
/// <item>Roman numerals: the subtractive form, 1 to <see cref="MaxRoman"/>.</item>
/// <item>Letters: the letter <c>(n − 1) mod 26</c> from <c>a</c>, written <c>(n − 1) / 26 + 1</c> times, so <c>z</c> is 26,
/// <c>aa</c> 27 and <c>aaa</c> 53, as PDFium reads a page label.</item>
/// </list>
/// </summary>
internal readonly record struct PageLabel(int Number, NumberFormat Format)
{
    /// <summary>The largest number Roman numerals write.</summary>
    public const int MaxRoman = 3999;

    // Each value's numeral, largest first, with the subtractive pairs among them.
    private static readonly (int Value, string Numeral)[] Numerals =
        [(1000, "m"), (900, "cm"), (500, "d"), (400, "cd"), (100, "c"), (90, "xc"), (50, "l"), (40, "xl"), (10, "x"), (9, "ix"), (5, "v"), (4, "iv"), (1, "i")];

    /// <summary>Whether <paramref name="format"/> writes Roman numerals, which end at <see cref="MaxRoman"/>.</summary>
    public static bool IsRoman(NumberFormat format) => format is NumberFormat.LowerRoman or NumberFormat.UpperRoman;

    /// <summary>The label's text.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number is below 1, or past <see cref="MaxRoman"/> in Roman
    /// numerals.</exception>
    public override string ToString()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(Number, 1);
        return Format switch
        {
            NumberFormat.LowerRoman => Roman(Number),
            NumberFormat.UpperRoman => Roman(Number).ToUpperInvariant(),
            NumberFormat.LowerLetters => Letters(Number, 'a'),
            NumberFormat.UpperLetters => Letters(Number, 'A'),
            _ => Number.ToString(CultureInfo.InvariantCulture),
        };
    }

    private static string Roman(int number)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(number, MaxRoman);
        var text = new StringBuilder();
        foreach (var (value, numeral) in Numerals)
        {
            for (; number >= value; number -= value)
            {
                _ = text.Append(numeral);
            }
        }

        return text.ToString();
    }

    private static string Letters(int number, char first) => new((char)(first + ((number - 1) % 26)), ((number - 1) / 26) + 1);
}
