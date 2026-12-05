using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>
/// A test element 200 points wide and of a fixed height that adds an amount to its page's tally when it is drawn, as the
/// <c>Tally</c> element does (spec CO-06): <see cref="Fit.Full"/> when it fits, and otherwise <see cref="Fit.None"/>.
/// </summary>
internal sealed class TallyBlock(string name, double height, string key, decimal amount) : Element(name)
{
    private static readonly RgbColor Blue = new(0, 0, 1);

    public override Measurement Measure(Size available, PageContext page)
    {
        var size = new Size(200, height);
        return LayoutTolerance.Fits(size.Width, available.Width) && LayoutTolerance.Fits(size.Height, available.Height) ? Measurement.Full(size, this) : Measurement.None(this, available, size);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        page.Recorder?.Add(key, amount, this, page);
        canvas.FillRectangle(0, 0, 200, height, Blue);
        return true;
    }

    public override void Reset()
    {
    }
}
