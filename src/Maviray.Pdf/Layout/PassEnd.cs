namespace Maviray.Pdf.Layout;

/// <summary>
/// What a pass ended with (spec CO-04): the page count, the page each page set ended on, in order, and each page's
/// tallies. The next layout pass is given it, and the passes have settled when one ends with what it was given (P2.15
/// plan, ruling 3; P2.16 plan, ruling 3). It also keeps what the pass learned of the document's sections and headings,
/// which <see cref="Matches"/> compares when the passes settle places (P3.6 plan, ruling 9; P3.8 plan, ruling 2).
/// </summary>
internal sealed record PassEnd(int Count, IReadOnlyList<int> SetEnds, IReadOnlyList<IReadOnlyDictionary<string, decimal>> Tallies, NavigationRecorder Navigation)
{
    private static readonly IReadOnlyDictionary<string, decimal> NoTallies = new Dictionary<string, decimal>(StringComparer.Ordinal);

    /// <summary>Whether page <paramref name="pageNumber"/> was the last of set <paramref name="set"/> (from 0).</summary>
    public bool EndsSet(int set, int pageNumber) => set < SetEnds.Count && SetEnds[set] == pageNumber;

    /// <summary>The tallies page <paramref name="pageNumber"/> ended with, or none if the pass didn't reach it.</summary>
    public IReadOnlyDictionary<string, decimal> TalliesOf(int pageNumber) =>
        pageNumber >= 1 && pageNumber <= Tallies.Count ? Tallies[pageNumber - 1] : NoTallies;

    /// <summary>
    /// Whether this pass ended as <paramref name="given"/> did: its count; with page information, or when the numbering
    /// <paramref name="restarts"/>, its sets' ends, which set where each run ends (PN-02; P3.9 plan, ruling 6); with page
    /// information, every page's tallies; and when <paramref name="tracksPlaces"/>, its sections' and headings' places
    /// (TC-02).
    /// </summary>
    public bool Matches(PassEnd? given, bool usesPageInfo, bool restarts, bool tracksPlaces) =>
        given is not null
        && Count == given.Count
        && (!(usesPageInfo || restarts) || SetEnds.SequenceEqual(given.SetEnds))
        && (!usesPageInfo || SameTallies(given))
        && (!tracksPlaces || Navigation.SamePlaces(given.Navigation));

    private bool SameTallies(PassEnd other) =>
        Tallies.Count == other.Tallies.Count && Tallies.Zip(other.Tallies).All(pages => PageTallies.SameSums(pages.First, pages.Second));
}
