using System.Globalization;

namespace Maviray.Pdf.Benchmarks;

/// <summary>
/// The report's footer: the page's number and count, and the running total of words through the page, from the tally
/// <c>words</c> that each paragraph adds to (P3.1 plan, ruling 7).
/// </summary>
public sealed class WordCountFooter : IPageComponent
{
    /// <inheritdoc/>
    public void Compose(IContainer container, PageInfo page) =>
        container.AlignCenter().Text(string.Create(
            CultureInfo.InvariantCulture,
            $"Seite {page.Number} von {page.Count} · {page.TallyBefore("words") + page.Tally("words")} Wörter"));
}
