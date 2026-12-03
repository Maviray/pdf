using Maviray.Pdf.Elements;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>An <c>Image</c> call, with the image it read. Building it lists the image for the PDF/A check (spec IM-08).</summary>
internal sealed class ImageNode(RasterImage image, ImageFit fit) : Node
{
    public override Element Build(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Images?.Add(image);
        return new ImageElement(image, fit);
    }
}
