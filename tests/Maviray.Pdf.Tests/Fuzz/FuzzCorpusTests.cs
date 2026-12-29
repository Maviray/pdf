using Maviray.Pdf.Fuzz;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Fuzz;

/// <summary>
/// The fuzz corpus replays against the fuzzer's contract in every build, so a fixed finding stays fixed (spec IM-09).
/// The seeds are the damage tests' files, a few real images and the test fonts; run with
/// <c>MAVIRAY_PDF_WRITE_FUZZ_SEEDS=true</c> to write them (P2.13 plan, ruling 6).
/// </summary>
public sealed class FuzzCorpusTests
{
    private const string WriteVariable = "MAVIRAY_PDF_WRITE_FUZZ_SEEDS";

    // The driver refuses an input of more than 1 MiB.
    private const int DriverLimit = 1 << 20;

    public static TheoryData<string, string> CorpusFiles()
    {
        var data = new TheoryData<string, string>();
        foreach (var target in FuzzTargets.Names)
        {
            foreach (var file in FuzzCorpus.Files(target))
            {
                data.Add(target, Path.GetFileName(file));
            }
        }

        return data;
    }

    [Fact]
    public void TheSeedsAreTheBuildersFiles()
    {
        var write = string.Equals(Environment.GetEnvironmentVariable(WriteVariable), "true", StringComparison.OrdinalIgnoreCase);
        foreach (var (target, name, bytes) in Seeds())
        {
            var path = Path.Combine(FuzzCorpus.Folder(target), name);
            if (write)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, bytes);
            }

            Assert.True(File.Exists(path), $"{target}/{name} is missing. Run the tests with {WriteVariable}=true to write the seeds.");
            Assert.True(bytes.AsSpan().SequenceEqual(File.ReadAllBytes(path)), $"{target}/{name} isn't its builder's file.");
        }
    }

    [Theory]
    [MemberData(nameof(CorpusFiles))]
    public void EveryFileKeepsTheContract(string target, string file) =>
        FuzzTargets.Run(target, File.ReadAllBytes(Path.Combine(FuzzCorpus.Folder(target), file)));

    [Fact]
    public void EveryFileFitsTheDriver()
    {
        var files = FuzzTargets.Names.SelectMany(FuzzCorpus.Files).ToList();

        Assert.NotEmpty(files);
        Assert.All(files, file => Assert.True(new FileInfo(file).Length <= DriverLimit, $"{file} is larger than 1 MiB."));
    }

    private static IEnumerable<(string Target, string Name, byte[] Bytes)> Seeds()
    {
        static string Slug(string kind) => "seed-" + kind.Replace(", ", "-", StringComparison.Ordinal).Replace(' ', '-');

        foreach (var kind in new[] { "grey baseline", "rgb extended", "cmyk progressive", "rgb with profile" })
        {
            yield return ("jpeg", Slug(kind), DamagedJpegTests.FileOf(kind));
        }

        foreach (var name in new[] { "grey.jpg", "progressive.jpg", "cmyk-adobe.jpg" })
        {
            yield return ("jpeg", "seed-" + name, TestImages.Bytes(name));
        }

        // A real CMYK JPEG with a press profile in chunks of 4,096 bytes (P4.2 plan, Task 6).
        yield return ("jpeg", "seed-cmyk-with-press-profile.jpg", ProfiledImages.Jpeg(TestImages.Bytes("cmyk-adobe.jpg"), TestProfiles.Cmyk, chunkSize: 4_096));

        // An RGB and a grey JPEG whose profiles have no A2B0, and draw their colours with the matrix and curves, or the
        // grey curve: the fuzzer reaches the rest of IC-06 in profiles it changes byte by byte (#231 review, minor 1).
        var matrix = new TestProfileBuilder("RGB ")
            .Tags(("rXYZ", "XYZ "), ("gXYZ", "XYZ "), ("bXYZ", "XYZ "), ("rTRC", "curv"), ("gTRC", "curv"), ("bTRC", "para"))
            .Build();
        yield return ("jpeg", "seed-rgb-with-matrix-profile", DamagedJpegTests.ProfiledFile(matrix));
        yield return ("jpeg", "seed-grey-with-curve-profile", ProfiledImages.Jpeg(DamagedJpegTests.FileOf("grey baseline"), new TestProfileBuilder("GRAY").Tags(("kTRC", "curv")).Build()));

        // Scans of every kind, small enough for the fuzzer to change each byte, and a real one's (P4.6 plan, Task 6).
        foreach (var kind in DamagedScanTests.Files)
        {
            yield return ("jpeg", Slug("scans " + kind), DamagedScanTests.FileOf(kind));
        }

        yield return ("jpeg", "seed-texture-420.jpg", TestImages.Bytes("texture-420.jpg"));

        foreach (var kind in DamagedPngTests.Kinds)
        {
            yield return ("png", Slug(kind), DamagedPngTests.FileOf(kind));
        }

        // A palette PNG with Display P3, whose profile is the base of its indexed colours.
        yield return ("png", "seed-palette-with-display-p3", ProfiledImages.Png(new TestPngBuilder(4, 4, 3, 8).Palette((0, 0, 0), (255, 255, 255)).Build(), TestProfiles.DisplayP3V4));

        // A zlib header that asks for a preset dictionary, which escaped as zlib's own exception before (P2.12 review).
        yield return ("png", "seed-preset-dictionary", new TestPngBuilder(4, 3, 0, 8).ImageData([0x78, 0xBB, 0, 0, 0, 1, 1, 2, 3]).Build());

        // The damage tests' files of the images package, and a real one of each format (P4.10 plan, Task 5; P4.11 plan,
        // Task 4; P4.13 plan, Task 6), and of a TIFF one of fax data too (P4.14 plan, Task 5).
        foreach (var kind in DamagedWebPTests.Kinds)
        {
            yield return ("webp", Slug(kind), DamagedWebPTests.FileOf(kind));
        }

        yield return ("webp", "seed-texture-lossless-palette.webp", TestImages.Bytes("texture-lossless-palette.webp"));

        foreach (var kind in DamagedGifTests.Kinds)
        {
            yield return ("gif", Slug(kind), DamagedGifTests.FileOf(kind));
        }

        yield return ("gif", "seed-texture-transparent.gif", TestImages.Bytes("texture-transparent.gif"));

        foreach (var kind in DamagedBmpTests.Kinds)
        {
            yield return ("bmp", Slug(kind), DamagedBmpTests.FileOf(kind));
        }

        yield return ("bmp", "seed-texture-palette.bmp", TestImages.Bytes("texture-palette.bmp"));

        foreach (var kind in DamagedTiffTests.Kinds)
        {
            yield return ("tiff", Slug(kind), DamagedTiffTests.FileOf(kind));
        }

        yield return ("tiff", "seed-texture-packbits.tif", TestImages.Bytes("texture-packbits.tif"));
        yield return ("tiff", "seed-texture-group4.tif", TestImages.Bytes("texture-group4.tif"));

        foreach (var kind in new[] { "format 4", "format 12", "layout", "legacy kern", "cff name-keyed", "cff cid-keyed" })
        {
            yield return ("font", Slug(kind), DamagedFontTests.FontOf(kind));
        }

        // The test fonts, real fonts with every table a font from a user has (IM-09).
        foreach (var style in new[] { "Regular", "Bold", "Italic", "BoldItalic" })
        {
            yield return ("font", $"seed-noto-sans-{style.ToLowerInvariant()}.ttf", File.ReadAllBytes(TestFonts.NotoSansPath(style)));
        }

        // DejaVu Sans, for its legacy kern table, which no Noto Sans face has (P3.2 plan, ruling 16).
        yield return ("font", "seed-dejavu-sans.ttf", File.ReadAllBytes(TestFonts.DejaVuSansPath("Regular")));

        // Two real CFF fonts, one name-keyed and one CID-keyed (P3.24 plan, ruling 19).
        yield return ("font", "seed-noto-serif-regular.otf", File.ReadAllBytes(TestFonts.NotoSerifPath("Regular")));
        yield return ("font", "seed-noto-sans-cjk-sc-cut.otf", File.ReadAllBytes(TestFonts.NotoSansCjkCutPath()));

        // Two collections: a TrueType face and a CFF face of the damage tests, and Noto Serif's. DejaVuSans.ttc is larger
        // than the driver's 1 MiB (P3.26 plan, ruling 11).
        yield return ("font", "seed-collection", DamagedCollectionTests.Collection);
        yield return ("font", "seed-noto-serif.otc", File.ReadAllBytes(TestFonts.NotoSerifCollectionPath()));
    }
}
