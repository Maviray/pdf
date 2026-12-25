using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The decoder against Pillow, which decodes with libjpeg-turbo (spec JD-03): the mean difference is at most 0.5, and the
/// largest what ruling 13 of P4.6's plan allows, or 2 for interpolated samples as stored. The two round their inverse DCTs,
/// and their chroma, each its own way.
/// </summary>
public sealed class JpegPillowTests(ITestOutputHelper output)
{
    // The benchmarks' images, from the folder of the test images.
    private const string Benchmarks = "../../../../benchmarks/Maviray.Pdf.Benchmarks/Images/";

    public static TheoryData<string> Files
    {
        get
        {
            var images = Path.GetDirectoryName(TestImages.FilePath("grey.jpg"))!;
            return
            [
                .. Directory.GetFiles(images, "*.jpg").Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal),
                .. Directory.GetFiles(images + "/" + Benchmarks, "*.jpg").Select(file => Benchmarks + Path.GetFileName(file)).Order(StringComparer.Ordinal),
            ];
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void EachTestImageMatches(string file) => AssertMatches(Path.GetFileName(file), TestImages.FilePath(file));

    // Each component's factors, across and down, in the frame's order; and an Adobe marker's transform. libjpeg isn't the
    // reference where one axis is at half and the other at a third or a quarter, so no row has both (ruling 11). The two
    // rows with quantizers of 16 each have an interpolated sample, as stored, that differs by 2.
    [Theory]
    [InlineData("11 11 11", -1)]
    [InlineData("21 11 11", -1)]
    [InlineData("22 11 11", -1)]
    [InlineData("12 11 11", -1)]
    [InlineData("41 11 11", -1)]
    [InlineData("14 11 11", -1)]
    [InlineData("31 11 11", -1)]
    [InlineData("13 11 11", -1)]
    [InlineData("22 21 12", -1)]
    [InlineData("41 21 11", -1)]
    [InlineData("22 11 11 22", 2)]
    [InlineData("11 11 11 11", 1)]
    [InlineData("22 11 11 22", 0)]
    [InlineData("12 11 11 12", 0, 16)]
    [InlineData("12 11 11", 0, 16)]
    public void EachSamplingFactorMatches(string factors, int adobe, int quantizer = 3)
    {
        var components = factors.Split(' ').Select((pair, i) => ((byte)(i + 1), pair[0] - '0', pair[1] - '0')).ToArray();
        var encoder = new TestJpegEncoder(45, 37, components);
        if (adobe >= 0)
        {
            encoder.Adobe((byte)adobe);
        }

        for (var component = 0; component < components.Length; component++)
        {
            encoder.Quantizer(component, quantizer);
        }

        var name = $"{factors}{(adobe < 0 ? "" : $" adobe {adobe}")} by {quantizer}";
        AssertMatches(name, GeneratedFiles.SaveAs(encoder.Build(), ".jpg", name: $"factors-{name.Replace(' ', '-')}"));
    }

    private void AssertMatches(string name, string path)
    {
        var file = File.ReadAllBytes(path);
        var samples = JpegDecoderTests.Decoded(file);
        var expected = Pillow.ReadRaw(path);
        Assert.Equal((expected.Width, expected.Height, expected.Mode.Length switch { 1 => 1, 3 => 3, _ => 4 }), (samples.Width, samples.Height, samples.Channels));

        var actual = JpegDecoderTests.Rows(samples);
        var differences = actual.Zip(expected.Samples, (ours, theirs) => Math.Abs(ours - theirs)).ToList();
        var (largest, mean) = (differences.Max(), differences.Average());
        output.WriteLine($"{name}: at most {largest}, {mean:0.000} on average");

        Assert.Equal(expected.Samples.Length, actual.Length);
        Assert.InRange(largest, 0, Tolerance(samples.Colours, file));
        Assert.InRange(mean, 0, 0.5);
    }

    // The inverse DCTs differ by 1, and an interpolated sample by 2, as libjpeg rounds down some of the halves that the
    // decoder rounds up. A conversion multiplies chroma's difference by up to 1.772, and adds luma's.
    private static int Tolerance(JpegColours colours, byte[] file)
    {
        var factors = Factors(file);
        var (widest, highest) = (factors.Max(factor => factor.Horizontal), factors.Max(factor => factor.Vertical));
        var interpolated = factors.Exists(factor => widest == 2 * factor.Horizontal || highest == 2 * factor.Vertical);
        return colours == JpegColours.AsStored ? (interpolated ? 2 : 1) : (interpolated ? 5 : 3);
    }

    private static List<(int Horizontal, int Vertical)> Factors(byte[] file)
    {
        var at = 2;
        while (file[at + 1] is not (0xC0 or 0xC1 or 0xC2))
        {
            at += 2 + ((file[at + 2] << 8) | file[at + 3]);
        }

        return [.. Enumerable.Range(0, file[at + 9]).Select(i => file[at + 11 + (3 * i)]).Select(factor => (factor >> 4, factor & 15))];
    }
}
