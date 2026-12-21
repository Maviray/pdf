using System.Buffers.Binary;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// PNG files are untrusted input (spec IM-09): whatever the bytes, reading either works or throws
/// <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>, and a file that reads is drawn into a
/// document that writes. Every truncation and every changed byte of three small built files, with each chunk's CRC put
/// right after the change, so the change reaches the data.
/// </summary>
public sealed class DamagedPngTests
{
    internal static readonly string[] Kinds = ["palette with tRNS", "rgb with alpha, interlaced", "grey with pHYs", "grey with profile"];

    public static TheoryData<string> Files => new(Kinds);

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryTruncationThrowsTheDocumentedExceptions(string kind)
    {
        var valid = FileOf(kind);
        _ = RasterImage.Read(valid);

        for (var length = 0; length < valid.Length; length++)
        {
            var file = valid[..length];

            // Without its eight signature bytes, a file isn't known as a PNG at all.
            if (length < 8)
            {
                Assert.Throws<NotSupportedException>(() => RasterImage.Read(file));
            }
            else
            {
                Assert.Throws<InvalidDataException>(() => RasterImage.Read(file));
            }
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryByteChangeReadsOrThrowsTheDocumentedExceptions(string kind)
    {
        var valid = FileOf(kind);
        var escapes = new List<string>();
        var written = 0;
        for (var offset = 0; offset < valid.Length; offset++)
        {
            foreach (var value in new byte[] { 0x00, 0x7F, 0x80, 0xFF })
            {
                var changed = (byte[])valid.Clone();
                changed[offset] = value;
                var file = TestPngBuilder.WithRightCrcs(changed);
                try
                {
                    _ = RasterImage.Read(file);
                }
                catch (Exception error) when (error is InvalidDataException or NotSupportedException)
                {
                    continue; // documented
                }
#pragma warning disable CA1031 // every other exception is the finding this test reports
                catch (Exception error)
                {
                    escapes.Add($"byte {offset} = 0x{value:X2}, reading: {error.GetType().Name}: {error.Message}");
                    continue;
                }

                try
                {
                    var bytes = Document.Create(document => document.Page(page => page.Content().Width(100).Height(100).Image(file, ImageFit.Contain))).ToBytes();
                    _ = PdfFileStructure.Parse(bytes);

                    // qpdf parses every 50th written file whole, without decoding its image data.
                    if (written++ % 50 == 0)
                    {
                        // A short name, because qpdf on Windows can't open a path of more than 260 characters.
                        var number = Array.IndexOf(Kinds, kind);
                        Qpdf.CheckStructure(GeneratedFiles.SaveAs(bytes, $"-{number}-{offset}-{value:X2}.pdf", name: "Png"));
                    }
                }
                catch (Exception error)
                {
                    escapes.Add($"byte {offset} = 0x{value:X2}, writing: {error.GetType().Name}: {error.Message}");
                }
#pragma warning restore CA1031
            }
        }

        Assert.True(escapes.Count == 0, $"{escapes.Count} changes escaped. The first: {string.Join(" | ", escapes.Take(5))}");
    }

    // A colour profile is never the reason a file is refused (spec IC-02): a change inside its iCCP chunk, with the CRC put
    // right, changes only whether it is used, and one that isn't used has a reason.
    [Fact]
    public void EveryChangeInsideTheProfileChangesOnlyItsUse()
    {
        var valid = FileOf("grey with profile");
        var imageData = PngImage.Read(valid).ImageData.ToArray();

        // The iCCP chunk comes right after IHDR, at byte 33, and its data after its length and type.
        var length = BinaryPrimitives.ReadInt32BigEndian(valid.AsSpan(33));
        for (var offset = 41; offset < 41 + length; offset++)
        {
            foreach (var value in new byte[] { 0x00, 0x7F, 0x80, 0xFF })
            {
                var changed = (byte[])valid.Clone();
                changed[offset] = value;
                var file = TestPngBuilder.WithRightCrcs(changed);

                var image = PngImage.Read(file);

                Assert.Equal(imageData, image.ImageData.ToArray());
                Assert.True(image.Profile is not null || image.IgnoredProfileReason is not null, $"byte {offset} = 0x{value:X2}: no profile and no reason");
                _ = PdfFileStructure.Parse(Document.Create(document => document.Page(page => page.Content().Width(100).Height(100).Image(file, ImageFit.Contain))).ToBytes());
            }
        }
    }

    /// <summary>The kind "grey with profile" with <paramref name="profile"/>: "grey with pHYs" with an iCCP chunk after IHDR.</summary>
    internal static byte[] ProfiledFile(byte[] profile) => ProfiledImages.Png(FileOf("grey with pHYs"), profile);

    internal static byte[] FileOf(string kind)
    {
        var random = new Random(84);
        ushort[] Samples(int count, int top) => [.. Enumerable.Range(0, count).Select(_ => (ushort)random.Next(top))];
        return kind switch
        {
            "grey with profile" => ProfiledFile(new TestProfileBuilder("GRAY").Build()),
            "palette with tRNS" => new TestPngBuilder(6, 3, 3, 2)
                .Palette((255, 0, 0), (0, 255, 0), (0, 0, 255), (255, 255, 0))
                .Transparency(0, 128)
                .Pixels(Samples(18, 4))
                .Build(),
            "rgb with alpha, interlaced" => new TestPngBuilder(5, 4, 6, 16, interlaced: true)
                .Pixels(Samples(5 * 4 * 4, 65_536))
                .Filters(0, 1, 2, 3, 4)
                .Build(),
            _ => new TestPngBuilder(7, 2, 0, 8)
                .Physical(2835, 2835, 1)
                .Pixels(Samples(14, 256))
                .Build(),
        };
    }
}
