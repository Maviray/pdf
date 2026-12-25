using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// A damaged JPEG that the library reads decodes, or has one reason why not, and nothing is thrown (spec JD-01). The files
/// are also the fuzzer's seeds.
/// </summary>
public sealed class DamagedScanTests(ITestOutputHelper output)
{
    public static TheoryData<string> Kinds => [.. Files];

    /// <summary>The kinds of <see cref="FileOf"/>.</summary>
    internal static IReadOnlyList<string> Files { get; } = ["sequential with restarts", "progressive refined", "ycck", "grey progressive"];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryByteChangeDecodesOrHasAReason(string kind)
    {
        var valid = FileOf(kind);
        Assert.NotNull(JpegDecoder.Decode(JpegImage.Read(valid), out _));

        var (decoded, refused) = (0, 0);
        for (var offset = 0; offset < valid.Length; offset++)
        {
            foreach (var value in new byte[] { 0x00, 0x7F, 0x80, 0xFF })
            {
                var file = (byte[])valid.Clone();
                file[offset] = value;
                JpegImage image;
                try
                {
                    image = JpegImage.Read(file);
                }
                catch (Exception error) when (error is InvalidDataException or NotSupportedException)
                {
                    continue; // documented, and DamagedJpegTests' to check
                }

                var samples = JpegDecoder.Decode(image, out var problem);
                Assert.True((samples is null) != (problem is null), $"byte {offset} = 0x{value:X2}: {problem ?? "neither samples nor a reason"}");
                if (samples is null)
                {
                    refused++;
                    continue;
                }

                decoded++;
                _ = JpegDecoderTests.Rows(samples);
            }
        }

        output.WriteLine($"{kind}: {valid.Length} bytes, {decoded} changes decode and {refused} don't");
        Assert.True(decoded > 0 && refused > 0, "the changes didn't reach the decoder");
    }

    /// <summary>A JPEG of 24 by 16 pixels.</summary>
    internal static byte[] FileOf(string kind)
    {
        (byte, int, int)[] quartered = [(1, 2, 2), (2, 1, 1), (3, 1, 1)];
        return kind switch
        {
            "sequential with restarts" => new TestJpegEncoder(24, 16, quartered).RestartInterval(1).Build(),
            "progressive refined" => ProgressiveJpegTests.Scans(
                new TestJpegEncoder(24, 16, quartered).Frame(0xC2),
                "012:0-0/02 0:1-63/02 1:1-63/02 2:1-63/02 012:0-0/21 0:1-63/21 1:1-63/21 2:1-63/21 012:0-0/10 0:1-63/10 1:1-63/10 2:1-63/10").Build(),
            "ycck" => new TestJpegEncoder(24, 16, (1, 2, 2), (2, 1, 1), (3, 1, 1), (4, 2, 2)).Adobe(2).Build(),
            "grey progressive" => ProgressiveJpegTests.Scans(new TestJpegEncoder(24, 16, (1, 1, 1)).Frame(0xC2), "0:0-0/00 0:1-5/00 0:6-63/00").Build(),
            _ => throw new ArgumentException($"No file is '{kind}'.", nameof(kind)),
        };
    }
}
