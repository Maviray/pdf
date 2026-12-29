using Maviray.Pdf.Fuzz;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// What the damage tests of the images package do with each file they change (P4.10 plan, Task 5): reading it works, or
/// throws <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>, and a file that reads is written as it
/// is and scaled down, up to the fuzzing's sizes, and a lossy WebP or a TIFF's decoded JPEGs both ways again with exact pixels.
/// qpdf parses every 50th. Anything else is an escape, which it keeps.
/// </summary>
internal sealed class DamageCheck(string name)
{
    private readonly List<string> _escapes = [];
    private int _read;

    /// <summary>Checks <paramref name="file"/>, which <paramref name="change"/> made, and tells whether it reads.</summary>
    public bool Reads(byte[] file, string change)
    {
        RasterImage image;
        try
        {
            image = RasterImage.Read(file);
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            return false; // documented
        }
#pragma warning disable CA1031 // every other exception is the finding these tests report
        catch (Exception error)
        {
            _escapes.Add($"{change}, reading: {error.GetType().Name}: {error.Message}");
            return false;
        }

        try
        {
            var checkStructure = _read++ % 50 == 0;
            var pixels = (long)image.PixelWidth * image.PixelHeight;
            foreach (var exact in FuzzTargets.ExactPixelsFor(image))
            {
                var kind = exact ? "x" : "";
                if (pixels <= FuzzTargets.MostPixels)
                {
                    Parse(FuzzTargets.WriteAsItIs(file, exact), kind);
                }

                if (pixels <= FuzzTargets.MostScaledPixels)
                {
                    var (document, diagnostics) = FuzzTargets.WriteDownsampled(file, image, exact);
                    FuzzTargets.CheckDownsampled(image, diagnostics, FuzzTargets.ProblemOf(image));
                    Parse(document, kind + "s");
                }
            }

            void Parse(byte[] document, string suffix)
            {
                _ = PdfFileStructure.Parse(document);
                if (checkStructure)
                {
                    // A short name, because qpdf on Windows can't open a path of more than 260 characters.
                    Qpdf.CheckStructure(GeneratedFiles.SaveAs(document, $"-{change.Replace(' ', '-')}{suffix}.pdf", name: name));
                }
            }
        }
        catch (Exception error)
        {
            _escapes.Add($"{change}, writing: {error.GetType().Name}: {error.Message}");
        }
#pragma warning restore CA1031

        return true;
    }

    /// <summary>
    /// Checks <paramref name="valid"/> cut to each length. The formats are read from the start, so a file that reads still
    /// does with more of it.
    /// </summary>
    /// <param name="valid">A file, or the part of one that is cut.</param>
    /// <param name="file">Makes a file of the part, or is null for a whole file.</param>
    public void EveryTruncation(byte[] valid, Func<byte[], byte[]>? file = null)
    {
        ArgumentNullException.ThrowIfNull(valid);
        file ??= part => part;
        var read = Enumerable.Range(0, valid.Length + 1).Select(length => Reads(file(valid[..length]), $"cut {length}")).ToList();

        NothingEscaped();
        Assert.False(read[0]);
        Assert.True(read[^1], "The whole file doesn't read.");
        Assert.All(read.SkipWhile(reads => !reads), Assert.True);
    }

    /// <summary>Checks <paramref name="valid"/> with each byte set to 0x00, 0x7F, 0x80 and 0xFF.</summary>
    public void EveryByteChange(byte[] valid)
    {
        ArgumentNullException.ThrowIfNull(valid);
        for (var offset = 0; offset < valid.Length; offset++)
        {
            foreach (var value in new byte[] { 0x00, 0x7F, 0x80, 0xFF })
            {
                var file = (byte[])valid.Clone();
                file[offset] = value;
                Reads(file, $"{offset} {value:X2}");
            }
        }

        NothingEscaped();
        Assert.True(_read > 0, "No changed file reads.");
    }

    private void NothingEscaped() =>
        Assert.True(_escapes.Count == 0, $"{_escapes.Count} changes escaped. The first: {string.Join(" | ", _escapes.Take(5))}");
}
