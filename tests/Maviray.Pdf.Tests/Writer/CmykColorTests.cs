using System.Globalization;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

public sealed class CmykColorTests
{
    private static readonly string[] Names = ["cyan", "magenta", "yellow", "black"];

    public static TheoryData<int, double> ValuesOutOfRange()
    {
        var data = new TheoryData<int, double>();
        for (var index = 0; index < 4; index++)
        {
            foreach (var value in new[] { -0.001, 100.001, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                data.Add(index, value);
            }
        }

        return data;
    }

    [Fact]
    public void TheValuesAreKept()
    {
        var color = new CmykColor(12.5, 0.25, 99.999, 0);
        var black = new CmykColor(0, 0, 0, 100);

        Assert.Equal((12.5, 0.25, 99.999, 0.0), (color.Cyan, color.Magenta, color.Yellow, color.Black));
        Assert.Equal((0.0, 0.0, 0.0, 100.0), (black.Cyan, black.Magenta, black.Yellow, black.Black));
    }

    [Theory]
    [MemberData(nameof(ValuesOutOfRange))]
    public void EachValueIsChecked(int index, double value)
    {
        var values = new double[4];
        values[index] = value;

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => new CmykColor(values[0], values[1], values[2], values[3]));

        Assert.Equal(Names[index], error.ParamName);
        Assert.StartsWith("A CMYK value must be from 0 to 100.", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NegativeZeroIsZero()
    {
        var color = new CmykColor(-0.0, 0, 0, 100);

        Assert.False(double.IsNegative(color.Cyan));
        Assert.Equal(new CmykColor(0, 0, 0, 100), color);
        Assert.Equal(new CmykColor(0, 0, 0, 100).GetHashCode(), color.GetHashCode());
        Assert.Equal("cmyk(0, 0, 0, 100)", color.ToString());
    }

    [Fact]
    public void ToStringGivesTheValues()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            foreach (var culture in new[] { "", "de-DE" })
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);

                Assert.Equal("cmyk(12.5, 0.25, 99.999, 0)", new CmykColor(12.5, 0.25, 99.999, 0).ToString());
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
