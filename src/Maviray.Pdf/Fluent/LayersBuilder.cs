using Maviray.Pdf.Fluent.Nodes;

namespace Maviray.Pdf;

/// <summary>
/// Builds layers: content stacked in the order of the calls, the first at the bottom. Exactly one is the main layer, made
/// with <see cref="Main"/>, and every other is made with <see cref="Layer"/>.
/// </summary>
public sealed class LayersBuilder
{
    private readonly LayersNode _node;

    internal LayersBuilder(LayersNode node) => _node = node;

    /// <summary>
    /// A layer over the ones before it, such as a watermark or a background. It is laid out in the space of the whole
    /// stack on every page the main layer draws a part of, so it must fit there in full, and it starts over on each page.
    /// <see cref="ContainerExtensions.Layers(IContainer, Action{LayersBuilder})"/> says where a watermark stays at the same
    /// place on every page.
    /// </summary>
    public IContainer Layer() => Add();

    /// <summary>
    /// The main layer, over the ones before it. It alone decides the size of the stack and how the stack splits across
    /// pages. Call it exactly once.
    /// </summary>
    public IContainer Main()
    {
        _node.Main = _node.Items.Count;
        _node.MainCount++;
        return Add();
    }

    private ContainerSlot Add()
    {
        var slot = new ContainerSlot();
        _node.Items.Add(slot);
        return slot;
    }
}
