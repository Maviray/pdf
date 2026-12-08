using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>
/// A test element of no size that records, for each draw, what the pass before ended with (spec TC-02), which the page
/// carries as <see cref="PageContext.Known"/>, and whether it was the render pass.
/// </summary>
internal sealed class KnownProbe(string name) : Element(name)
{
    public List<(NavigationRecorder? Known, bool Render)> Draws { get; } = [];

    public override Measurement Measure(Size available, PageContext page) => Measurement.Full(default, this);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        Draws.Add((page.Known, page.IsRenderPass));
        return true;
    }

    public override void Reset()
    {
    }
}
