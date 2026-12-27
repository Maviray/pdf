using System.Globalization;
using Maviray.Pdf.Fuzz;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// A damaged JPEG that the library reads is written in a document that scales images down (P4 image downsampling spec,
/// IM-09 and DS-07): scaled where it decodes, and as it is, with the decoder's reason, where it doesn't.
/// </summary>
public sealed class DamagedDownsamplingTests(ITestOutputHelper output)
{
    /// <summary>The kinds whose scans decode, and those of <see cref="DamagedJpegTests"/>, whose scans are made up.</summary>
    public static TheoryData<string, bool> Files()
    {
        var data = new TheoryData<string, bool>();
        foreach (var kind in DamagedScanTests.Files)
        {
            data.Add(kind, true);
        }

        foreach (var row in DamagedJpegTests.Files)
        {
            data.Add(row.Data, false);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryByteChangeIsScaledOrKept(string kind, bool decodes)
    {
        var valid = decodes ? DamagedScanTests.FileOf(kind) : DamagedJpegTests.FileOf(kind);
        var failures = new List<string>();
        var (scaled, kept) = (0, 0);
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

#pragma warning disable CA1031 // every exception is a failure this test reports, with the change that led to it
                try
                {
                    _ = JpegDecoder.Decode(image, out var problem);
                    var (bytes, diagnostics) = FuzzTargets.WriteDownsampled(file, image);

                    Assert.Equal(
                        problem is null ? [] : [Message(image, problem)],
                        diagnostics.Where(diagnostic => diagnostic.Kind == DiagnosticKind.ImageNotDownsampled).Select(diagnostic => diagnostic.Message));
                    var structure = PdfFileStructure.Parse(bytes);
                    Assert.All(
                        Enumerable.Range(1, structure.Offsets.Count - 1),
                        number => Assert.StartsWith($"{number} 0 obj\n", structure.ObjectText(number), StringComparison.Ordinal));

                    // qpdf parses every 200th file whole, without decoding its images.
                    if ((scaled + kept) % 200 == 0)
                    {
                        Qpdf.CheckStructure(GeneratedFiles.SaveAs(bytes, $"-{kind.Replace(' ', '-')}-{offset}-{value:X2}.pdf"));
                    }

                    (scaled, kept) = problem is null ? (scaled + 1, kept) : (scaled, kept + 1);
                }
                catch (Exception error)
                {
                    failures.Add($"byte {offset} = 0x{value:X2}: {error.GetType().Name}: {error.Message}");
                }
#pragma warning restore CA1031
            }
        }

        output.WriteLine($"{kind}: {valid.Length} bytes, {scaled} changes decode and {kept} don't");
        Assert.True(failures.Count == 0, $"{failures.Count} changes failed. The first: {string.Join(" | ", failures.Take(3))}");
        Assert.True(kept > 0 && (scaled > 0 || !decodes), "the changes didn't reach the decoder");
    }

    private static string Message(JpegImage image, string problem) => string.Create(
        CultureInfo.InvariantCulture,
        $"The JPEG of {image.PixelWidth} \u00D7 {image.PixelHeight} pixels is written as it is, not downsampled: {problem}.");
}
