using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

public sealed class MeasurementTests
{
    private static readonly FixedBlock Block = new("Block", 10, 20, new RgbColor(0, 0, 0));

    [Fact]
    public void NoneCarriesNoSize()
    {
        var measurement = Measurement.None(Block, new Size(5, 5));

        Assert.Equal(Fit.None, measurement.Fit);
        Assert.Equal(new Size(0, 0), measurement.Size);
        Assert.Null(measurement.Needed);
    }

    [Fact]
    public void NoneKeepsTheSpaceAndWhatTheElementNeeds()
    {
        var measurement = Measurement.None(Block, new Size(5, 5), new Size(10, 20));

        Assert.Equal(new Size(5, 5), measurement.Space);
        Assert.Equal(new Size(10, 20), measurement.Needed);
    }

    // A container that knows why its content can't fit gives the reason, which the paging loop's error then gives
    // (P2.7 plan, ruling 1).
    [Fact]
    public void ANoneCarriesItsReason()
    {
        var measurement = Measurement.None(Block, new Size(5, 5), reason: "it is too tall.");

        Assert.Equal("it is too tall.", measurement.Reason);
        Assert.Null(Measurement.None(Block, new Size(5, 5)).Reason);
        Assert.Null(Measurement.Full(new Size(1, 2), Block).Reason);
    }

    [Fact]
    public void WithSizeKeepsIt()
    {
        var passedUp = Measurement.None(Block, new Size(5, 5), new Size(10, 20), "it is too tall.").WithSize(new Size(50, 60));

        Assert.Equal(("it is too tall.", new Size(10, 20)), (passedUp.Reason, passedUp.Needed));
    }

    [Fact]
    public void EachFactoryKeepsItsFitSizeAndSource()
    {
        var full = Measurement.Full(new Size(1, 2), Block);
        var partial = Measurement.Partial(new Size(3, 4), Block, new Size(30, 4));

        Assert.Equal((Fit.Full, new Size(1, 2)), (full.Fit, full.Size));
        Assert.Equal((Fit.Partial, new Size(3, 4), new Size(30, 4)), (partial.Fit, partial.Size, partial.Space));
        Assert.Same(Block, full.Source);
        Assert.Same(Block, partial.Source);
        Assert.Same(Block, Measurement.None(Block, default).Source);
    }

    [Fact]
    public void WithSizeKeepsTheSourceAndItsSpace()
    {
        var passedUp = Measurement.Partial(new Size(3, 4), Block, new Size(30, 4)).WithSize(new Size(50, 60));

        Assert.Equal((Fit.Partial, new Size(50, 60), new Size(30, 4)), (passedUp.Fit, passedUp.Size, passedUp.Space));
        Assert.Same(Block, passedUp.Source);
    }
}
