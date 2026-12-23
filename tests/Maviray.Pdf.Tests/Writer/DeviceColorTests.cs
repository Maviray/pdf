using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

public sealed class DeviceColorTests
{
    // RGB black and CMYK white hold the same RGB default, and are still two colours (spec CM-02).
    [Fact]
    public void AnRgbAndACmykColourAreNeverEqual()
    {
        DeviceColor rgb = new RgbColor(0, 0, 0);
        DeviceColor cmyk = new CmykColor(0, 0, 0, 0);

        Assert.NotEqual(rgb, cmyk);
        Assert.False(rgb == cmyk);
    }

    [Fact]
    public void DefaultIsRgbBlack()
    {
        var color = default(DeviceColor);

        Assert.False(color.IsCmyk);
        Assert.Null(color.Cmyk);
        Assert.Equal(new RgbColor(0, 0, 0), color.Rgb);
        Assert.Equal(new DeviceColor(new RgbColor(0, 0, 0)), color);
    }

    [Fact]
    public void EachKindKeepsItsColour()
    {
        var rgb = new DeviceColor(new RgbColor(0.2, 0.4, 0.8));
        var cmyk = new DeviceColor(new CmykColor(100, 50, 0, 10));

        Assert.False(rgb.IsCmyk);
        Assert.Equal(new RgbColor(0.2, 0.4, 0.8), rgb.Rgb);
        Assert.Null(rgb.Cmyk);
        Assert.True(cmyk.IsCmyk);
        Assert.Equal(new CmykColor(100, 50, 0, 10), cmyk.Cmyk);
        Assert.Equal(new DeviceColor(new CmykColor(100, 50, 0, 10)), cmyk);
    }

    [Fact]
    public void ANullCmykColourIsRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new DeviceColor((CmykColor)null!));
        Assert.Throws<ArgumentNullException>(() => (DeviceColor)(CmykColor)null!);
    }
}
