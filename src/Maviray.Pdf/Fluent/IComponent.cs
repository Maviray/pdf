namespace Maviray.Pdf;

/// <summary>
/// A reusable block, such as an address box or a table of totals (spec CO-02). Place it with
/// <see cref="ContainerExtensions.Component(IContainer, IComponent)"/>: it composes there at the call, as if its content
/// had been written in its place, and it may be placed many times.
/// </summary>
public interface IComponent
{
    /// <summary>Composes the block into <paramref name="container"/>.</summary>
    /// <param name="container">The container to fill.</param>
    void Compose(IContainer container);
}
