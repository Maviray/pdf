using Maviray.Pdf.Drawing;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// Layers stacked in the order they were given, the first at the bottom (spec CO-07), named <c>Layers</c>. Its main layer
/// is named <c>Main</c> in paths, and every other <c>Layer n</c>, counting every layer by its position.
/// <list type="bullet">
/// <item>The main layer drives size and paging: <see cref="Measure"/> returns its measurement unchanged.</item>
/// <item>Every other layer is laid out in the space <see cref="Draw"/> is given, on each page the main layer draws a
/// part of. It must fit in full there, because it can't move the stack to the next page, and it is reset after each
/// page, as a header is (P2.17 plan, rulings 2 and 3).</item>
/// <item>A space with no height holds no part of the main layer, such as a hidden one in a column or a header, or a page
/// break's second part, so the main layer is drawn there alone (P2.17 review).</item>
/// </list>
/// </summary>
internal sealed class Layers : Element
{
    private readonly Slot[] _layers;
    private readonly int _main;

    /// <param name="layers">The layers, from the bottom up.</param>
    /// <param name="main">The main layer's position among them.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="main"/> isn't a position among the layers.</exception>
    public Layers(IReadOnlyList<Element> layers, int main)
        : base("Layers")
    {
        ArgumentNullException.ThrowIfNull(layers);
        if (main < 0 || main >= layers.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(main), main, "The main layer must be one of the layers.");
        }

        _main = main;
        _layers = [.. layers.Select((layer, i) => Adopt(new Slot(i == main ? "Main" : $"Layer {i + 1}", layer)))];
    }

    public override bool ShowsPageCount => _layers.Any(layer => layer.ShowsPageCount);

    public override Measurement Measure(Size available, PageContext page) => _layers[_main].Measure(available, page);

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var advanced = false;
        for (var i = 0; i < _layers.Length; i++)
        {
            var layer = _layers[i];
            if (i == _main)
            {
                advanced = layer.Draw(available, canvas, page);
                continue;
            }

            if (available.Height <= LayoutTolerance.Points)
            {
                continue;
            }

            var measurement = layer.Measure(available, page);
            if (measurement.Fit != Fit.Full)
            {
                // Turned content that is too narrow says so, from where it is (#288).
                var space = measurement.WidthReason is null ? available : measurement.Space;
                throw new LayoutException(
                    $"Page {page.PageNumber} > {measurement.Source.Path}",
                    measurement.Reason ?? $"a layer must fit in full in the space of its Layers, {LayoutErrors.Size(available)}.",
                    space.Width,
                    space.Height);
            }

            _ = layer.Draw(available, canvas, page);
            layer.Reset();
        }

        return advanced;
    }

    public override void Reset()
    {
        foreach (var layer in _layers)
        {
            layer.Reset();
        }
    }
}
