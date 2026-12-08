using Maviray.Pdf.Layout;

namespace Maviray.Pdf;

/// <summary>
/// What a page knows about itself (spec CO-04), given to a page component and to a page condition. The page count,
/// whether the page is the last of its page set, and the tallies are known only once the document is laid out. They
/// settle over the layout passes, so a component or a condition may be asked with other values first, and the page is
/// drawn with the settled ones.
/// </summary>
public sealed class PageInfo
{
    private readonly PageTallies _tallies;

    internal PageInfo(int number, int count, bool isFirst, bool isLast, PageTallies? tallies = null)
    {
        Number = number;
        Count = count;
        IsFirst = isFirst;
        IsLast = isLast;
        _tallies = tallies ?? PageTallies.None;
    }

    /// <summary>
    /// The page's number in its numbering, as a page-number span shows it, but as an integer: counted through the whole
    /// document from 1, unless a page set restarts the numbering with <see cref="PageBuilder.PageNumbers"/>. Then it
    /// counts from the restart's start.
    /// </summary>
    public int Number { get; }

    /// <summary>
    /// The number of the last page of the page's numbering, as a page-count span shows it, but as an integer: the
    /// document's page count, unless a page set restarts the numbering with <see cref="PageBuilder.PageNumbers"/>. Then
    /// it is the number of the last page of the page's run, which ends where the next restart begins, or with the
    /// document.
    /// </summary>
    public int Count { get; }

    /// <summary>Whether the page is the first of its page set.</summary>
    public bool IsFirst { get; }

    /// <summary>Whether the page is the last of its page set.</summary>
    public bool IsLast { get; }

    /// <summary>
    /// The sum of the amounts for <paramref name="key"/> drawn on this page, by <c>Tally</c> (spec CO-06): those whose content
    /// is drawn in full here. Keys compare ordinally, and a key that no amount used gives 0.
    /// </summary>
    /// <param name="key">The tally's key.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
    public decimal Tally(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _tallies.ThisPage.GetValueOrDefault(key);
    }

    /// <summary>
    /// The sum of the amounts for <paramref name="key"/> on every earlier page of the document: what a running subtotal
    /// carries to this page. Keys compare ordinally, and a key that no amount used gives 0.
    /// </summary>
    /// <param name="key">The tally's key.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> is null.</exception>
    public decimal TallyBefore(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return _tallies.Before.GetValueOrDefault(key);
    }

    /// <summary>Whether <paramref name="other"/> tells a component everything this one does (P2.16 plan, ruling 6).</summary>
    internal bool Matches(PageInfo other) =>
        Number == other.Number && Count == other.Count && IsFirst == other.IsFirst && IsLast == other.IsLast && _tallies.Matches(other._tallies);
}
