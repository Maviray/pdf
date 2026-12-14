using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>A test element of a fixed size that records every space it is measured in, in order.</summary>
internal sealed class MeasureProbe(string name, double width, double height) : Element(name)
{
    private static readonly RgbColor Black = new(0, 0, 0);

    /// <summary>Each space it was measured in.</summary>
    public List<Size> Spaces { get; } = [];

    public override Measurement Measure(Size available, PageContext page)
    {
        Spaces.Add(available);
        var size = new Size(width, height);
        return LayoutTolerance.Fits(width, available.Width) && LayoutTolerance.Fits(height, available.Height)
            ? Measurement.Full(size, this)
            : Measurement.None(this, available, size);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        canvas.FillRectangle(0, 0, width, height, Black);
        return true;
    }

    public override void Reset()
    {
    }
}
