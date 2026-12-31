using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Tests.Layout;

/// <summary>A test element that measures as a part of itself, 10 x 1 points, and throws when it is drawn.</summary>
internal sealed class DrawThrower(string name) : Element(name)
{
    public override Measurement Measure(Size available, PageContext page) => Measurement.Partial(new Size(10, 1), this, available);

    public override bool Draw(Size available, ICanvas canvas, PageContext page) =>
        throw new InvalidOperationException($"{Path} was drawn.");

    public override void Reset()
    {
    }
}
