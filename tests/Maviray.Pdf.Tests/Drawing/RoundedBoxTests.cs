using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Tests.Drawing;

// A box with rounded corners as a path, and the ring between two such boxes (P3.19 plan, ruling 2). Each corner is one
// cubic whose handles lie Kappa times its radii from its ends, as PathBuilder's rectangles have them.
public sealed class RoundedBoxTests
{
    // Kappa times 8.
    private const double K = 4.418277998646349;

    [Fact]
    public void ARoundedBoxRunsClockwiseFromItsTopLeftCorner()
    {
        PathCommand[] expected =
        [
            new(PathCommandKind.MoveTo, 18, 20),
            new(PathCommandKind.LineTo, 102, 20),
            new(PathCommandKind.CurveTo, 102 + K, 20, 110, 28 - K, 110, 28),
            new(PathCommandKind.LineTo, 110, 52),
            new(PathCommandKind.CurveTo, 110, 52 + K, 102 + K, 60, 102, 60),
            new(PathCommandKind.LineTo, 18, 60),
            new(PathCommandKind.CurveTo, 18 - K, 60, 10, 52 + K, 10, 52),
            new(PathCommandKind.LineTo, 10, 28),
            new(PathCommandKind.CurveTo, 10, 28 - K, 18 - K, 20, 18, 20),
            new(PathCommandKind.Close),
        ];

        AssertCommands(expected, RoundedBox.Path(10, 20, 100, 40, CornerRadii.Uniform(8)).Commands);
    }

    // A corner with a radius of 0 either way is square, so it adds no curve.
    [Fact]
    public void ASharpCornerIsAPoint()
    {
        var commands = RoundedBox.Path(0, 0, 100, 40, new CornerRadii((0, 5), (8, 8), (8, 8), (8, 8))).Commands;

        Assert.Equal(new PathCommand(PathCommandKind.MoveTo, 0, 0), commands[0]);
        Assert.Equal([new PathCommand(PathCommandKind.LineTo, 0, 0), new PathCommand(PathCommandKind.Close)], commands.TakeLast(2));
    }

    // The hole runs through the same points the other way, so the nonzero rule leaves it empty.
    [Fact]
    public void ARingsHoleRunsTheOtherWay()
    {
        var commands = RoundedBox.Ring(0, 0, 100, 40, CornerRadii.Uniform(8), 2, 2, 96, 36, CornerRadii.Uniform(6)).Commands;

        var moves = commands.Select((command, index) => (command, index)).Where(item => item.command.Kind == PathCommandKind.MoveTo).ToList();
        Assert.Equal(2, moves.Count);
        Assert.Equal(new PathCommand(PathCommandKind.MoveTo, 8, 2), moves[1].command);
        var next = commands[moves[1].index + 1];
        Assert.Equal(PathCommandKind.CurveTo, next.Kind);
        Assert.Equal((2d, 8d), (next.X3, next.Y3));
    }

    [Fact]
    public void ARingWithAnEmptyHoleIsItsOutline() =>
        AssertCommands(
            RoundedBox.Path(0, 0, 100, 40, CornerRadii.Uniform(8)).Commands,
            RoundedBox.Ring(0, 0, 100, 40, CornerRadii.Uniform(8), 2, 2, 0, 36, CornerRadii.Uniform(6)).Commands);

    private static void AssertCommands(IReadOnlyList<PathCommand> expected, IReadOnlyList<PathCommand> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].Kind, actual[i].Kind);
            double[] wanted = [expected[i].X1, expected[i].Y1, expected[i].X2, expected[i].Y2, expected[i].X3, expected[i].Y3];
            double[] found = [actual[i].X1, actual[i].Y1, actual[i].X2, actual[i].Y2, actual[i].X3, actual[i].Y3];
            Assert.Equal(wanted, found, (a, b) => Math.Abs(a - b) <= 1e-9);
        }
    }
}
