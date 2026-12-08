namespace Maviray.Pdf.Layout;

/// <summary>
/// The runs of page numbers, known from the page sets before any pass (spec PN-01; P3.9 plan, ruling 3). A run starts at
/// the first set and at each set with a restart, and takes in the sets after it up to the next restart. A first set
/// without a restart is numbered from 1, in <see cref="NumberFormat.Decimal"/>. Where a run's pages start and end is up
/// to each pass.
/// </summary>
internal sealed class PageRuns
{
    private static readonly NumberingRestart FromOne = new(NumberFormat.Decimal, 1);

    private readonly int[] _firstSet;
    private readonly int[] _lastSet;
    private readonly NumberingRestart[] _numbering;

    public PageRuns(IReadOnlyList<PageSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        _firstSet = new int[sets.Count];
        _lastSet = new int[sets.Count];
        _numbering = new NumberingRestart[sets.Count];
        var first = 0;
        var numbering = FromOne;
        for (var s = 0; s < sets.Count; s++)
        {
            if (sets[s].Restart is { } restart)
            {
                Restarts = true;
                first = s;
                numbering = restart;
            }

            _firstSet[s] = first;
            _numbering[s] = numbering;
        }

        var last = sets.Count - 1;
        for (var s = sets.Count - 1; s >= 0; s--)
        {
            _lastSet[s] = last;
            if (_firstSet[s] == s)
            {
                last = s - 1;
            }
        }
    }

    /// <summary>Whether a set restarts the numbering, so the document has runs other than the whole of it.</summary>
    public bool Restarts { get; }

    /// <summary>Whether set <paramref name="set"/> (from 0) starts a run: the first set, or a set with a restart.</summary>
    public bool StartsRun(int set) => _firstSet[set] == set;

    /// <summary>The format and first number of the run set <paramref name="set"/> is in.</summary>
    public NumberingRestart Numbering(int set) => _numbering[set];

    /// <summary>
    /// The number of the last page of the run set <paramref name="set"/> is in, as the pass that ended with
    /// <paramref name="given"/> laid it out: the run's first number plus its length then, less one. That pass numbered
    /// every one of its pages within the limits, so the number fits.
    /// </summary>
    public int LastNumber(int set, PassEnd given)
    {
        ArgumentNullException.ThrowIfNull(given);
        var firstPage = _firstSet[set] == 0 ? 1 : given.SetEnds[_firstSet[set] - 1] + 1;
        return checked(_numbering[set].Start + (given.SetEnds[_lastSet[set]] - firstPage));
    }
}
