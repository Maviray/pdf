namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// Follows a Type 2 path's current point in 1/65536 units, so an accented glyph's components can be placed by
/// rewriting their first moves (spec CF-02; P3.24 plan, ruling 15). Each path operator is checked against its forms;
/// the first that fits none is kept as <see cref="Problem"/>, and the point isn't followed past it.
/// </summary>
internal sealed class Type2PathTracker
{
    private const int Vmoveto = 4;
    private const int Rlineto = 5;
    private const int Hlineto = 6;
    private const int Vlineto = 7;
    private const int Rrcurveto = 8;
    private const int Rmoveto = 21;
    private const int Hmoveto = 22;
    private const int Rcurveline = 24;
    private const int Rlinecurve = 25;
    private const int Vvcurveto = 26;
    private const int Hhcurveto = 27;
    private const int Vhcurveto = 30;
    private const int Hvcurveto = 31;
    private const int Hflex = 0x0C22;
    private const int Flex = 0x0C23;
    private const int Hflex1 = 0x0C24;
    private const int Flex1 = 0x0C25;

    /// <summary>The current point's x, in 1/65536 units.</summary>
    public long X { get; private set; }

    /// <summary>The current point's y, in 1/65536 units.</summary>
    public long Y { get; private set; }

    /// <summary>The first operator whose operands fit none of its forms, such as "rlineto has 3 operands", or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>Whether <paramref name="op"/> is <c>rmoveto</c>, <c>hmoveto</c> or <c>vmoveto</c>.</summary>
    public static bool IsMove(int op) => op is Rmoveto or Hmoveto or Vmoveto;

    /// <summary>Moves the current point to (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public void MoveTo(long x, long y) => (X, Y) = (x, y);

    /// <summary>
    /// Follows a path operator with its operands' values in 1/65536 units, and says whether they fit one of its forms.
    /// </summary>
    public bool Follow(int op, ReadOnlySpan<long> a)
    {
        if (Problem is not null)
        {
            return false;
        }

        var n = a.Length;
        var fits = op switch
        {
            Rmoveto => n == 2,
            Hmoveto or Vmoveto => n == 1,
            Rlineto => n >= 2 && n % 2 == 0,
            Hlineto or Vlineto => n >= 1,
            Rrcurveto => n >= 6 && n % 6 == 0,
            Hhcurveto or Vvcurveto or Hvcurveto or Vhcurveto => n >= 4 && n % 4 is 0 or 1,
            Rcurveline => n >= 8 && (n - 2) % 6 == 0,
            Rlinecurve => n >= 8 && n % 2 == 0,
            Flex => n == 13,
            Hflex => n == 7,
            Hflex1 => n == 9,
            Flex1 => n == 11,
            _ => true,
        };
        if (!fits)
        {
            Problem = $"{Name(op)} has {n} operands";
            return false;
        }

        var (dx, dy) = op switch
        {
            Rmoveto => (a[0], a[1]),
            Hmoveto => (a[0], 0L),
            Vmoveto => (0L, a[0]),
            Rlineto or Rrcurveto or Rcurveline or Rlinecurve => Sums(a),
            Hlineto => Lines(a, horizontal: true),
            Vlineto => Lines(a, horizontal: false),
            Hhcurveto => HhCurves(a),
            Vvcurveto => VvCurves(a),
            Hvcurveto => AlternatingCurves(a, horizontal: true),
            Vhcurveto => AlternatingCurves(a, horizontal: false),
            Flex => Sums(a[..12]),
            Hflex => (a[0] + a[1] + a[3] + a[4] + a[5] + a[6], 0L),
            Hflex1 => (a[0] + a[2] + a[4] + a[5] + a[6] + a[8], 0L),
            Flex1 => Flex1End(a),
            _ => (0L, 0L),
        };
        (X, Y) = (X + dx, Y + dy);
        return true;
    }

    private static string Name(int op) => op switch
    {
        Rmoveto => "rmoveto",
        Hmoveto => "hmoveto",
        Vmoveto => "vmoveto",
        Rlineto => "rlineto",
        Hlineto => "hlineto",
        Vlineto => "vlineto",
        Rrcurveto => "rrcurveto",
        Rcurveline => "rcurveline",
        Rlinecurve => "rlinecurve",
        Vvcurveto => "vvcurveto",
        Hhcurveto => "hhcurveto",
        Vhcurveto => "vhcurveto",
        Hvcurveto => "hvcurveto",
        Flex => "flex",
        Hflex => "hflex",
        Hflex1 => "hflex1",
        _ => "flex1",
    };

    // Operands taken in (dx, dy) pairs.
    private static (long, long) Sums(ReadOnlySpan<long> a)
    {
        long dx = 0, dy = 0;
        for (var i = 0; i + 1 < a.Length; i += 2)
        {
            dx += a[i];
            dy += a[i + 1];
        }

        return (dx, dy);
    }

    // Lines that alternate between horizontal and vertical.
    private static (long, long) Lines(ReadOnlySpan<long> a, bool horizontal)
    {
        long dx = 0, dy = 0;
        for (var i = 0; i < a.Length; i++)
        {
            if (horizontal == (i % 2 == 0))
            {
                dx += a[i];
            }
            else
            {
                dy += a[i];
            }
        }

        return (dx, dy);
    }

    // dy1? {dxa dxb dyb dxc}+: each curve starts and ends horizontal.
    private static (long, long) HhCurves(ReadOnlySpan<long> a)
    {
        long dx = 0, dy = 0;
        var i = 0;
        if (a.Length % 4 == 1)
        {
            dy += a[0];
            i = 1;
        }

        for (; i < a.Length; i += 4)
        {
            dx += a[i] + a[i + 1] + a[i + 3];
            dy += a[i + 2];
        }

        return (dx, dy);
    }

    // dx1? {dya dxb dyb dyc}+: each curve starts and ends vertical.
    private static (long, long) VvCurves(ReadOnlySpan<long> a)
    {
        long dx = 0, dy = 0;
        var i = 0;
        if (a.Length % 4 == 1)
        {
            dx += a[0];
            i = 1;
        }

        for (; i < a.Length; i += 4)
        {
            dy += a[i] + a[i + 2] + a[i + 3];
            dx += a[i + 1];
        }

        return (dx, dy);
    }

    // Curves of four operands that alternate their starting direction; a fifth operand on the last ends it off the axis.
    private static (long, long) AlternatingCurves(ReadOnlySpan<long> a, bool horizontal)
    {
        long dx = 0, dy = 0;
        var curves = a.Length / 4;
        for (var c = 0; c < curves; c++)
        {
            var i = c * 4;
            var last = a.Length % 4 == 1 && c == curves - 1 ? a[^1] : 0;
            if (horizontal == (c % 2 == 0))
            {
                dx += a[i] + a[i + 1] + last;
                dy += a[i + 2] + a[i + 3];
            }
            else
            {
                dy += a[i] + a[i + 2] + last;
                dx += a[i + 1] + a[i + 3];
            }
        }

        return (dx, dy);
    }

    // The last point of flex1 ends level with the start when the curves run more across than up, and plumb otherwise.
    private static (long, long) Flex1End(ReadOnlySpan<long> a)
    {
        var (dx, dy) = Sums(a[..10]);
        return Math.Abs(dx) > Math.Abs(dy) ? (dx + a[10], 0L) : (0L, dy + a[10]);
    }
}
