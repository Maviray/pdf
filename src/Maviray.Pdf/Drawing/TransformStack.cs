namespace Maviray.Pdf.Drawing;

/// <summary>
/// The transforms a canvas has pushed (P3.18 plan, ruling 3), composed into one map from the canvas's own coordinates,
/// offsets included, to where they are drawn.
/// </summary>
internal sealed class TransformStack
{
    private readonly Stack<(Transform Saved, Transform Matrix)> _pushed = new();

    /// <summary>Every pushed transform, the last pushed first, as one map. The identity while none is pushed.</summary>
    public Transform Current { get; private set; } = Transform.Identity;

    /// <summary>How many transforms are pushed.</summary>
    public int Count => _pushed.Count;

    /// <summary>
    /// Pushes <paramref name="local"/>, which has its origin at the offset (<paramref name="x"/>, <paramref name="y"/>).
    /// </summary>
    /// <returns>Its matrix in the canvas's coordinates, about that offset.</returns>
    public Transform Push(Transform local, double x, double y)
    {
        var matrix = Transform.Translation(-x, -y).Then(local).Then(Transform.Translation(x, y));
        _pushed.Push((Current, matrix));
        Current = matrix.Then(Current);
        return matrix;
    }

    /// <summary>Undoes the last <see cref="Push"/>.</summary>
    /// <returns>The matrix that <see cref="Push"/> returned for it.</returns>
    /// <exception cref="InvalidOperationException">No transform is pushed.</exception>
    public Transform Pop()
    {
        if (Count == 0)
        {
            throw new InvalidOperationException("No transform is pushed.");
        }

        var (saved, matrix) = _pushed.Pop();
        Current = saved;
        return matrix;
    }

    /// <summary>
    /// Whether an area drawn now through <paramref name="area"/> lands where the offsets alone put it: the area's
    /// transform is the identity, and so is what <paramref name="stack"/> holds. A canvas creates its stack on its first
    /// push, so <paramref name="stack"/> may be null.
    /// </summary>
    public static bool Untransformed(TransformStack? stack, Transform area) =>
        area.IsIdentity && (stack is null || stack.Current.IsIdentity);

    /// <summary>
    /// The map of an area drawn at the offset (<paramref name="x"/>, <paramref name="y"/>) through <paramref name="area"/>:
    /// the area's transform, then the offset, then what <paramref name="stack"/> holds, if it exists.
    /// </summary>
    public static Transform Through(TransformStack? stack, Transform area, double x, double y) =>
        area.Then(Transform.Translation(x, y)).Then(stack?.Current ?? Transform.Identity);
}
