using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Key frames of VP8 with everything that RFC 6386 allows in one, by name (P4.12 plan, Task 2). libwebp's <c>dwebp</c> gave
/// their samples once: <c>Images/make_vp8_samples.py</c> wrote the SHA-256 of each to <c>Images/vp8-samples.txt</c>.
/// </summary>
internal static class Vp8Kinds
{
    /// <summary>The largest coefficient that can be written.</summary>
    private const int Largest = 2_114;

    /// <summary>The kinds, most of 70 by 50 pixels, which is 5 by 4 macroblocks.</summary>
    public static readonly IReadOnlyDictionary<string, TestVp8Writer> All = Name(
    [
        ("mixed", Mixed(70, 50)),
        .. Each(Vp8Mode.Dc, Vp8Mode.Horizontal, mode => ($"luma {mode}", Mixed(70, 50) with { Luma = _ => mode })),
        .. Each(Vp8Mode.Dc, Vp8Mode.Horizontal, mode => ($"chroma {mode}", Mixed(70, 50) with { Chroma = _ => mode })),
        .. Each(Vp8Mode.Dc, Vp8Mode.HorizontalUp, mode => (
            $"subblocks {mode}", Mixed(70, 50) with { Luma = _ => Vp8Mode.Subblocks, Subblock = (_, _) => mode })),
        .. from level in (int[])[1, 14, 15, 39, 40, 63]
           from sharpness in (int[])[0, 3, 7]
           select ($"normal filter {level}, sharpness {sharpness}", Smooth() with { FilterLevel = level, Sharpness = sharpness }),
        .. from sharpness in (int[])[1, 4, 5]
           select ($"normal filter 8, sharpness {sharpness}", Smooth() with { FilterLevel = 8, Sharpness = sharpness }),
        .. from level in (int[])[1, 15, 40, 63]
           from sharpness in (int[])[0, 3, 7]
           select (
               $"simple filter {level}, sharpness {sharpness}",
               Smooth() with { UsesSimpleFilter = true, FilterLevel = level, Sharpness = sharpness }),
        ("no filter", Smooth() with { FilterLevel = 0, ReferenceDeltas = [30, 0, 0, 0], ModeDeltas = [9, 0, 0, 0] }),
        ("filter deltas", Smooth() with { ReferenceDeltas = [5, 9, 9, 9], ModeDeltas = [-12, 9, 9, 9] }),
        ("filter deltas below 0 and back", Smooth() with { ReferenceDeltas = [-40, 0, 0, 0], ModeDeltas = [45, 0, 0, 0] }),
        ("filter deltas without values", Smooth() with { ReferenceDeltas = [9, 9, 9, 9] }),
        ("segments, absolute", Smooth() with { Segments = new(true, [3, 20, 60, 127], [0, 14, 40, 63], [120, 90, null]) }),
        ("segments, added", Smooth() with { Segments = new(false, [-8, 5, 40, -3], [-20, 9, 25, 43], [null, 90, 200]) }),
        ("segments, added past the ends", Smooth() with
        {
            Quantizer = 100, FilterLevel = 50, Segments = new(false, [-127, 60, 27, 0], [-63, 63, 20, -40], [100, 100, 100]),
            QuantizerDeltas = [9, -9, 12, -12, 15], ReferenceDeltas = [-15, 0, 0, 0], ModeDeltas = [20, 0, 0, 0],
        }),
        ("segments without a map", Smooth() with { Segments = new(true, [50, 1, 1, 1], [33, 0, 0, 0], null) }),
        ("segments without values", Smooth() with { Segments = new(true, null, null, [100, 100, 100]) }),
        .. from count in (int[])[2, 4, 8]
           select ($"{count} partitions", Mixed(70, 50) with { PartitionCount = count }),
        ("8 partitions, 10 rows", Mixed(20, 150) with { PartitionCount = 8 }),
        ("quantizer 0", Mixed(70, 50) with { Quantizer = 0 }),
        ("quantizer 127", Mixed(70, 50, most: 12) with { Quantizer = 127 }),
        .. from delta in Enumerable.Range(0, 5)
           from value in (int[])[-15, 15]
           select (
               $"quantizer delta {delta} of {value}",
               Mixed(70, 50) with { QuantizerDeltas = [.. Enumerable.Range(0, 5).Select(i => i == delta ? value : 0)] }),
        ("probabilities changed", Mixed(70, 50) with { TokenUpdates = i => Noise(5, 9, i) == 0 ? (byte)(1 + Noise(255, 10, i)) : null }),
        ("skipped macroblocks", Mixed(70, 50) with { IsSkipped = index => Noise(2, 11, index) == 0 }),
        ("no marks for skipping", Mixed(70, 50) with { SkipProbability = null }),
        ("blocks of sixteen zeros", Mixed(70, 50) with
        {
            Coefficients = (index, block) => Noise(3, 12, index, block) == 0 ? new int[16] : Coefficients(index, block, 60),
        }),
        ("second-order blocks of zeros", Smooth() with
        {
            Luma = index => (Vp8Mode)Noise(4, 4, index),
            Coefficients = (index, block) => index % 3 == 0 ? Coefficients(index, block, 3) : block == 24 ? new int[16] : [],
        }),
        ("every size of coefficient", Mixed(70, 50) with { Quantizer = 0, Coefficients = EverySize }),
        ("extreme coefficients", Mixed(70, 50) with
        {
            Quantizer = 127, Coefficients = (index, block) => Coefficients(index, block, Largest, 1),
        }),
        .. from version in (int[])[1, 2, 3]
           select ($"version {version}", Mixed(70, 50) with { Version = version }),
        ("ignored bits", Mixed(70, 50) with { SetsIgnoredBits = true }),
    ]);

    /// <summary>The mixed kind in every width and height from 1 to 33 pixels.</summary>
    public static readonly IReadOnlyDictionary<string, TestVp8Writer> Sizes = Name(
    [
        .. from width in Enumerable.Range(1, 33) select ($"{width} by 17", Mixed(width, 17)),
        .. from height in Enumerable.Range(1, 33) where height != 17 select ($"17 by {height}", Mixed(17, height)),
        ("1 by 1", Mixed(1, 1)),
    ]);

    /// <summary>
    /// Data whose partition named is 1 to 24 bytes short, with its length to match. The last byte or two of a partition may have
    /// no use, so pictures of several sizes lose those.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, byte[]> Cuts = new Dictionary<string, byte[]>(
    [
        .. from cut in Enumerable.Range(1, 24)
           from kind in (KeyValuePair<string, byte[]>[])
           [
               new($"the first partition less {cut}", Cut(Mixed(33, 20), -1, cut)),
               new($"the other partition less {cut}", Cut(Mixed(33, 20), 0, cut)),
               new($"the second of four less {cut}", Cut(Mixed(33, 40) with { PartitionCount = 4 }, 1, cut)),
           ]
           select kind,
        .. from height in Enumerable.Range(2, 12)
           from cut in (int[])[1, 2]
           from partition in (int[])[-1, 0]
           select KeyValuePair.Create(
               $"17 by {16 * height}, the {(partition < 0 ? "first" : "other")} partition less {cut}",
               Cut(Mixed(17, 16 * height), partition, cut)),
    ]);

    /// <summary>A picture of every mode and of coefficients of up to <paramref name="most"/>.</summary>
    public static TestVp8Writer Mixed(int width, int height, int most = 60) => new(width, height)
    {
        Segment = index => Noise(4, 1, index),
        IsSkipped = index => Noise(6, 2, index) == 0,
        Luma = index => Noise(2, 3, index) == 0 ? Vp8Mode.Subblocks : (Vp8Mode)Noise(4, 4, index),
        Chroma = index => (Vp8Mode)Noise(4, 5, index),
        Subblock = (index, block) => (Vp8Mode)Noise(10, 6, index, block),
        Coefficients = (index, block) => Coefficients(index, block, most),
    };

    /// <summary>A number from 0 to <paramref name="below"/> less 1, which the others decide.</summary>
    public static int Noise(int below, params ReadOnlySpan<int> keys)
    {
        var hash = 2_166_136_261;
        foreach (var key in keys)
        {
            hash = (hash ^ (uint)key) * 16_777_619;
            hash ^= hash >> 15;
        }

        hash *= 0x2C1B3C6D;
        hash ^= hash >> 13;
        return (int)(hash % (uint)below);
    }

    // Small steps between the blocks, so that the loop filter changes most edges.
    private static TestVp8Writer Smooth() => Mixed(70, 50, most: 3) with { Quantizer = 12 };

    // One in 12 is up to the most, and the others up to 5.
    private static int[] Coefficients(int index, int block, int most, int oneIn = 12)
    {
        var values = new int[Noise(17, 7, index, block)];
        for (var i = 0; i < values.Length; i++)
        {
            if (Noise(5, 8, index, block, i) < 2)
            {
                var size = 1 + Noise(Noise(oneIn, 13, index, block, i) == 0 ? most : Math.Min(most, 5), 14, index, block, i);
                values[i] = Noise(2, 15, index, block, i) == 0 ? size : -size;
            }
        }

        return values[..(Array.FindLastIndex(values, value => value != 0) + 1)];
    }

    // The least and the most of each category, and what lies between them.
    private static int[] EverySize(int index, int block)
    {
        int[] sizes = [1, 2, 3, 4, 5, 6, 7, 8, 10, 11, 14, 18, 19, 27, 34, 35, 50, 66, 67, 100, 200, 400, 700];
        var at = Noise(sizes.Length, 16, index, block);
        return [Noise(2, 17, index, block) == 0 ? sizes[at] : -sizes[at], sizes[(at + 1) % sizes.Length], 0, -sizes[(at + 9) % 12]];
    }

    // Its length is even, since dwebp reads a chunk's byte of padding as data: another partition gets a byte more for that.
    private static byte[] Cut(TestVp8Writer writer, int partition, int bytes)
    {
        var (first, others) = writer.Partitions();
        byte[][] all = [first, .. others];
        all[partition + 1] = all[partition + 1][..^bytes];
        if (writer.Join(all[0], all[1..]).Length % 2 != 0)
        {
            var other = partition < 0 ? 1 : 0;
            all[other] = [.. all[other], 0];
        }

        return writer.Join(all[0], all[1..]);
    }

    private static IEnumerable<(string Name, TestVp8Writer Writer)> Each(
        Vp8Mode first, Vp8Mode last, Func<Vp8Mode, (string Name, TestVp8Writer Writer)> make) =>
        Enumerable.Range((int)first, last - first + 1).Select(mode => make((Vp8Mode)mode));

    private static Dictionary<string, TestVp8Writer> Name((string Name, TestVp8Writer Writer)[] kinds) =>
        kinds.ToDictionary(kind => kind.Name, kind => kind.Writer);
}
