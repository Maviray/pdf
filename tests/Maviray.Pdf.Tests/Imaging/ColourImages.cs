namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The colour sampler's images (P4.4 plan, ruling 1): 48 x 32 pixels of four quadrants, from the top left in reading
/// order, as <c>tones.jpg</c> has them. The tones are mid tones that Display P3 and sRGB both hold, so a conversion from
/// one to the other doesn't clip.
/// </summary>
internal static class ColourImages
{
    private const int Width = 48;
    private const int Height = 32;

    /// <summary>The quadrants' colours, those of <c>tones.jpg</c>.</summary>
    public static IReadOnlyList<(byte R, byte G, byte B)> Tones { get; } = [(200, 80, 60), (80, 160, 90), (70, 100, 180), (210, 190, 80)];

    /// <summary>The grey PNG's quadrants.</summary>
    public static IReadOnlyList<byte> Greys { get; } = [40, 100, 160, 220];

    /// <summary>An RGB PNG, colour type 2 at 8 bits, of <see cref="Tones"/>.</summary>
    public static byte[] TonesPng() =>
        new TestPngBuilder(Width, Height, 2, 8).Pixels(Samples(i => [Tones[i].R, Tones[i].G, Tones[i].B])).Build();

    /// <summary>A grey PNG, colour type 0 at 8 or 16 bits, of <see cref="Greys"/>, each times 257 at 16 bits.</summary>
    public static byte[] GreyPng(int bitDepth = 8) =>
        new TestPngBuilder(Width, Height, 0, bitDepth)
            .Pixels(Samples(i => [(ushort)(Greys[i] * (bitDepth == 16 ? 257 : 1))]))
            .Build();

    /// <summary>A grey PNG, colour type 0 at 1 bit: black at the top left and the bottom right, white elsewhere.</summary>
    public static byte[] BlackAndWhitePng() =>
        new TestPngBuilder(Width, Height, 0, 1).Pixels(Samples(i => [(ushort)(i is 1 or 2 ? 1 : 0)])).Build();

    /// <summary>
    /// A palette PNG, colour type 3 at 8 bits, whose palette is <see cref="Tones"/> and pixels its indices. With
    /// <paramref name="transparent"/>, its <c>tRNS</c> makes that entry transparent and the others opaque.
    /// </summary>
    public static byte[] PalettePng(int? transparent = null)
    {
        var builder = new TestPngBuilder(Width, Height, 3, 8).Palette([.. Tones]).Pixels(Samples(i => [(ushort)i]));
        if (transparent is { } entry)
        {
            builder.Transparency([.. Enumerable.Range(0, Tones.Count).Select(i => (ushort)(i == entry ? 0 : 255))]);
        }

        return builder.Build();
    }

    /// <summary>An RGB PNG with alpha, colour type 6 at 8 bits, of <see cref="Tones"/>, its bottom left quadrant transparent.</summary>
    public static byte[] TonesWithAlphaPng() =>
        new TestPngBuilder(Width, Height, 6, 8)
            .Pixels(Samples(i => [Tones[i].R, Tones[i].G, Tones[i].B, (ushort)(i == 2 ? 0 : 255)]))
            .Build();

    /// <summary>The samples, row-major, of the quadrant each pixel is in: quadrant <c>(y / 16) * 2 + x / 24</c>.</summary>
    private static ushort[] Samples(Func<int, ushort[]> quadrant)
    {
        var samples = new List<ushort>();
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                samples.AddRange(quadrant((y / (Height / 2) * 2) + (x / (Width / 2))));
            }
        }

        return [.. samples];
    }
}
