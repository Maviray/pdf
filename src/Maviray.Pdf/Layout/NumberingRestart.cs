namespace Maviray.Pdf.Layout;

/// <summary>
/// What a page set's <c>PageNumbers</c> call leaves (spec PN-01; P3.9 plan, ruling 3): its first page is numbered
/// <paramref name="Start"/>, in <paramref name="Format"/>, and the run it starts goes on to the next restart.
/// </summary>
/// <param name="Format">How the run writes its numbers.</param>
/// <param name="Start">The number of the run's first page, 1 or more.</param>
internal sealed record NumberingRestart(NumberFormat Format, int Start);
