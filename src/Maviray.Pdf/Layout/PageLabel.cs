using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Layout;

/// <summary>
/// A page's number in its run, and the run's format (spec PN-01, PN-02, PN-04; P3.9 plan, ruling 2). Its text is what a
/// page-number span shows on the page, and what PDF's page labels show in the viewer's page box.
/// <list type="bullet">
/// <item><see cref="NumberFormat.Decimal"/>: ASCII digits, with no grouping.</item>
/// <item>Roman numerals: the subtractive form, 1 to <see cref="Cap"/>.</item>
/// <item>Letters: the letter <c>(n − 1) mod 26</c> from <c>a</c>, written <c>(n − 1) / 26 + 1</c> times, so <c>z</c> is 26,
/// <c>aa</c> 27 and <c>aaa</c> 53, as PDFium reads a page label, up to <see cref="Cap"/>, <c>u</c> 154 times.</item>
/// </list>
/// </summary>
internal readonly record struct PageLabel(int Number, NumberFormat Format)
{
    /// <summary>The largest number Roman numerals and letters write (PN-01, PN-04).</summary>
    public const int Cap = 3999;

    // Each value's numeral, largest first, with the subtractive pairs among them.
    private static readonly (int Value, string Numeral)[] Numerals =
        [(1000, "m"), (900, "cm"), (500, "d"), (400, "cd"), (100, "c"), (90, "xc"), (50, "l"), (40, "xl"), (10, "x"), (9, "ix"), (5, "v"), (4, "iv"), (1, "i")];

    /// <summary>Whether <paramref name="format"/> ends at <see cref="Cap"/>: Roman numerals and letters do, and decimal
    /// doesn't.</summary>
    public static bool IsCapped(NumberFormat format) => IsRoman(format) || format is NumberFormat.LowerLetters or NumberFormat.UpperLetters;

    /// <summary>Whether <paramref name="format"/> writes Roman numerals.</summary>
    public static bool IsRoman(NumberFormat format) => format is NumberFormat.LowerRoman or NumberFormat.UpperRoman;

    /// <summary>What <paramref name="format"/>, one that ends at <see cref="Cap"/> or not, writes, for a message.</summary>
    public static string Written(NumberFormat format) => IsRoman(format) ? "Roman numerals" : IsCapped(format) ? "letters" : "numbers";

    /// <summary>The label's text.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number is below 1, or past <see cref="Cap"/> in Roman numerals
    /// or letters.</exception>
    public override string ToString()
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(Number, 1);
        if (IsCapped(Format))
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(Number, Cap);
        }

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
