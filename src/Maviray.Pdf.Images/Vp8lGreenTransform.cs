namespace Maviray.Pdf.Imaging;

/// <summary>Adds green to red and to blue (RFC 9649, section 3.5.3).</summary>
internal sealed class Vp8lGreenTransform(int width) : Vp8lTransform(width)
{
    public override void Undo(Span<uint> row, int y)
    {
        foreach (ref var pixel in row)
        {
            var green = (pixel >> 8) & 0xFF;
            pixel = Add(pixel, (green << 16) | green);
        }
    }
}
