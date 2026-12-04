namespace Maviray.Pdf;

/// <summary>
/// A block composed again for every page it stands on (spec CO-03), from what the page knows: its number, the page count,
/// and whether it is the first or last page of its set. Place it with
/// <see cref="ContainerExtensions.Component(IContainer, IPageComponent)"/>.
/// <list type="bullet">
/// <item>In a header, a footer, or a table's header and footer rows, it stands on every page they are drawn on.</item>
/// <item>In the flow of the content, it stands on the page the flow reaches it on. It is kept on that page: if it doesn't
/// fit there, it moves to the next page whole and is composed again.</item>
/// <item>It keeps no state. It may be composed several times for one page, while the page count and the last page settle,
/// and on several threads, and everything it may vary by comes in <see cref="PageInfo"/>.</item>
/// </list>
/// </summary>
public interface IPageComponent
{
    /// <summary>Composes the block for one page into <paramref name="container"/>.</summary>
    /// <param name="container">The container to fill, a fresh one for each page.</param>
    /// <param name="page">What the page knows.</param>
    void Compose(IContainer container, PageInfo page);
}
