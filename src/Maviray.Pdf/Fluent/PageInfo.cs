namespace Maviray.Pdf;

/// <summary>
/// What a page knows about itself (spec CO-04), given to a page component and to a page condition. The page count, and
/// whether the page is the last of its page set, are known only once the document is laid out. They settle over the
/// layout passes, so a component or a condition may be asked with other values first, and the page is drawn with the
/// settled ones.
/// </summary>
public sealed class PageInfo
{
    internal PageInfo(int number, int count, bool isFirst, bool isLast)
    {
        Number = number;
        Count = count;
        IsFirst = isFirst;
        IsLast = isLast;
    }

    /// <summary>The page's number through the whole document, from 1, as a page-number span shows it.</summary>
    public int Number { get; }

    /// <summary>The document's page count, as a page-count span shows it.</summary>
    public int Count { get; }

    /// <summary>Whether the page is the first of its page set.</summary>
    public bool IsFirst { get; }

    /// <summary>Whether the page is the last of its page set.</summary>
    public bool IsLast { get; }
}
