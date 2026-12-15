namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>Lengths in the API's units, turned into points and checked at the call (L-02).</summary>
internal static class Units
{
    /// <summary><paramref name="value"/> in points: zero or more, and finite.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The unit isn't defined, or the length is negative or not finite.</exception>
    public static double ToPoints(double value, Unit unit, string paramName)
    {
        CheckUnit(unit);
        if (!(double.IsFinite(value) && value >= 0))
        {
            throw new ArgumentOutOfRangeException(paramName, value, "A length must be zero or more, and finite.");
        }

        return InPoints(value, unit);
    }

    /// <summary>
    /// <paramref name="value"/> in points: a length, zero or more, finite, and in points a number a PDF can hold, so every
    /// sum a rounded box or a shadow makes stays finite (P3.19 plan, ruling 10).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The unit isn't defined, or the length is negative, isn't finite, or is
    /// larger in points than 3.4028235E+38.</exception>
    public static double LengthToPoints(double value, Unit unit, string paramName)
    {
        CheckUnit(unit);
        var points = double.IsFinite(value) ? InPoints(value, unit) : value;
        if (!double.IsFinite(points) || points < 0 || points > float.MaxValue)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "A length must be zero or more, and at most 3.4028235E+38 points.");
        }

        return points;
    }

    /// <summary>
    /// <paramref name="value"/> in points: an offset, of either sign, finite, and in points a number a PDF can hold (P3.18
    /// plan, ruling 10; P3.18 review, minor 2).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The unit isn't defined, or the offset isn't finite, or is larger in
    /// points than 3.4028235E+38.</exception>
    public static double OffsetToPoints(double value, Unit unit, string paramName)
    {
        CheckUnit(unit);
        var points = double.IsFinite(value) ? InPoints(value, unit) : value;
        if (!double.IsFinite(points) || Math.Abs(points) > float.MaxValue)
        {
            throw new ArgumentOutOfRangeException(paramName, value, "An offset must be finite, and at most 3.4028235E+38 points either way.");
        }

        return points;
    }

    private static void CheckUnit(Unit unit)
    {
        if (!Enum.IsDefined(unit))
        {
            throw new ArgumentOutOfRangeException(nameof(unit), unit, "The unit isn't a defined value.");
        }
    }

    private static double InPoints(double value, Unit unit) =>
        unit switch
        {
            Unit.Millimetre => value * 72 / 25.4,
            Unit.Centimetre => value * 72 / 2.54,
            Unit.Inch => value * 72,
            _ => value,
        };
}
