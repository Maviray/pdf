namespace Maviray.Pdf.Layout;

/// <summary>
/// What an element's <see cref="Element.Measure"/> found (spec L-03): its fit and its size, and the element the answer
/// comes from with the space that element had, so an error can name the innermost one and its own space (L-05).
/// </summary>
internal readonly struct Measurement
{
    private Measurement(Fit fit, Size size, Element source, Size space, Size? needed, string? reason, bool isTooNarrow = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        Fit = fit;
        Size = size;
        Source = source;
        Space = space;
        Needed = needed;
        Reason = reason;
        IsTooNarrow = isTooNarrow;
    }

    public Fit Fit { get; }

    /// <summary>The size of what fits. Zero for <see cref="Fit.None"/>, which carries no size.</summary>
    public Size Size { get; }

    /// <summary>
    /// For <see cref="Fit.None"/>, the innermost element that can't fit. For <see cref="Fit.Partial"/>, the innermost
    /// element that splits. For <see cref="Fit.Full"/>, the element measured.
    /// </summary>
    public Element Source { get; }

    /// <summary>The space <see cref="Source"/> was measured in, which an error reports. Zero for <see cref="Fit.Full"/>.</summary>
    public Size Space { get; }

    /// <summary>For <see cref="Fit.None"/>, the size the source needs, when it is known.</summary>
    public Size? Needed { get; }

    /// <summary>
    /// For <see cref="Fit.None"/>, why the source can't fit, when an element knows better than "it can never fit": a
    /// table whose header leaves its first row no room, say (P2.7 plan, ruling 1). The paging loop's error gives it.
    /// </summary>
    public string? Reason { get; }

    /// <summary>
    /// <see cref="Reason"/> where the source, in a turned element, needs more width than it has (#288), and null otherwise. An
    /// element whose error has a text of its own, such as a wrap, gives this instead, as where the source isn't turned.
    /// </summary>
    public string? WidthReason => IsTooNarrow ? Reason : null;

    private bool IsTooNarrow { get; }

    public static Measurement Full(Size size, Element source) => new(Fit.Full, size, source, default, null, null);

    /// <summary>Part of <paramref name="source"/> fits in <paramref name="space"/>, taking <paramref name="size"/>.</summary>
    public static Measurement Partial(Size size, Element source, Size space) => new(Fit.Partial, size, source, space, null, null);

    /// <summary>Nothing of <paramref name="source"/> fits in <paramref name="space"/>, for <paramref name="reason"/> if it is given.</summary>
    public static Measurement None(Element source, Size space, Size? needed = null, string? reason = null) =>
        new(Fit.None, default, source, space, needed, reason);

    /// <summary>Nothing of a turned element fits, because <paramref name="source"/> in it needs more width than it has.</summary>
    public static Measurement TooNarrow(Element source, Size space, string reason) =>
        new(Fit.None, default, source, space, null, reason, isTooNarrow: true);

    /// <summary>The same answer with another size, for a container that passes a child's split up with its own size.</summary>
    public Measurement WithSize(Size size) => new(Fit, Fit == Fit.None ? default : size, Source, Space, Needed, Reason, IsTooNarrow);
}
