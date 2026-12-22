using Maviray.Pdf.Drawing;

namespace Maviray.Pdf.Tests.Fluent;

// What a canvas records (spec VG-01, VG-03; P2.21 plan, rulings 3 and 4): shapes and clips in call order, each shape's
// paints, and the checks at the call.
public sealed class CanvasBuilderTests
{
    private static readonly Color Red = Color.FromHex("#FF0000");
    private static readonly Color Blue = Color.FromHex("#0000FF");

    [Fact]
    public void ShapesAreRecordedInCallOrder()
    {
        var canvas = Canvas();
        canvas.Rectangle(0, 0, 10, 10).Fill(Red, 0.5);
        canvas.Line(0, 0, 10, 10).Stroke(Color.Black, 2, 0.25).Dash(3, 1).Cap(LineCap.Round).Join(LineJoin.Bevel);

        var items = canvas.Finish().Items;

        var filled = Assert.IsType<VectorShape>(items[0]);
        Assert.Equal((Red.ToDevice(), 0.5), (filled.Fill!.Value, filled.FillOpacity));
        Assert.Null(filled.Stroke);
        var stroked = Assert.IsType<VectorShape>(items[1]);
        Assert.Null(stroked.Fill);
        Assert.Equal((Color.Black.ToDevice(), 2.0, 0.25), (stroked.Stroke!.Value, stroked.StrokeWidth, stroked.StrokeOpacity));
        Assert.Equal([3.0, 1.0], stroked.Dash);
        Assert.Equal((LineCap.Round, LineJoin.Bevel), (stroked.Cap, stroked.Join));
        Assert.Equal((LineCap.Butt, LineJoin.Miter), (filled.Cap, filled.Join));
        Assert.Empty(filled.Dash);
    }

    [Fact]
    public void ACallRepeatedReplacesTheFirst()
    {
        var canvas = Canvas();
        canvas.Rectangle(0, 0, 10, 10).Fill(Red).Fill(Blue, 0.75);

        var shape = Assert.IsType<VectorShape>(Assert.Single(canvas.Finish().Items));
        Assert.Equal((Blue.ToDevice(), 0.75), (shape.Fill!.Value, shape.FillOpacity));
    }

    [Fact]
    public void AClipHoldsItsShapes()
    {
        var canvas = Canvas();
        canvas.Clip(p => p.Ellipse(0, 0, 10, 10), inside => inside.Rectangle(0, 0, 5, 5).Fill(Red));
        canvas.Rectangle(20, 0, 5, 5).Fill(Blue);

        var items = canvas.Finish().Items;

        var clip = Assert.IsType<VectorClip>(items[0]);
        Assert.Equal(6, clip.Path.Commands.Count);
        Assert.IsType<VectorShape>(Assert.Single(clip.Items));
        Assert.Equal(Blue.ToDevice(), Assert.IsType<VectorShape>(items[1]).Fill);
    }

    [Fact]
    public void AShapeNeitherFilledNorStrokedThrows()
    {
        var canvas = Canvas();
        canvas.Rectangle(0, 0, 10, 10).Fill(Red);
        canvas.Clip(p => p.Rectangle(0, 0, 50, 50), inside => inside.Line(0, 0, 10, 10));

        var error = Assert.Throws<ArgumentException>(() => canvas.Finish());

        Assert.StartsWith("Shape 2 of the canvas is neither filled nor stroked.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheChecksAtTheCall()
    {
        var shape = Canvas().Rectangle(0, 0, 10, 10);

        Assert.Throws<ArgumentOutOfRangeException>(() => shape.Fill(Red, -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => shape.Fill(Red, 1.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => shape.Stroke(Red, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => shape.Stroke(Red, 1, 1.5));
        Assert.Throws<ArgumentException>(() => shape.Dash());
        Assert.Throws<ArgumentException>(() => shape.Dash(0, 0));
        Assert.Throws<ArgumentException>(() => shape.Dash(-1, 2));
        Assert.Throws<ArgumentException>(() => shape.Dash(double.PositiveInfinity));
        Assert.Throws<ArgumentNullException>(() => shape.Dash(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => shape.Cap((LineCap)7));
        Assert.Throws<ArgumentOutOfRangeException>(() => shape.Join((LineJoin)7));
        Assert.Throws<ArgumentNullException>(() => Canvas().Path(null!));
        Assert.Throws<ArgumentNullException>(() => Canvas().Clip(null!, _ => { }));
        Assert.Throws<ArgumentNullException>(() => Canvas().Clip(_ => { }, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => Canvas().Line(double.NaN, 0, 1, 1));
    }

    [Fact]
    public void WidthAndHeightAreInTheCanvasUnit()
    {
        var canvas = new CanvasBuilder(60, 20, 72 / 25.4);

        var drawing = canvas.Finish();

        Assert.Equal((60.0, 20.0), (canvas.Width, canvas.Height));
        Assert.Equal((60.0, 20.0, 72 / 25.4), (drawing.Width, drawing.Height, drawing.Scale));
    }

    private static CanvasBuilder Canvas() => new(100, 50, 1);
}
