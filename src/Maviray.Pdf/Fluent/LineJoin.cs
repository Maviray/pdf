namespace Maviray.Pdf;

/// <summary>How a stroke turns a corner of its path.</summary>
public enum LineJoin
{
    /// <summary>A sharp point, cut off where it would reach ten times the stroke's width. The default.</summary>
    Miter,

    /// <summary>A rounded corner.</summary>
    Round,

    /// <summary>A corner cut straight across.</summary>
    Bevel,
}
