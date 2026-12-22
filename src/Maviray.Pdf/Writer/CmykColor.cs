using System.Globalization;

namespace Maviray.Pdf.Writer;

/// <summary>
/// A colour in the DeviceCMYK space, each value a percentage from 0 to 100, as <c>Color.FromCmyk</c> takes it (spec
/// CM-01). It holds percent, where <see cref="RgbColor"/> holds fractions, so that the operands of <c>k</c> and a
/// shadow's bytes are each one step from the values given (CM-02). It is a class, so that <c>Color</c> holds a reference
/// and stays small (P4.3 plan, ruling 1).
/// </summary>
internal sealed record CmykColor
{
    /// <exception cref="ArgumentOutOfRangeException">A value is below 0, above 100, NaN or infinite.</exception>
    public CmykColor(double cyan, double magenta, double yellow, double black)
    {
        Cyan = Value(cyan, nameof(cyan));
        Magenta = Value(magenta, nameof(magenta));
        Yellow = Value(yellow, nameof(yellow));
        Black = Value(black, nameof(black));
    }

    public double Cyan { get; }

    public double Magenta { get; }

    public double Yellow { get; }

    public double Black { get; }

    /// <summary>The colour as <c>cmyk(c, m, y, k)</c>, each value as <see cref="double"/> gives it in the invariant culture.</summary>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"cmyk({Cyan}, {Magenta}, {Yellow}, {Black})");

    private static double Value(double value, string paramName)
    {
        // Written so that NaN fails too: every comparison with NaN is false. Both infinities are out of the range.
        if (!(value >= 0 && value <= 100))
        {
            throw new ArgumentOutOfRangeException(paramName, value, "A CMYK value must be from 0 to 100.");
        }

        // -0 is kept as 0, so that it prints as 0.
        return value == 0 ? 0 : value;
    }
}
