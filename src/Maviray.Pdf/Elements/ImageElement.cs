using Maviray.Pdf.Drawing;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Layout;

namespace Maviray.Pdf.Elements;

/// <summary>
/// An image (spec IM-03, IM-04), sized by its fit. It never splits: <see cref="ImageFit.Width"/> moves to the next page
/// where its height doesn't fit, and <see cref="ImageFit.Contain"/> and <see cref="ImageFit.Stretch"/> take the height
/// they are given, but move on where they are given none.
/// </summary>
internal sealed class ImageElement : Element
{
    // A size under this is written as 0 by the writer's "0.####" (P0 D-03), which would make a degenerate matrix.
    private const double Unwritten = 0.00005;

    private readonly RasterImage _image;
    private readonly ImageFit _fit;

    public ImageElement(RasterImage image, ImageFit fit)
        : base("Image")
    {
        ArgumentNullException.ThrowIfNull(image);
        _image = image;
        _fit = fit;

        // The axes as seen: orientations 5 to 8 turn the image a quarter, so each axis takes the other's pixels and
        // resolution. 72 points to the inch.
        var turned = image.Orientation >= 5;
        var pixelsX = turned ? image.PixelHeight : image.PixelWidth;
        var pixelsY = turned ? image.PixelWidth : image.PixelHeight;
        var resolutionX = turned ? image.VerticalResolution : image.HorizontalResolution;
        var resolutionY = turned ? image.HorizontalResolution : image.VerticalResolution;
        OwnSize = new Size(pixelsX * 72 / resolutionX, pixelsY * 72 / resolutionY);
    }

    /// <summary>The image's pixels at its resolution, as seen (IM-03).</summary>
    public Size OwnSize { get; }

    public override Measurement Measure(Size available, PageContext page)
    {
        var width = WidthIn(available);
        var size = SizeIn(available, width);
        if (_fit == ImageFit.Width)
        {
            return LayoutTolerance.Fits(size.Height, available.Height)
                ? Measurement.Full(size, this)
                : Measurement.None(this, available, size);
        }

        // With no height to take, they move on rather than vanish (P2.11 plan, ruling 9).
        return available.Height <= LayoutTolerance.Points
            ? Measurement.None(this, available, new Size(width, width * OwnSize.Height / OwnSize.Width))
            : Measurement.Full(size, this);
    }

    public override bool Draw(Size available, ICanvas canvas, PageContext page)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var size = SizeIn(available, WidthIn(available));
        if (size.Width >= Unwritten && size.Height >= Unwritten)
        {
            // Where the image draws, its file's colour profile that can't be used is reported (IC-05), and its pages that aren't
            // drawn (TF-01). The path is built only for such an image (P4.2 review, minor 1), or by the sink, for one that may
            // be reported at the end (DS-07).
            if (page.IsRenderPass && page.Diagnostics is { } sink)
            {
                if (_image.IgnoredProfileReason is not null)
                {
                    sink.ColorProfileIgnored(_image, $"Page {page.PageNumber} > {Path}", page.PageNumber);
                }

                if (_image.PagesLeftOut > 0)
                {
                    sink.ImagePagesLeftOut(_image, $"Page {page.PageNumber} > {Path}", page.PageNumber);
                }

                sink.ImageDrawn(_image, this, page.PageNumber);
            }

            canvas.DrawImage(_image, 0, 0, size.Width, size.Height);
        }

        return true;
    }

    public override void Reset()
    {
    }

    private double WidthIn(Size available) => double.IsPositiveInfinity(available.Width) ? OwnSize.Width : available.Width;

    private Size SizeIn(Size available, double width)
    {
        var widthsHeight = width * OwnSize.Height / OwnSize.Width;
        var height = double.IsPositiveInfinity(available.Height) ? widthsHeight : available.Height;
        return _fit switch
        {
            ImageFit.Contain => Scaled(Math.Min(width / OwnSize.Width, height / OwnSize.Height)),
            ImageFit.Stretch => new Size(width, height),
            _ => new Size(width, widthsHeight),
        };
    }

    private Size Scaled(double scale) => new(OwnSize.Width * scale, OwnSize.Height * scale);
}
