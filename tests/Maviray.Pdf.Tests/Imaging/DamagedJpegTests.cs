using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// JPEG files are untrusted input (spec IM-09): whatever the bytes, reading either works or throws
/// <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>, and a file that reads is drawn into a
/// document that writes. These tests damage three small built files in every way one truncation or one changed byte
/// can, which is cheap and deterministic; coverage-guided fuzzing follows in P2.13.
/// </summary>
public sealed class DamagedJpegTests
{
    // The size of each of the two ICC_PROFILE chunks of "rgb with profile".
    private const int ProfileChunk = 82;

    public static TheoryData<string> Files => new() { "grey baseline", "rgb extended", "cmyk progressive", "rgb with profile" };

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryTruncationThrowsInvalidData(string kind)
    {
        var valid = FileOf(kind);
        _ = RasterImage.Read(valid);

        for (var length = 0; length < valid.Length; length++)
        {
            var file = valid[..length];

            // Without its three signature bytes, a file isn't known as a JPEG at all.
            if (length < 3)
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
                var file = (byte[])valid.Clone();
                file[offset] = value;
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
                    var bytes = Written(file);

                    // qpdf parses every 50th written file whole, as IM-09 asks, without decoding its made-up scan.
                    if (written++ % 50 == 0)
                    {
                        Qpdf.CheckStructure(GeneratedFiles.SaveAs(bytes, $"-{kind.Replace(' ', '-')}-{offset}-{value:X2}.pdf"));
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

    // A colour profile is never the reason a file is refused (spec IC-02): a change inside its chunks changes only whether
    // it is used, and one that isn't used has a reason.
    [Fact]
    public void EveryChangeInsideTheProfileChangesOnlyItsUse()
    {
        var valid = FileOf("rgb with profile");
        var data = JpegImage.Read(valid).Data.ToArray();

        // Two APP2 segments right after SOI, each its marker, its length and a payload of 14 + 82 bytes.
        var payloads = Enumerable.Range(6, 14 + ProfileChunk).Concat(Enumerable.Range(6 + 18 + ProfileChunk, 14 + ProfileChunk));
        foreach (var offset in payloads)
        {
            foreach (var value in new byte[] { 0x00, 0x7F, 0x80, 0xFF })
            {
                var file = (byte[])valid.Clone();
                file[offset] = value;

                var image = JpegImage.Read(file);

                Assert.Equal(data, image.Data.ToArray());
                Assert.True(image.Profile is not null || image.IgnoredProfileReason is not null, $"byte {offset} = 0x{value:X2}: no profile and no reason");
                _ = Written(file);
            }
        }
    }

    /// <summary>
    /// Draws the file in a one-page document, in a box its <see cref="ImageFit.Contain"/> fit always fits, checks that each
    /// object is where the cross-reference table says, and returns the document.
    /// </summary>
    private static byte[] Written(byte[] file)
    {
        var bytes = Document.Create(document => document.Page(page => page.Content().Width(100).Height(100).Image(file, ImageFit.Contain))).ToBytes();
        var structure = PdfFileStructure.Parse(bytes);
        for (var number = 1; number < structure.Offsets.Count; number++)
        {
            if (!structure.ObjectText(number).StartsWith($"{number} 0 obj\n", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"object {number} isn't where the cross-reference table says");
            }
        }

        return bytes;
    }

    internal static byte[] FileOf(string kind) => kind switch
    {
        "grey baseline" => new TestJpegBuilder()
            .Jfif(1, 72, 72)
            .Exif(6, (300, 1), (300, 1), 2)
            .Tables()
            .Frame(16, 8, 1)
            .Scan(1, 2, 3, 4)
            .End()
            .Build(),
        "rgb extended" => new TestJpegBuilder()
            .Adobe(1)
            .App(2, 1, 2, 3, 4)
            .App(13, 5, 6, 7)
            .Tables()
            .Frame(16, 8, 3, marker: 0xC1)
            .Scan(0x11, 0xFF, 0xD0, 0x22, 0xFF, 0x00, 0x33)
            .End()
            .Build(),
        "rgb with profile" => ProfiledFile(new TestProfileBuilder("RGB ").Build()),
        _ => new TestJpegBuilder()
            .Exif(3, bigEndian: true)
            .Tables()
            .Frame(16, 8, 4, marker: 0xC2)
            .Scan(1, 2)
            .Comment("between")
            .Scan(3, 4)
            .End()
            .Build(),
    };

    /// <summary>
    /// The kind "rgb with profile" with <paramref name="profile"/>: a 16 x 8 RGB JPEG whose profile is in
    /// <c>ICC_PROFILE</c> chunks of 82 bytes, right after <c>SOI</c>.
    /// </summary>
    internal static byte[] ProfiledFile(byte[] profile) => ProfiledImages.Jpeg(
        new TestJpegBuilder().Jfif(1, 72, 72).Tables().Frame(16, 8, 3).Scan(5, 6, 7, 8).End().Build(),
        profile,
        ProfileChunk);
}
