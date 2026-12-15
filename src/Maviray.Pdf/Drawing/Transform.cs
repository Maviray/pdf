namespace Maviray.Pdf.Drawing;

/// <summary>
/// An affine map in canvas space, with y growing downward (P3.18 plan, ruling 1): x′ = A·x + C·y + E and
/// y′ = B·x + D·y + F, the order in which PDF writes a matrix.
/// </summary>
internal readonly record struct Transform(double A, double B, double C, double D, double E, double F)
{
    /// <summary>The map that leaves every point where it is.</summary>
    public static Transform Identity { get; } = new(1, 0, 0, 1, 0, 0);

    /// <summary>Whether this is exactly <see cref="Identity"/>.</summary>
    public bool IsIdentity => A == 1 && B == 0 && C == 0 && D == 1 && E == 0 && F == 0;

    /// <summary>Whether it maps an upright rectangle onto an upright rectangle: it scales, mirrors, moves, or turns by
    /// quarter turns.</summary>
    public bool IsUpright => (B == 0 && C == 0) || (A == 0 && D == 0);

    /// <summary>Moves every point by (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public static Transform Translation(double x, double y) => new(1, 0, 0, 1, x, y);

    /// <summary>Scales about the origin, by <paramref name="x"/> across and <paramref name="y"/> down.</summary>
    public static Transform Scaling(double x, double y) => new(x, 0, 0, y, 0, 0);

    /// <summary>
    /// Turns about the origin by <paramref name="degrees"/>, clockwise as the page is seen, so (1, 0) goes to (cos, sin).
    /// The angle is first reduced into [0, 360), and the quarter turns are exact.
    /// </summary>
    public static Transform Rotation(double degrees)
    {
        var turn = degrees % 360;
        if (turn < 0)
        {
            turn += 360;
        }

        var (cos, sin) = turn switch
        {
            0 or 360 => (1d, 0d),
            90 => (0d, 1d),
            180 => (-1d, 0d),
            270 => (0d, -1d),
            _ => (Math.Cos(turn * Math.PI / 180), Math.Sin(turn * Math.PI / 180)),
        };
        return new(cos, sin, -sin, cos, 0, 0);
    }

    /// <summary>Where the point (<paramref name="x"/>, <paramref name="y"/>) goes.</summary>
    public (double X, double Y) Apply(double x, double y) => (A * x + C * y + E, B * x + D * y + F);

    /// <summary>This map first, then <paramref name="next"/>.</summary>
    public Transform Then(Transform next) => new(
        A * next.A + B * next.C,
        A * next.B + B * next.D,
        C * next.A + D * next.C,
        C * next.B + D * next.D,
        E * next.A + F * next.C + next.E,
        E * next.B + F * next.D + next.F);

    /// <summary>
    /// The top of the box at (<paramref name="x"/>, <paramref name="y"/>), <paramref name="width"/> ×
    /// <paramref name="height"/>, once mapped: the smallest y of its four corners, as y grows downward (TR-01).
    /// </summary>
    public double TopOfBox(double x, double y, double width, double height) =>
        Math.Min(
            Math.Min(Apply(x, y).Y, Apply(x + width, y).Y),
            Math.Min(Apply(x + width, y + height).Y, Apply(x, y + height).Y));
}
