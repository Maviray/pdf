namespace Maviray.Pdf.Writer;

/// <summary>
/// A colour as the writer paints it: an <see cref="RgbColor"/>, in DeviceRGB, or a <see cref="CmykColor"/>, in DeviceCMYK
/// (spec CM-02; P4.3 plan, ruling 3). An RGB and a CMYK colour are never equal, and <c>default</c> is RGB black.
/// </summary>
internal readonly record struct DeviceColor
{
    public DeviceColor(RgbColor rgb) => Rgb = rgb;

    /// <exception cref="ArgumentNullException"><paramref name="cmyk"/> is null.</exception>
    public DeviceColor(CmykColor cmyk)
    {
        ArgumentNullException.ThrowIfNull(cmyk);
        Cmyk = cmyk;
    }

    /// <summary>The RGB colour; its default for a CMYK colour.</summary>
    public RgbColor Rgb { get; }

    /// <summary>The CMYK colour, or null for an RGB one.</summary>
    public CmykColor? Cmyk { get; }

    public bool IsCmyk => Cmyk is not null;

    public static implicit operator DeviceColor(RgbColor rgb) => new(rgb);

    /// <exception cref="ArgumentNullException"><paramref name="cmyk"/> is null.</exception>
    public static implicit operator DeviceColor(CmykColor cmyk) => new(cmyk);
}
