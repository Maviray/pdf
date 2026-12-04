using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>
/// A test element 10 points wide whose height comes from the page it is on (spec CO-04). It records every draw's page
/// number, its page's tally of <c>key</c> and the tally before it, in order, across passes. A page set that holds it must
/// use page information, or the engine runs no layout passes for it.
/// </summary>
internal sealed class TallyProbe(string name, string key, Func<PageInfo, double> height) : Element(name)
{
    private static readonly RgbColor Black = new(0, 0, 0);

    /// <summary>Each draw's page number, tally, tally before, and whether it was the render pass.</summary>
    public List<(int Number, decimal Tally, decimal Before, bool Render)> Shown { get; } = [];

    public override Measurement Measure(Size available, PageContext page)
    {
        var size = new Size(10, height(page.Info));
        return LayoutTolerance.Fits(size.Width, available.Width) && LayoutTolerance.Fits(size.Height, available.Height) ? Measurement.Full(size, this) : Measurement.None(this, available, size);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        var info = page.Info;
        Shown.Add((info.Number, info.Tally(key), info.TallyBefore(key), page.IsRenderPass));
        canvas.FillRectangle(0, 0, 10, height(info), Black);
        return true;
    }

    public override void Reset()
    {
    }
}
