using Maviray.Pdf.Writer;

namespace Maviray.Pdf;

/// <summary>A colour in RGB, each component from 0 to 255, or in CMYK, each value a percentage from 0 to 100.</summary>
public readonly struct Color : IEquatable<Color>
{
    private readonly byte _r;
    private readonly byte _g;
    private readonly byte _b;

    // Null for an RGB colour, so that default(Color) is still RGB black (spec CM-01).
    private readonly CmykColor? _cmyk;

    private Color(byte r, byte g, byte b)
    {
        _r = r;
        _g = g;
        _b = b;
    }

    private Color(CmykColor cmyk) => _cmyk = cmyk;

    /// <summary>Black, <c>#000000</c>.</summary>
    public static Color Black { get; } = new(0, 0, 0);

    /// <summary>White, <c>#FFFFFF</c>.</summary>
    public static Color White { get; } = new(255, 255, 255);

    /// <summary>The red component, from 0 to 255.</summary>
    /// <exception cref="InvalidOperationException">The colour is a CMYK colour, which has <see cref="C"/>, <see cref="M"/>,
    /// <see cref="Y"/> and <see cref="K"/> instead.</exception>
    public byte R => Rgb(_r);

    /// <summary>The green component, from 0 to 255.</summary>
    /// <exception cref="InvalidOperationException">The colour is a CMYK colour, which has <see cref="C"/>, <see cref="M"/>,
    /// <see cref="Y"/> and <see cref="K"/> instead.</exception>
    public byte G => Rgb(_g);

    /// <summary>The blue component, from 0 to 255.</summary>
    /// <exception cref="InvalidOperationException">The colour is a CMYK colour, which has <see cref="C"/>, <see cref="M"/>,
    /// <see cref="Y"/> and <see cref="K"/> instead.</exception>
    public byte B => Rgb(_b);

    /// <summary>
    /// Whether the colour is in CMYK, with <see cref="C"/>, <see cref="M"/>, <see cref="Y"/> and <see cref="K"/>, rather
    /// than in RGB, with <see cref="R"/>, <see cref="G"/> and <see cref="B"/>.
    /// </summary>
    public bool IsCmyk => _cmyk is not null;

    /// <summary>The cyan value, a percentage from 0 to 100.</summary>
    /// <exception cref="InvalidOperationException">The colour is an RGB colour, which has <see cref="R"/>, <see cref="G"/>
    /// and <see cref="B"/> instead.</exception>
    public double C => Cmyk().Cyan;

    /// <summary>The magenta value, a percentage from 0 to 100.</summary>
    /// <exception cref="InvalidOperationException">The colour is an RGB colour, which has <see cref="R"/>, <see cref="G"/>
    /// and <see cref="B"/> instead.</exception>
    public double M => Cmyk().Magenta;

    /// <summary>The yellow value, a percentage from 0 to 100.</summary>
    /// <exception cref="InvalidOperationException">The colour is an RGB colour, which has <see cref="R"/>, <see cref="G"/>
    /// and <see cref="B"/> instead.</exception>
    public double Y => Cmyk().Yellow;

    /// <summary>The black value, a percentage from 0 to 100.</summary>
    /// <exception cref="InvalidOperationException">The colour is an RGB colour, which has <see cref="R"/>, <see cref="G"/>
    /// and <see cref="B"/> instead.</exception>
    public double K => Cmyk().Black;

    /// <summary>The two colours are equal: both RGB with the same components, or both CMYK with the same values.</summary>
    public static bool operator ==(Color left, Color right) => left.Equals(right);

    /// <summary>The two colours differ: in their kind, or in at least one component or value.</summary>
    public static bool operator !=(Color left, Color right) => !left.Equals(right);

    /// <summary>A colour from its red, green and blue components.</summary>
    /// <param name="r">The red component, from 0 to 255.</param>
    /// <param name="g">The green component, from 0 to 255.</param>
    /// <param name="b">The blue component, from 0 to 255.</param>
    public static Color FromRgb(byte r, byte g, byte b) => new(r, g, b);

    /// <summary>
    /// A colour from its cyan, magenta, yellow and black values in percent, as print shops give them, such as
    /// <c>FromCmyk(100, 50, 0, 10)</c>. The PDF holds the values as given, for print; a viewer shows them as it turns
    /// CMYK into RGB. A document that conforms to PDF/A can't draw one: saving it throws <see cref="LayoutException"/>
    /// where it is drawn.
    /// </summary>
    /// <param name="c">The cyan value, from 0 to 100.</param>
    /// <param name="m">The magenta value, from 0 to 100.</param>
    /// <param name="y">The yellow value, from 0 to 100.</param>
    /// <param name="k">The black value, from 0 to 100.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is below 0, above 100, or not a finite number.</exception>
    public static Color FromCmyk(double c, double m, double y, double k) =>
        new(new CmykColor(Percentage(c, nameof(c)), Percentage(m, nameof(m)), Percentage(y, nameof(y)), Percentage(k, nameof(k))));

    /// <summary>A colour from hexadecimal text: <c>#RRGGBB</c>, or <c>#RGB</c> with each digit doubled, in either case.</summary>
    /// <param name="hex">The text, starting with <c>#</c>, such as <c>#1F4E79</c> or <c>#ABC</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="hex"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="hex"/> isn't <c>#</c> followed by 3 or 6 hexadecimal digits.</exception>
    public static Color FromHex(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        var digits = hex.Length > 0 && hex[0] == '#' ? hex.AsSpan(1) : [];
        if (hex.Length == 0 || hex[0] != '#' || (digits.Length != 3 && digits.Length != 6) || !IsHex(digits))
        {
            throw new ArgumentException($"'{hex}' isn't a colour: write # and 6 hexadecimal digits, such as #1F4E79, or 3, such as #ABC.", nameof(hex));
        }

        return digits.Length == 3
            ? new((byte)(Digit(digits[0]) * 17), (byte)(Digit(digits[1]) * 17), (byte)(Digit(digits[2]) * 17))
            : new((byte)((Digit(digits[0]) * 16) + Digit(digits[1])), (byte)((Digit(digits[2]) * 16) + Digit(digits[3])), (byte)((Digit(digits[4]) * 16) + Digit(digits[5])));
    }

    /// <summary>
    /// Whether <paramref name="other"/> is the same colour: both RGB with the same three components, or both CMYK with the
    /// same four values. A CMYK colour never equals an RGB one.
    /// </summary>
    /// <param name="other">The colour to compare with.</param>
    public bool Equals(Color other) =>
        _cmyk is null
            ? other._cmyk is null && _r == other._r && _g == other._g && _b == other._b
            : _cmyk.Equals(other._cmyk);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Color other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => _cmyk?.GetHashCode() ?? ((_r << 16) | (_g << 8) | _b);

    /// <summary>
    /// The colour as <c>#RRGGBB</c>, or as <c>cmyk(c, m, y, k)</c>, each value as <see cref="double"/> gives it in the
    /// invariant culture, such as <c>cmyk(100, 50, 0, 10)</c>.
    /// </summary>
    public override string ToString() => _cmyk?.ToString() ?? $"#{_r:X2}{_g:X2}{_b:X2}";

    /// <summary>The colour as the writer paints it: its CMYK values, or its DeviceRGB components, each from 0 to 1.</summary>
    internal DeviceColor ToDevice() => _cmyk ?? new DeviceColor(new RgbColor(_r / 255.0, _g / 255.0, _b / 255.0));

    // Written so that NaN fails too: every comparison with NaN is false. Both infinities are out of the range.
    private static double Percentage(double value, string paramName) =>
        value >= 0 && value <= 100
            ? value
            : throw new ArgumentOutOfRangeException(paramName, value, "A CMYK value is a percentage: a number from 0 to 100.");

    private static bool IsHex(ReadOnlySpan<char> digits)
    {
        foreach (var c in digits)
        {
            if (!char.IsAsciiHexDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private static int Digit(char c) => c <= '9' ? c - '0' : (c | 0x20) - 'a' + 10;

    private byte Rgb(byte component) =>
        _cmyk is null
            ? component
            : throw new InvalidOperationException($"{this} is a CMYK colour, so it has no R, G and B. Read C, M, Y and K, or check IsCmyk first.");

    private CmykColor Cmyk() =>
        _cmyk ?? throw new InvalidOperationException($"{this} is an RGB colour, so it has no C, M, Y and K. Read R, G and B, or check IsCmyk first.");
}
