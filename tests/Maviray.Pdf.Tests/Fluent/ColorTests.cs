using System.Globalization;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Fluent;

public sealed class ColorTests
{
    [Theory]
    [InlineData("#1F4E79", 0x1F, 0x4E, 0x79)]
    [InlineData("#1f4e79", 0x1F, 0x4E, 0x79)]
    [InlineData("#ABC", 0xAA, 0xBB, 0xCC)]
    [InlineData("#abc", 0xAA, 0xBB, 0xCC)]
    public void FromHexReadsBothForms(string hex, byte r, byte g, byte b)
    {
        var color = Color.FromHex(hex);

        Assert.Equal((r, g, b), (color.R, color.G, color.B));
    }

    [Theory]
    [InlineData("1F4E79")]
    [InlineData("#12345")]
    [InlineData("#1234567")]
    [InlineData("#GGGGGG")]
    [InlineData("# 1F4E7")]
    [InlineData("")]
    public void FromHexRefusesMalformedText(string hex)
    {
        var error = Assert.Throws<ArgumentException>(() => Color.FromHex(hex));

        Assert.Equal("hex", error.ParamName);
    }

    [Fact]
    public void FromHexRefusesNull() => Assert.Throws<ArgumentNullException>(() => Color.FromHex(null!));

    [Fact]
    public void TheComponentsMapOntoRgbColor()
    {
        var device = Color.FromRgb(255, 0, 51).ToDevice();

        Assert.Equal(new DeviceColor(new RgbColor(1, 0, 0.2)), device);
    }

    [Fact]
    public void ACmykColourMapsOntoItsValues()
    {
        var device = Color.FromCmyk(100, 50, 0, 10).ToDevice();

        Assert.True(device.IsCmyk);
        Assert.Equal(new CmykColor(100, 50, 0, 10), device.Cmyk);
    }

    [Fact]
    public void BlackAndWhite()
    {
        Assert.Equal(Color.FromRgb(0, 0, 0), Color.Black);
        Assert.Equal(Color.FromRgb(255, 255, 255), Color.White);
        Assert.NotEqual(Color.Black, Color.White);
    }

    public static TheoryData<string, double> CmykValuesOutOfRange()
    {
        var data = new TheoryData<string, double>();
        foreach (var name in new[] { "c", "m", "y", "k" })
        {
            foreach (var value in new[] { -0.001, 100.001, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                data.Add(name, value);
            }
        }

        return data;
    }

    [Fact]
    public void FromCmykKeepsTheValuesGiven()
    {
        var color = Color.FromCmyk(100, 50, 0, 10);
        var exact = Color.FromCmyk(12.5, 0.25, 99.999, 0);

        Assert.True(color.IsCmyk);
        Assert.Equal((100.0, 50.0, 0.0, 10.0), (color.C, color.M, color.Y, color.K));
        Assert.Equal((12.5, 0.25, 99.999, 0.0), (exact.C, exact.M, exact.Y, exact.K));
    }

    [Fact]
    public void ZeroAndAHundredAreAllowed()
    {
        var none = Color.FromCmyk(0, 0, 0, 0);
        var all = Color.FromCmyk(100, 100, 100, 100);

        Assert.Equal((0.0, 0.0, 0.0, 0.0), (none.C, none.M, none.Y, none.K));
        Assert.Equal((100.0, 100.0, 100.0, 100.0), (all.C, all.M, all.Y, all.K));
    }

    [Theory]
    [MemberData(nameof(CmykValuesOutOfRange))]
    public void FromCmykChecksEachValue(string name, double value)
    {
        double Value(string parameter) => parameter == name ? value : 0;

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Color.FromCmyk(Value("c"), Value("m"), Value("y"), Value("k")));

        Assert.Equal(name, error.ParamName);
        Assert.StartsWith("A CMYK value is a percentage: a number from 0 to 100.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NegativeZeroIsZero()
    {
        var color = Color.FromCmyk(-0.0, 0, 0, 100);

        Assert.Equal(Color.FromCmyk(0, 0, 0, 100), color);
        Assert.Equal(Color.FromCmyk(0, 0, 0, 100).GetHashCode(), color.GetHashCode());
        Assert.Equal("cmyk(0, 0, 0, 100)", color.ToString());
    }

    [Fact]
    public void RgbColoursArentCmyk()
    {
        foreach (var color in new[] { Color.Black, Color.White, Color.FromRgb(1, 2, 3), Color.FromHex("#1F4E79"), default })
        {
            Assert.False(color.IsCmyk);
        }
    }

    [Fact]
    public void ACmykColourHasNoRgbComponents()
    {
        var color = Color.FromCmyk(100, 50, 0, 10);

        foreach (var read in new Func<byte>[] { () => color.R, () => color.G, () => color.B })
        {
            var error = Assert.Throws<InvalidOperationException>(() => read());

            Assert.Equal(
                "cmyk(100, 50, 0, 10) is a CMYK colour, so it has no R, G and B. Read C, M, Y and K, or check IsCmyk first.",
                error.Message);
        }
    }

    [Fact]
    public void AnRgbColourHasNoCmykComponents()
    {
        var color = Color.FromHex("#1F4E79");

        foreach (var read in new Func<double>[] { () => color.C, () => color.M, () => color.Y, () => color.K })
        {
            var error = Assert.Throws<InvalidOperationException>(() => read());

            Assert.Equal(
                "#1F4E79 is an RGB colour, so it has no C, M, Y and K. Read R, G and B, or check IsCmyk first.",
                error.Message);
        }
    }

    [Fact]
    public void CmykColoursAreEqualByTheirValues()
    {
        var color = Color.FromCmyk(100, 50, 0, 10);
        var same = Color.FromCmyk(100, 50, 0, 10);

        Assert.True(color.Equals(same));
        Assert.True(color.Equals((object)same));
        Assert.True(color == same);
        Assert.False(color != same);
        Assert.Equal(color.GetHashCode(), same.GetHashCode());
        foreach (var apart in new[] { Color.FromCmyk(99, 50, 0, 10), Color.FromCmyk(100, 50.5, 0, 10), Color.FromCmyk(100, 50, 1, 10), Color.FromCmyk(100, 50, 0, 10.001) })
        {
            Assert.True(color != apart);
            Assert.False(color.Equals((object)apart));
        }
    }

    [Fact]
    public void ACmykColourNeverEqualsAnRgbOne()
    {
        var pairs = new[]
        {
            (Cmyk: Color.FromCmyk(0, 0, 0, 100), Rgb: Color.Black),
            (Cmyk: Color.FromCmyk(0, 0, 0, 0), Rgb: Color.White),
            (Cmyk: Color.FromCmyk(0, 0, 0, 0), Rgb: default(Color)),
        };

        foreach (var (cmyk, rgb) in pairs)
        {
            Assert.False(cmyk.Equals(rgb));
            Assert.False(rgb.Equals(cmyk));
            Assert.False(cmyk.Equals((object)rgb));
            Assert.False(rgb.Equals((object)cmyk));
            Assert.True(cmyk != rgb);
            Assert.True(rgb != cmyk);
        }
    }

    [Fact]
    public void DefaultIsStillRgbBlack()
    {
        var color = default(Color);

        Assert.True(color == Color.Black);
        Assert.False(color.IsCmyk);
        Assert.Equal((0, 0, 0), (color.R, color.G, color.B));
    }

    [Fact]
    public void ToStringGivesCmykValues()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            foreach (var culture in new[] { "", "de-DE" })
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);

                Assert.Equal("cmyk(100, 50, 0, 10)", Color.FromCmyk(100, 50, 0, 10).ToString());
                Assert.Equal("cmyk(12.5, 0.25, 99.999, 0)", Color.FromCmyk(12.5, 0.25, 99.999, 0).ToString());
                Assert.Equal("#1F4E79", Color.FromHex("#1F4E79").ToString());
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void FontWeightsRunFromThinToBlack()
    {
        Assert.Equal(100, (int)FontWeight.Thin);
        Assert.Equal(400, (int)FontWeight.Normal);
        Assert.Equal(700, (int)FontWeight.Bold);
        Assert.Equal(900, (int)FontWeight.Black);
    }
}
