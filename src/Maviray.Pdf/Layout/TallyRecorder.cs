namespace Maviray.Pdf.Layout;

/// <summary>
/// The amounts drawn on one page in one pass, by key (spec CO-06). The engine makes one per page, and the page's context
/// carries it, as it carries the diagnostics sink, so a <c>Tally</c> adds to it when it draws (P2.16 plan, ruling 1).
/// </summary>
internal sealed class TallyRecorder
{
    private readonly Dictionary<string, decimal> _amounts = new(StringComparer.Ordinal);

    /// <summary>The page's sums so far, by key.</summary>
    public IReadOnlyDictionary<string, decimal> Amounts => _amounts;

    /// <summary>Adds <paramref name="amount"/> to <paramref name="key"/>'s sum.</summary>
    /// <param name="key">The tally's key.</param>
    /// <param name="amount">The amount.</param>
    /// <param name="source">The element whose content carries the amount, which an overflow names.</param>
    /// <param name="page">The page it is drawn on.</param>
    /// <exception cref="LayoutException">The sum overflows a <see cref="decimal"/>.</exception>
    public void Add(string key, decimal amount, Element source, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(page);
        _ = _amounts.TryGetValue(key, out var sum);
        try
        {
            _amounts[key] = sum + amount;
        }
        catch (OverflowException)
        {
            throw new LayoutException($"Page {page.PageNumber} > {source.Path}", $"the tally '{key}' overflows a decimal on this page.", double.NaN, double.NaN);
        }
    }
}
