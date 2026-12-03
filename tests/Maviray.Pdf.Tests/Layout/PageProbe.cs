using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>
/// A test element 10 points wide whose height comes from the page it is on (spec CO-04), 0 to hide it. It records every
/// draw's <see cref="PageInfo"/>, in order, across passes. A page set that holds it must use page information, or the
/// engine runs no layout passes for it.
/// </summary>
internal sealed class PageProbe(string name, Func<PageInfo, double> height) : Element(name)
{
    private static readonly RgbColor Black = new(0, 0, 0);

    /// <summary>Each draw's page number, page count, first and last of its set, and whether it was the render pass.</summary>
    public List<(int Number, int Count, bool IsFirst, bool IsLast, bool Render)> Shown { get; } = [];

    public override Measurement Measure(Size available, PageContext page)
    {
        var size = new Size(10, height(page.Info));
        return LayoutTolerance.Fits(size.Width, available.Width) && LayoutTolerance.Fits(size.Height, available.Height) ? Measurement.Full(size, this) : Measurement.None(this, available, size);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        var info = page.Info;
        Shown.Add((info.Number, info.Count, info.IsFirst, info.IsLast, page.IsRenderPass));
        var drawn = height(info);
        if (drawn > 0)
        {
            canvas.FillRectangle(0, 0, 10, drawn, Black);
        }

        return true;
    }

    public override void Reset()
    {
    }
}
