namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// What a page set's tree asks of the engine, recorded as its nodes build (P2.15 plan, ruling 1). A page component's
/// content doesn't exist until it is laid out, so the tree can't be asked afterwards.
/// </summary>
internal sealed class LayoutNeeds
{
    /// <summary>
    /// Whether a page condition or a page component uses <see cref="Maviray.Pdf.PageInfo"/>, so the engine settles it
    /// over layout passes (CO-04).
    /// </summary>
    public bool PageInfo { get; set; }

    /// <summary>
    /// Whether a contents element or a <c>PageNumberOf</c> span lists sections' and headings' places, so the engine
    /// settles them over layout passes (TC-02).
    /// </summary>
    public bool Places { get; set; }
}
