using System.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

public sealed class ContentStreamBuilderTests
{
    private static readonly RgbColor Red = new(1, 0, 0);
    private static readonly RgbColor Blue = new(0, 0, 1);
    private static readonly CmykColor Ink = new(100, 50, 0, 10);

    [Theory]
    [InlineData("q Q", "q\nQ\n")]
    [InlineData("cm", "1 0 0 1 72 72 cm\n")]
    [InlineData("w", "0.5 w\n")]
    [InlineData("rg", "0.2 0.4 0.8 rg\n")]
    [InlineData("RG", "1 0 0 RG\n")]
    [InlineData("re f", "72 600 200 100 re\nf\n")]
    [InlineData("re S", "72 600 200 100 re\nS\n")]
    [InlineData("re B", "72 600 200 100 re\nB\n")]
    public void WritesEachOperator(string operators, string expected)
    {
        Assert.Equal(expected, Written(builder => _ = operators switch
        {
            "q Q" => builder.SaveState().RestoreState(),
            "cm" => builder.Transform(1, 0, 0, 1, 72, 72),
            "w" => builder.SetLineWidth(0.5),
            "rg" => builder.SetFillColor(new RgbColor(0.2, 0.4, 0.8)),
            "RG" => builder.SetStrokeColor(Red),
            "re f" => builder.Rectangle(72, 600, 200, 100).Fill(),
            "re S" => builder.Rectangle(72, 600, 200, 100).Stroke(),
            "re B" => builder.Rectangle(72, 600, 200, 100).FillAndStroke(),
            _ => throw new ArgumentOutOfRangeException(nameof(operators)),
        }));
    }

    [Fact]
    public void WritesTheFirstSettingEvenIfItIsTheDefault()
    {
        Assert.Equal("1 w\n", Written(builder => builder.SetLineWidth(1)));
        Assert.Equal("0 0 0 rg\n", Written(builder => builder.SetFillColor(new RgbColor(0, 0, 0))));
    }

    [Fact]
    public void SkipsASettingThatIsAlreadyCurrent()
    {
        Assert.Equal("1 0 0 rg\n", Written(builder => builder.SetFillColor(Red).SetFillColor(Red)));
        Assert.Equal("2 w\n", Written(builder => builder.SetLineWidth(2).SetLineWidth(2)));
        Assert.Equal("0 0 1 RG\n", Written(builder => builder.SetStrokeColor(Blue).SetStrokeColor(Blue)));
        Assert.Equal("1 0 0 rg\n1 0 0 RG\n", Written(builder => builder.SetFillColor(Red).SetStrokeColor(Red)));
    }

    // Spec CM-02: each value divided by 100.
    [Fact]
    public void ACmykFillIsWrittenWithK() => Assert.Equal("1 0.5 0 0.1 k\n", Written(builder => builder.SetFillColor(Ink)));

    [Fact]
    public void ACmykStrokeIsWrittenWithK() => Assert.Equal("1 0.5 0 0.1 K\n", Written(builder => builder.SetStrokeColor(Ink)));

    [Fact]
    public void ACmykColourAlreadySetIsSkipped()
    {
        var same = new CmykColor(100, 50, 0, 10);

        Assert.Equal(
            "1 0.5 0 0.1 k\n1 0.5 0 0.1 K\n",
            Written(builder => builder.SetFillColor(Ink).SetFillColor(same).SetStrokeColor(Ink).SetStrokeColor(same)));
    }

    // P4.3 Review Focus 2: RGB black and CMYK white hold the same RGB default, and each is written when it is set.
    [Fact]
    public void AnRgbAndACmykColourAreNeverTheSame()
    {
        var black = new RgbColor(0, 0, 0);
        var white = new CmykColor(0, 0, 0, 0);

        Assert.Equal(
            "0 0 0 rg\n0 0 0 0 k\n0 0 0 rg\n",
            Written(builder => builder.SetFillColor(black).SetFillColor(white).SetFillColor(black)));
        Assert.Equal(
            "0 0 0 RG\n0 0 0 0 K\n0 0 0 RG\n",
            Written(builder => builder.SetStrokeColor(black).SetStrokeColor(white).SetStrokeColor(black)));
    }

    [Fact]
    public void CmykIsAllowedInsideText() =>
        Assert.Equal("BT\n1 0.5 0 0.1 k\nET\n", Written(builder => builder.BeginText().SetFillColor(Ink).EndText()));

    // P3.19 review, minor 3: under a nesting limit, saves as deep as it allows go through, and a deeper one throws.
    [Fact]
    public void ASaveDeeperThanTheNestingLimitThrows()
    {
        using var builder = new ContentStreamBuilder { NestingLimit = 2 };
        builder.SaveState().SaveState();

        var error = Assert.Throws<InvalidOperationException>(() => builder.SaveState());

        Assert.Equal(
            "PDF/A allows graphics states (q) nested at most 2 deep, and this page nests them deeper. "
            + "Nest fewer transforms, rounded corners or clips.",
            error.Message);
    }

    [Fact]
    public void RestoreStateRestoresTheTrackedValues()
    {
        var written = Written(builder => builder
            .SetFillColor(Red)
            .SaveState()
            .SetFillColor(Blue)
            .RestoreState()
            .SetFillColor(Red)
            .SetFillColor(Blue));

        Assert.Equal("1 0 0 rg\nq\n0 0 1 rg\nQ\n0 0 1 rg\n", written);
    }

    [Fact]
    public void AllowsSeveralRectanglesInOnePath()
    {
        Assert.Equal(
            "0 0 1 1 re\n2 2 1 1 re\nf\n",
            Written(builder => builder.Rectangle(0, 0, 1, 1).Rectangle(2, 2, 1, 1).Fill()));
    }

    [Fact]
    public void RestoreWithoutSaveThrows()
    {
        using var builder = new ContentStreamBuilder();

        Assert.Throws<InvalidOperationException>(builder.RestoreState);
    }

    [Theory]
    [InlineData("f")]
    [InlineData("S")]
    [InlineData("B")]
    public void PaintingWithoutAPathThrows(string paint)
    {
        using var builder = new ContentStreamBuilder();

        Assert.Throws<InvalidOperationException>(() => Paint(builder, paint));
    }

    [Theory]
    [InlineData("rg")]
    [InlineData("RG")]
    [InlineData("w")]
    [InlineData("cm")]
    [InlineData("q")]
    [InlineData("Q")]
    public void ChangingStateInsideAPathThrows(string change)
    {
        using var builder = new ContentStreamBuilder();
        builder.SaveState().Rectangle(0, 0, 1, 1);

        Assert.Throws<InvalidOperationException>(() => _ = change switch
        {
            "rg" => builder.SetFillColor(Red),
            "RG" => builder.SetStrokeColor(Red),
            "w" => builder.SetLineWidth(2),
            "cm" => builder.Transform(1, 0, 0, 1, 0, 0),
            "q" => builder.SaveState(),
            "Q" => builder.RestoreState(),
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        });
    }

    [Fact]
    public void FinishingWithAnOpenPathOrStateThrows()
    {
        using var withPath = new ContentStreamBuilder();
        withPath.Rectangle(0, 0, 1, 1);
        Assert.Throws<InvalidOperationException>(() => withPath.Finish());

        using var withState = new ContentStreamBuilder();
        withState.SaveState();
        Assert.Throws<InvalidOperationException>(() => withState.Finish());
    }

    [Fact]
    public void UsingTheBuilderAfterFinishThrows()
    {
        using var builder = new ContentStreamBuilder();
        builder.SetLineWidth(1).Finish();

        Assert.Throws<InvalidOperationException>(() => builder.SetLineWidth(2));
        Assert.Throws<InvalidOperationException>(() => builder.Finish());
    }

    // Every operand is checked before anything is written, so a call that throws leaves the stream as it was.
    [Theory]
    [InlineData("re", "height")]
    [InlineData("cm", "e")]
    [InlineData("w", "width")]
    public void AThrowingCallWritesNothing(string call, string parameter)
    {
        using var builder = new ContentStreamBuilder();
        builder.SetLineWidth(1);

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => _ = call switch
        {
            "re" => builder.Rectangle(1, 2, 3, double.NaN),
            "cm" => builder.Transform(1, 0, 0, 1, double.PositiveInfinity, 0),
            "w" => builder.SetLineWidth(double.NaN),
            _ => throw new ArgumentOutOfRangeException(nameof(call)),
        });

        Assert.Equal(parameter, error.ParamName);
        Assert.Equal("1 w\n", Encoding.Latin1.GetString(builder.Finish()));
    }

    [Fact]
    public void AnInvalidLineWidthIsRefusedEveryTime()
    {
        using var builder = new ContentStreamBuilder();

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetLineWidth(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetLineWidth(double.PositiveInfinity));
    }

    [Theory]
    [InlineData(-2.0)]
    [InlineData(-0.0001)]
    public void RefusesANegativeLineWidth(double width)
    {
        using var builder = new ContentStreamBuilder();

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetLineWidth(width));
    }

    [Fact]
    public void AcceptsAZeroLineWidth() => Assert.Equal("0 w\n", Written(builder => builder.SetLineWidth(0)));

    [Fact]
    public void IsEmptyUntilSomethingIsWritten()
    {
        using var builder = new ContentStreamBuilder();
        Assert.True(builder.IsEmpty);

        builder.SetLineWidth(1);

        Assert.False(builder.IsEmpty);
    }

    // The canvas's operators (spec VG-02, VG-03; P2.21 plan, ruling 5).
    [Theory]
    [InlineData("m l c h f", "1 2 m\n3 4 l\n1 2 3 4 5 6 c\nh\nf\n")]
    [InlineData("re W n", "0 0 10 10 re\nW n\n")]
    [InlineData("d", "[3 2] 0 d\n")]
    [InlineData("J", "1 J\n")]
    [InlineData("j", "2 j\n")]
    public void WritesEachPathOperator(string operators, string expected)
    {
        Assert.Equal(expected, Written(builder => _ = operators switch
        {
            "m l c h f" => builder.MoveTo(1, 2).LineTo(3, 4).CurveTo(1, 2, 3, 4, 5, 6).ClosePath().Fill(),
            "re W n" => builder.Rectangle(0, 0, 10, 10).ClipAndEndPath(),
            "d" => builder.SetDash([3, 2]),
            "J" => builder.SetLineCap(LineCap.Round),
            "j" => builder.SetLineJoin(LineJoin.Bevel),
            _ => throw new ArgumentOutOfRangeException(nameof(operators)),
        }));
    }

    [Fact]
    public void PathSegmentsNeedAPath()
    {
        Assert.Throws<InvalidOperationException>(() => Written(builder => builder.LineTo(1, 1)));
        Assert.Throws<InvalidOperationException>(() => Written(builder => builder.CurveTo(1, 1, 2, 2, 3, 3)));
        Assert.Throws<InvalidOperationException>(() => Written(builder => builder.ClosePath()));
        Assert.Throws<InvalidOperationException>(() => Written(builder => builder.ClipAndEndPath()));
        Assert.Throws<InvalidOperationException>(() => Written(builder => builder.MoveTo(1, 1).SaveState()));
    }

    [Fact]
    public void OpacityNamesEachPairOnce()
    {
        using var builder = new ContentStreamBuilder();
        builder.SetOpacity(0.5, 1).SaveState().SetOpacity(1, 0.25).RestoreState().SetOpacity(1, 0.25).SetOpacity(0.5, 1).SetOpacity(1, 1);

        Assert.Equal("/GS1 gs\nq\n/GS2 gs\nQ\n/GS2 gs\n/GS1 gs\n/GS3 gs\n", Encoding.Latin1.GetString(builder.Finish()));
        Assert.Equal([("GS1", 0.5, 1.0), ("GS2", 1.0, 0.25), ("GS3", 1.0, 1.0)], builder.ExtGStatesUsed.Select(state => (state.Name.Value, state.FillOpacity, state.StrokeOpacity)));
        Assert.True(builder.NeedsTransparencyGroup);
    }

    [Fact]
    public void TheCurrentOpacityIsntWrittenAgain()
    {
        using var builder = new ContentStreamBuilder();
        builder.SetOpacity(0.5, 1).SetOpacity(0.5, 1).SaveState().SetOpacity(0.5, 1).RestoreState();

        Assert.Equal("/GS1 gs\nq\nQ\n", Encoding.Latin1.GetString(builder.Finish()));
    }

    [Fact]
    public void FullOpacityAtTheStartWritesNothing()
    {
        using var builder = new ContentStreamBuilder();
        builder.SetOpacity(1, 1);

        Assert.Empty(builder.ExtGStatesUsed);
        Assert.False(builder.NeedsTransparencyGroup);
        Assert.True(builder.IsEmpty);
    }

    [Fact]
    public void OpacityIsChecked()
    {
        using var builder = new ContentStreamBuilder();

        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetOpacity(-0.1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetOpacity(1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.SetOpacity(double.NaN, 1));
    }

    private static string Written(Action<ContentStreamBuilder> build)
    {
        using var builder = new ContentStreamBuilder();
        build(builder);
        return Encoding.Latin1.GetString(builder.Finish());
    }

    private static ContentStreamBuilder Paint(ContentStreamBuilder builder, string paint) => paint switch
    {
        "f" => builder.Fill(),
        "S" => builder.Stroke(),
        "B" => builder.FillAndStroke(),
        _ => throw new ArgumentOutOfRangeException(nameof(paint)),
    };
}
