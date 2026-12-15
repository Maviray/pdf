namespace Maviray.Pdf.Drawing;

/// <summary>
/// The shape a shadow draws (spec DC-02; P3.19 plan, ruling 3): a box in points from the current offset, y downward,
/// with circular corners of <paramref name="Radius"/>, blurred by CSS's <paramref name="Blur"/>.
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width, above 0.</param>
/// <param name="Height">The height, above 0.</param>
/// <param name="Radius">The corners' radius, at most half the width and the height.</param>
/// <param name="Blur">CSS's blur, twice the standard deviation. 0 is a sharp edge.</param>
internal readonly record struct ShadowShape(double X, double Y, double Width, double Height, double Radius, double Blur);
