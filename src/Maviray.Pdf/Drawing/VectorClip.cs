namespace Maviray.Pdf.Drawing;

/// <summary>Items drawn clipped to a path, inside every clip around it (spec VG-02).</summary>
internal sealed record VectorClip(VectorPath Path, IReadOnlyList<VectorItem> Items) : VectorItem;
