namespace Maviray.Pdf.Layout;

/// <summary>
/// What a page is told of the tallies (spec CO-04): its own sums from the pass before, and the sums of the pages before it.
/// Keys compare ordinally, and a key that no amount used gives 0 (P2.16 plan, ruling 2).
/// </summary>
internal sealed class PageTallies
{
    private static readonly IReadOnlyDictionary<string, decimal> Empty = new Dictionary<string, decimal>(StringComparer.Ordinal);

    /// <param name="thisPage">The page's own sums, by key.</param>
    /// <param name="before">The sums of every earlier page, by key.</param>
    public PageTallies(IReadOnlyDictionary<string, decimal> thisPage, IReadOnlyDictionary<string, decimal> before)
    {
        ArgumentNullException.ThrowIfNull(thisPage);
        ArgumentNullException.ThrowIfNull(before);
        ThisPage = thisPage;
        Before = before;
    }

    /// <summary>No sums: what the first pass tells every page, and a later pass a page the pass before didn't reach.</summary>
    public static PageTallies None { get; } = new(Empty, Empty);

    public IReadOnlyDictionary<string, decimal> ThisPage { get; }

    public IReadOnlyDictionary<string, decimal> Before { get; }

    /// <summary>Whether <paramref name="other"/> tells the same sums, key for key.</summary>
    public bool Matches(PageTallies other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return SameSums(ThisPage, other.ThisPage) && SameSums(Before, other.Before);
    }

    /// <summary>
    /// Whether two sets of sums tell the same: every key's amount, a missing key counting as 0, as
    /// <see cref="PageInfo.Tally"/> reads it. So passes that differ only by a tally of 0 have settled (P2.16 review).
    /// </summary>
    public static bool SameSums(IReadOnlyDictionary<string, decimal> a, IReadOnlyDictionary<string, decimal> b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return a.All(pair => b.GetValueOrDefault(pair.Key) == pair.Value) && b.All(pair => a.GetValueOrDefault(pair.Key) == pair.Value);
    }
}
