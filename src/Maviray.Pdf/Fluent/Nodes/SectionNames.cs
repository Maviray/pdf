namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// The section names a document's tree has claimed, while a save builds it (spec LK-01; P3.6 plan, ruling 4). A name is
/// claimed once. A page component's content is built again for every page it is composed on, so claims made with the
/// same owner, the page component's place, are the same section composed again.
/// </summary>
internal sealed class SectionNames
{
    private readonly Dictionary<string, object?> _owners = new(StringComparer.Ordinal);

    /// <summary>
    /// Claims <paramref name="name"/> for <paramref name="owner"/>: null outside a page component. False when another
    /// place has it, or when a second section outside a page component asks for it.
    /// </summary>
    public bool Claim(string name, object? owner)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (_owners.TryGetValue(name, out var claimed))
        {
            return owner is not null && ReferenceEquals(claimed, owner);
        }

        _owners.Add(name, owner);
        return true;
    }
}
