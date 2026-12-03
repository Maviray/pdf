namespace Maviray.Pdf.Layout;

/// <summary>
/// What a pass ended with (spec CO-04): the page count, and the page each page set ended on, in order. The next layout
/// pass is given it, and the passes have settled when one ends with what it was given (P2.15 plan, ruling 3).
/// </summary>
internal sealed record PassEnd(int Count, IReadOnlyList<int> SetEnds)
{
    /// <summary>Whether page <paramref name="pageNumber"/> was the last of set <paramref name="set"/> (from 0).</summary>
    public bool EndsSet(int set, int pageNumber) => set < SetEnds.Count && SetEnds[set] == pageNumber;

    /// <summary>Whether this pass ended as <paramref name="given"/> did: its count, and with page information, its sets' ends.</summary>
    public bool Matches(PassEnd? given, bool usesPageInfo) =>
        given is not null && Count == given.Count && (!usesPageInfo || SetEnds.SequenceEqual(given.SetEnds));
}
