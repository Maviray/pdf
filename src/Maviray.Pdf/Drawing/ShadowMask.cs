namespace Maviray.Pdf.Drawing;

/// <summary>
/// A blurred shadow's greyscale mask (spec DC-02; P3.19 plan, ruling 9): the shape, a box of <paramref name="Width"/> ×
/// <paramref name="Height"/> points with circular corners of <paramref name="Radius"/>, blurred with a standard deviation
/// of half of <paramref name="Blur"/>. It covers the shape and three standard deviations around it, at 4 pixels a point,
/// or fewer for a mask that would be larger than 2048 × 2048 pixels. Its pixels come from double additions,
/// multiplications and comparisons, which round alike on every platform, then from integers only, so each mask has the
/// same bytes everywhere. Two masks are equal when their four values are.
/// </summary>
/// <param name="Width">The shape's width in points, above 0.</param>
/// <param name="Height">The shape's height in points, above 0.</param>
/// <param name="Radius">The corners' radius in points, at most half the width and the height.</param>
/// <param name="Blur">CSS's blur in points, twice the standard deviation.</param>
internal sealed record ShadowMask(double Width, double Height, double Radius, double Blur)
{
    /// <summary>The most pixels a mask has, 2048 × 2048.</summary>
    private const double MostPixels = 4_194_304;

    /// <summary>3·√(2π) / 4, the W3C's factor from a standard deviation to a box's size.</summary>
    private const double BoxFactor = 1.8799712059732503;

    /// <summary>A sample's count in a pixel's value: 16 samples make 65,536.</summary>
    private const int SampleValue = 4096;

    /// <summary>The standard deviation in points.</summary>
    public double Sigma => Blur / 2;

    /// <summary>The space around the shape in points, three standard deviations.</summary>
    public double Margin => 3 * Sigma;

    /// <summary>The pixels a point: 4, halved while the mask would have more than 2048 × 2048 pixels.</summary>
    public double Density
    {
        get
        {
            var density = 4.0;
            while (Math.Ceiling(OuterWidth * density) * Math.Ceiling(OuterHeight * density) > MostPixels)
            {
                density /= 2;
            }

            return density;
        }
    }

    /// <summary>The mask's width in pixels.</summary>
    public int PixelWidth => (int)Math.Ceiling(OuterWidth * Density);

    /// <summary>The mask's height in pixels.</summary>
    public int PixelHeight => (int)Math.Ceiling(OuterHeight * Density);

    private double OuterWidth => Width + (2 * Margin);

    private double OuterHeight => Height + (2 * Margin);

    /// <summary>The W3C's box size for a standard deviation of <paramref name="sigma"/> pixels: ⌊sigma · 3·√(2π) / 4 + 0.5⌋.</summary>
    public static int BoxSize(double sigma) => (int)Math.Floor((sigma * BoxFactor) + 0.5);

    /// <summary>The mask's rows, top first, <see cref="PixelWidth"/> bytes each, from 0 for none to 255 for full.</summary>
    public byte[] Pixels()
    {
        var density = Density;
        var width = PixelWidth;
        var height = PixelHeight;
        var values = Coverage(density, width, height);
        var size = BoxSize(Sigma * density);
        BlurLines(values, lines: height, length: width, lineStep: width, step: 1, size);
        BlurLines(values, lines: width, length: height, lineStep: 1, step: width, size);

        var pixels = new byte[values.Length];
        for (var k = 0; k < values.Length; k++)
        {
            pixels[k] = (byte)(((values[k] * 255) + 32_768) / 65_536);
        }

        return pixels;
    }

    /// <summary>
    /// Each pixel's coverage, from 0 to 65,536: 4,096 for each of its 4 × 4 samples in the shape. A sample is in it when
    /// it is in the box and, in a corner's square, within the radius of the corner's centre. A pixel that has no sample in
    /// a corner's square counts its columns' samples in the box times its rows'.
    /// </summary>
    private int[] Coverage(double density, int width, int height)
    {
        var left = Margin * density;
        var top = left;
        var right = left + (Width * density);
        var bottom = top + (Height * density);
        var radius = Radius * density;
        var (columns, columnsInCorners) = Samples(width, left, right, radius);
        var (rows, rowsInCorners) = Samples(height, top, bottom, radius);

        var values = new int[width * height];
        for (var j = 0; j < height; j++)
        {
            for (var i = 0; i < width; i++)
            {
                var count = rowsInCorners[j] && columnsInCorners[i]
                    ? CornerCount(i, j, left, top, right, bottom, radius)
                    : columns[i] * rows[j];
                values[(j * width) + i] = count * SampleValue;
            }
        }

        return values;
    }

    /// <summary>
    /// For each pixel along one side, how many of its four samples lie from <paramref name="start"/> to
    /// <paramref name="end"/>, and whether any of those lies within <paramref name="radius"/> of either.
    /// </summary>
    private static (int[] Counts, bool[] InCorners) Samples(int pixels, double start, double end, double radius)
    {
        var counts = new int[pixels];
        var inCorners = new bool[pixels];
        for (var i = 0; i < pixels; i++)
        {
            for (var a = 0; a < 4; a++)
            {
                var s = i + (((2 * a) + 1) / 8.0);
                if (s >= start && s <= end)
                {
                    counts[i]++;
                    inCorners[i] |= s < start + radius || s > end - radius;
                }
            }
        }

        return (counts, inCorners);
    }

    /// <summary>How many of pixel (<paramref name="i"/>, <paramref name="j"/>)'s 16 samples are in the rounded shape.</summary>
    private static int CornerCount(int i, int j, double left, double top, double right, double bottom, double radius)
    {
        var count = 0;
        for (var b = 0; b < 4; b++)
        {
            var y = j + (((2 * b) + 1) / 8.0);
            for (var a = 0; a < 4; a++)
            {
                var x = i + (((2 * a) + 1) / 8.0);
                if (x >= left && x <= right && y >= top && y <= bottom && InCorner(x, y, left, top, right, bottom, radius))
                {
                    count++;
                }
            }
        }

        return count;
    }

    /// <summary>Whether a point in the box is outside every corner's square, or within the radius of its centre.</summary>
    private static bool InCorner(double x, double y, double left, double top, double right, double bottom, double radius)
    {
        var centreX = x < left + radius ? left + radius : x > right - radius ? right - radius : x;
        var centreY = y < top + radius ? top + radius : y > bottom - radius ? bottom - radius : y;
        if (centreX == x || centreY == y)
        {
            return true;
        }

        var dx = x - centreX;
        var dy = y - centreY;
        return (dx * dx) + (dy * dy) <= radius * radius;
    }

    /// <summary>
    /// Three box blurs of size <paramref name="size"/> along each of <paramref name="lines"/> lines, as the W3C's text for
    /// <c>feGaussianBlur</c> has them: for an odd size, three windows of it, centred; for an even size, one from i − size/2
    /// to i + size/2 − 1, one from i − size/2 + 1 to i + size/2, and one of size + 1 from i − size/2 to i + size/2; for a
    /// size of 0 or 1, none.
    /// </summary>
    private static void BlurLines(int[] values, int lines, int length, int lineStep, int step, int size)
    {
        if (size < 2)
        {
            return;
        }

        var half = size / 2;
        (int Before, int After)[] windows = size % 2 == 1
            ? [(half, half), (half, half), (half, half)]
            : [(half, half - 1), (half - 1, half), (half, half)];
        var line = new int[length];
        var blurred = new int[length];
        for (var n = 0; n < lines; n++)
        {
            var start = n * lineStep;
            for (var k = 0; k < length; k++)
            {
                line[k] = values[start + (k * step)];
            }

            Box(line, blurred, windows[0]);
            Box(blurred, line, windows[1]);
            Box(line, blurred, windows[2]);
            for (var k = 0; k < length; k++)
            {
                values[start + (k * step)] = blurred[k];
            }
        }
    }

    /// <summary>
    /// One box blur: each output is the sum of its window, plus half its size, over its size, in integers. Pixels outside
    /// the line count as 0.
    /// </summary>
    private static void Box(int[] source, int[] target, (int Before, int After) window)
    {
        var size = window.Before + window.After + 1;
        var length = source.Length;
        long sum = 0;
        for (var m = 0; m <= window.After && m < length; m++)
        {
            sum += source[m];
        }

        for (var k = 0; k < length; k++)
        {
            target[k] = (int)((sum + (size / 2)) / size);
            var entering = k + window.After + 1;
            if (entering < length)
            {
                sum += source[entering];
            }

            var leaving = k - window.Before;
            if (leaving >= 0)
            {
                sum -= source[leaving];
            }
        }
    }
}
