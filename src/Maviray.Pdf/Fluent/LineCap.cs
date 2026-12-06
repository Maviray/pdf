namespace Maviray.Pdf;

/// <summary>How a stroke ends where its path does.</summary>
public enum LineCap
{
    /// <summary>Square, at the end of the path. The default.</summary>
    Butt,

    /// <summary>A half circle around the end of the path.</summary>
    Round,

    /// <summary>Square, half the stroke's width beyond the end of the path.</summary>
    Square,
}
