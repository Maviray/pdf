using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Tests.Fluent;

// Paths of the canvas (spec VG-02; P2.21 plan, ruling 2), in canvas units with y downward: rectangles, rounded
// rectangles, ellipses and arcs become moves, lines and cubic curves at the call. K is a quarter circle's handle factor.
public sealed class PathBuilderTests
{
    private const double K = 0.5522847498307936;

    [Fact]
    public void ARectangleIsAClosedSubpath() =>
        AssertCommands(Build(p => p.Rectangle(2, 3, 10, 5)), M(2, 3), L(12, 3), L(12, 8), L(2, 8), Z());

    [Fact]
    public void ARoundedRectangleCurvesEachCorner()
    {
        var commands = Build(p => p.Rectangle(0, 0, 20, 10, cornerRadius: 2));

        AssertCommand(M(2, 0), commands[0]);
        AssertCommand(L(18, 0), commands[1]);
        AssertCommand(C(18 + (2 * K), 0, 20, 2 - (2 * K), 20, 2), commands[2]);
        Assert.Equal(4, commands.Count(command => command.Kind == PathCommandKind.CurveTo));
        Assert.Single(commands, command => command.Kind == PathCommandKind.Close);
        Assert.Equal(PathCommandKind.Close, commands[^1].Kind);
    }

    [Fact]
    public void TheRadiusIsClampedByTheShorterSide()
    {
        var commands = Build(p => p.Rectangle(0, 0, 10, 4, cornerRadius: 5));

        AssertCommand(M(2, 0), commands[0]);
        AssertCommand(C(8 + (2 * K), 0, 10, 2 - (2 * K), 10, 2), commands[2]);
    }

    [Fact]
    public void AnEllipseIsFourQuarterCurves() =>
        AssertCommands(
            Build(p => p.Ellipse(0, 0, 20, 10)),
            M(20, 5),
            C(20, 5 + (5 * K), 10 + (10 * K), 10, 10, 10),
            C(10 - (10 * K), 10, 0, 5 + (5 * K), 0, 5),
            C(0, 5 - (5 * K), 10 - (10 * K), 0, 10, 0),
            C(10 + (10 * K), 0, 20, 5 - (5 * K), 20, 5),
            Z());

    [Fact]
    public void AnArcOfNinetyDegreesIsOneCurve() =>
        AssertCommands(Build(p => p.Arc(0, 0, 10, 10, 0, 90)), M(10, 0), C(10, 10 * K, 10 * K, 10, 0, 10));

    [Fact]
    public void ANegativeSweepRunsCounterClockwise()
    {
        var commands = Build(p => p.Arc(0, 0, 10, 10, 0, -90));

        AssertCommand(C(10, -10 * K, 10 * K, -10, 0, -10), commands[^1]);
    }

    [Fact]
    public void ASweepBeyondAFullTurnIsClamped()
    {
        var commands = Build(p => p.Arc(0, 0, 10, 10, 0, 450));

        Assert.Equal(4, commands.Count(command => command.Kind == PathCommandKind.CurveTo));
        Assert.Equal(10, commands[^1].X3, 9);
        Assert.Equal(0, commands[^1].Y3, 9);
    }

    [Fact]
    public void AnArcAfterAPointStartsWithALine()
    {
        var commands = Build(p => p.MoveTo(0, 0).Arc(20, 0, 10, 10, 0, 90));

        AssertCommand(M(0, 0), commands[0]);
        AssertCommand(L(30, 0), commands[1]);
        Assert.Equal(PathCommandKind.CurveTo, commands[2].Kind);
    }

    [Fact]
    public void AnArcOfNoSweepIsOnlyItsStart() => AssertCommands(Build(p => p.Arc(0, 0, 10, 10, 90, 0)), M(0, 10));

    [Fact]
    public void CloseReturnsToTheSubpathsStart() =>
        AssertCommands(Build(p => p.MoveTo(1, 1).LineTo(5, 1).Close().LineTo(1, 5)), M(1, 1), L(5, 1), Z(), L(1, 5));

    [Fact]
    public void DrawingBeforeAMoveThrows()
    {
        Assert.Throws<InvalidOperationException>(() => new PathBuilder().LineTo(1, 1));
        Assert.Throws<InvalidOperationException>(() => new PathBuilder().CurveTo(1, 1, 2, 2, 3, 3));
        Assert.Throws<InvalidOperationException>(() => new PathBuilder().Close());
    }

    [Fact]
    public void TheChecksAtTheCall()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PathBuilder().MoveTo(double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PathBuilder().MoveTo(0, 0).LineTo(0, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PathBuilder().Rectangle(0, 0, 10, 10, cornerRadius: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PathBuilder().Rectangle(0, 0, -1, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PathBuilder().Ellipse(0, 0, 5, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PathBuilder().Arc(0, 0, -1, 5, 0, 90));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PathBuilder().Arc(0, 0, 5, 5, double.NaN, 90));
    }

    [Fact]
    public void ShapesWithNothingToDrawAreAccepted()
    {
        AssertCommands(Build(p => p.Rectangle(3, 4, 0, 0)), M(3, 4), L(3, 4), L(3, 4), L(3, 4), Z());
        Assert.Equal(6, Build(p => p.Ellipse(0, 0, 0, 0)).Count);
        AssertCommands(Build(p => p.MoveTo(1, 2)), M(1, 2));
    }

    private static List<PathCommand> Build(Action<PathBuilder> path)
    {
        var builder = new PathBuilder();
        path(builder);
        return [.. builder.Path.Commands];
    }

    private static PathCommand M(double x, double y) => new(PathCommandKind.MoveTo, x, y);

    private static PathCommand L(double x, double y) => new(PathCommandKind.LineTo, x, y);

    private static PathCommand C(double x1, double y1, double x2, double y2, double x3, double y3) =>
        new(PathCommandKind.CurveTo, x1, y1, x2, y2, x3, y3);

    private static PathCommand Z() => new(PathCommandKind.Close);

    private static void AssertCommands(List<PathCommand> actual, params PathCommand[] expected)
    {
        Assert.Equal(expected.Length, actual.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            AssertCommand(expected[i], actual[i]);
        }
    }

    private static void AssertCommand(PathCommand expected, PathCommand actual)
    {
        Assert.Equal(expected.Kind, actual.Kind);
        double[] want = [expected.X1, expected.Y1, expected.X2, expected.Y2, expected.X3, expected.Y3];
        double[] got = [actual.X1, actual.Y1, actual.X2, actual.Y2, actual.X3, actual.Y3];
        for (var i = 0; i < want.Length; i++)
        {
            Assert.True(Math.Abs(want[i] - got[i]) < 1e-9, $"{expected.Kind} point {i}: expected {want[i]}, got {got[i]}.");
        }
    }
}
