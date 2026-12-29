using System.Reflection;
using System.Runtime.Loader;
using Maviray.Pdf.Fluent.Nodes;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// <see cref="ImageFormats"/> and the core's list of formats (P4 image formats spec, NA-01, IF-01). The tests' own process has
/// the package registered, so the core without it is a second copy, loaded for the test (P4.10 plan, ruling 3).
/// </summary>
public sealed class ImageFormatsTests
{
    private static readonly byte[] WebP = TestWebP.File(TestWebP.Chunk(
        "VP8L", new TestVp8lWriter(8, 4, [.. Stripes().Select(stripe => stripe == 0 ? 0xFF0000FF : 0x80FF0000)]).Build()));

    private static readonly byte[] LossyWebP = TestWebP.File(
        TestWebP.Extended(8, 4, TestWebP.Alpha),
        TestWebP.Chunk("ALPH", TestWebPAlpha.Data([.. Stripes().Select(stripe => (byte)(stripe == 0 ? 255 : 128))], 8)),
        TestWebP.Chunk("VP8 ", new TestVp8Writer(8, 4).Build()));

    private static readonly byte[] Gif = new TestGifBuilder(8, 4, (255, 0, 0), (0, 0, 255)).Transparent(1).Pixels(Stripes()).Build();
    private static readonly byte[] Bmp = new TestBmpBuilder(8, 4, 24).Values([.. Stripes().Select(stripe => stripe * 0xFFu)]).Build();
    private static readonly byte[] Tiff = new TestTiffBuilder().Page(8, 4, 1, 0, [.. Stripes().Select(stripe => (int)stripe)]).Build();

    public static TheoryData<string, byte[]> Signatures => new()
    {
        { "WebP", [.. "RIFF"u8, 26, 0, 0, 0, .. "WEBPVP8L"u8] },
        { "GIF", [.. "GIF87a"u8, 1, 0, 1, 0] },
        { "GIF", [.. "GIF89a"u8] },
        { "BMP", [.. "BM"u8] },
        { "TIFF", [.. "II"u8, 42, 0, 8, 0, 0, 0] },
        { "TIFF", [.. "MM"u8, 0, 42, 0, 0, 0, 8] },
        { "TIFF", [.. "II"u8, 43, 0, 8, 0, 0, 0] },
        { "TIFF", [.. "MM"u8, 0, 43, 0, 8, 0, 0] },
    };

    [Theory]
    [MemberData(nameof(Signatures))]
    public void WithoutThePackageTheErrorNamesIt(string format, byte[] file) => InACopy(copy =>
    {
        var error = Assert.IsType<NotSupportedException>(copy.Read(file));

        Assert.Equal(
            $"The image is a {format} file. The Maviray.Pdf.Images package reads it: add the package, and call ImageFormats.Register() once, when the application starts.",
            error.Message);
    });

    [Fact]
    public void WithoutThePackageTheCoreReadsWhatItDid() => InACopy(copy =>
    {
        foreach (var file in new byte[][] { [], [.. "RIFF"u8, 0, 0, 0, 0, .. "WAVE"u8], [.. "GIF88a"u8], [.. "II"u8, 41, 0], HeicStart() })
        {
            Assert.Equal("The image is neither a JPEG nor a PNG file.", Assert.IsType<NotSupportedException>(copy.Read(file)).Message);
        }

        Assert.Equal("JpegImage", copy.Read(TestImages.Bytes("grey.jpg")).GetType().Name);
        Assert.Equal("PngImage", copy.Read(new TestPngBuilder(4, 3, 2, 8).Build()).GetType().Name);
    });

    [Fact]
    public void RegisteringTwiceOrTogetherIsHarmless() => InACopy(copy =>
    {
        const int Threads = 8;
        using var barrier = new Barrier(Threads);
        var read = new string[Threads];
        var register = copy.Register();
        var threads = Enumerable.Range(0, Threads).Select(index => new Thread(() =>
        {
            barrier.SignalAndWait();
            register();
            register();
            read[index] = copy.Read(Gif).GetType().Name;
        })).ToList();

        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());

        Assert.All(read, name => Assert.Equal("GifImage", name));
        Assert.Equal("BmpImage", copy.Read(Bmp).GetType().Name);
        Assert.Equal("TiffImage", copy.Read(Tiff).GetType().Name);
        Assert.Equal("LosslessWebPImage", copy.Read(WebP).GetType().Name);
        Assert.Equal("LossyWebPImage", copy.Read(LossyWebP).GetType().Name);
    });

    // Tiff is the package's own, so there is nothing to register.
    [Fact]
    public void TiffNeedsNoRegistration() => InACopy(copy =>
    {
        Assert.Contains("ImageFormats.Register()", Assert.IsType<NotSupportedException>(copy.Read(Tiff)).Message, StringComparison.Ordinal);

        Assert.Equal("ImageNode", copy.DrawTiff(Tiff, 1).GetType().Name);
        Assert.Contains("ImageFormats.Register()", Assert.IsType<NotSupportedException>(copy.Read(Tiff)).Message, StringComparison.Ordinal);
    });

    [Fact]
    public void ImageTakesEachFormat()
    {
        var bmpPath = GeneratedFiles.SaveAs(Bmp, ".bmp");
        var gifPath = GeneratedFiles.SaveAs(Gif, ".gif");
        var tiffPath = GeneratedFiles.SaveAs(Tiff, ".tif");
        var webPPath = GeneratedFiles.SaveAs(WebP, ".webp");
        var lossyPath = GeneratedFiles.SaveAs(LossyWebP, "-lossy.webp");

        var path = GeneratedFiles.Save(Document.Create(document => document.Page(page => page.Content().Column(column =>
        {
            foreach (var fit in Enum.GetValues<ImageFit>())
            {
                column.Item().Width(100).Height(60).Image(Gif, fit);
                column.Item().Width(100).Height(60).Image(bmpPath, fit);
                column.Item().Width(100).Height(60).Image(WebP, fit);
                column.Item().Width(100).Height(60).Image(LossyWebP, fit);
                column.Item().Width(100).Height(60).Image(Tiff, fit);
            }

            column.Item().Width(100).Image(gifPath);
            column.Item().Width(100).Image(Bmp);
            column.Item().Width(100).Image(webPPath);
            column.Item().Width(100).Image(lossyPath);
            column.Item().Width(100).Image(tiffPath);
        }))).ToBytes());

        Qpdf.CheckStructure(path);
        var images = Poppler.ListImages(path);
        (string, int, int, string, int, int, string)[] gif = [("image", 8, 4, "index", 1, 8, "image"), ("smask", 8, 4, "gray", 1, 8, "image")];
        (string, int, int, string, int, int, string)[] bmp = [("image", 8, 4, "rgb", 3, 8, "image")];
        (string, int, int, string, int, int, string)[] webP = [("image", 8, 4, "rgb", 3, 8, "image"), ("smask", 8, 4, "gray", 1, 8, "image")];
        (string, int, int, string, int, int, string)[] lossy = [("image", 8, 4, "rgb", 3, 8, "jpeg"), webP[1]];
        (string, int, int, string, int, int, string)[] tiff = [("image", 8, 4, "gray", 1, 1, "image")];
        Assert.Equal(
            Enumerable.Repeat<(string, int, int, string, int, int, string)[]>([.. gif, .. bmp, .. webP, .. lossy, .. tiff], 4).SelectMany(all => all),
            images.Select(image => (image.Type, image.Width, image.Height, image.Color, image.Components, image.BitsPerComponent, image.Encoding)));
    }

    [Fact]
    public void OneFileIsWrittenOnce()
    {
        var file = TestImages.Bytes("texture-transparent.gif");
        var diagnostics = new List<Diagnostic>();
        byte[] Written(Action<SettingsBuilder> settings) => Document.Create(document =>
        {
            document.Settings(settings);
            document.Page(page => page.Content().Column(column =>
            {
                // Small enough for the scaled pixels to take less than the file's indexes, which would stay otherwise.
                column.Item().Width(10).Image(file);
                column.Item().Width(10).Image((byte[])file.Clone());
                column.Item().PageBreak();
                column.Item().Width(10).Image(file);
            }));
        }).ToBytes();

        var full = Poppler.ListImages(GeneratedFiles.SaveAs(Written(settings => settings.OnDiagnostic(diagnostics.Add)), "-full.pdf"));
        var scaled = Poppler.ListImages(GeneratedFiles.SaveAs(Written(settings => settings.DownsampleImages(72).OnDiagnostic(diagnostics.Add)), "-scaled.pdf"));

        Assert.Empty(diagnostics);
        foreach (var (images, width, height, color) in new[] { (full, 61, 47, "index"), (scaled, 10, 8, "rgb") })
        {
            Assert.Equal([1, 1, 2], images.Where(image => image.Type == "image").Select(image => image.Page));
            Assert.Single(images.Select(image => image.Object).Distinct()); // pdfimages gives a soft mask its image's number.
            Assert.All(images, image => Assert.Equal((width, height), (image.Width, image.Height)));
            Assert.All(images.Where(image => image.Type == "image"), image => Assert.Equal(color, image.Color));
        }
    }

    /// <summary>The start of a HEIC photo, a format that nothing here reads.</summary>
    internal static byte[] HeicStart() => [0, 0, 0, 24, .. "ftypheic"u8, 0, 0, 0, 0, .. "mif1heic"u8];

    private static byte[] Stripes() => [.. Enumerable.Range(0, 32).Select(i => (byte)(i / 8 % 2))];

    private static void InACopy(Action<CoreCopy> test)
    {
        var context = new AssemblyLoadContext("a copy of the core", isCollectible: true);
        try
        {
            test(new CoreCopy(context));
        }
        finally
        {
            context.Unload();
        }
    }

    // The core, loaded again, and the package on it.
    private sealed class CoreCopy
    {
        private readonly AssemblyLoadContext _context;
        private readonly MethodInfo _read;

        public CoreCopy(AssemblyLoadContext context)
        {
            _context = context;
            var core = context.LoadFromAssemblyPath(typeof(RasterImage).Assembly.Location);
            Assert.NotSame(typeof(RasterImage).Assembly, core);
            _read = core.GetType(typeof(RasterImage).FullName!, throwOnError: true)!.GetMethod(nameof(RasterImage.Read))!;
        }

        /// <summary>The image that the copy reads, or the exception it throws.</summary>
        public object Read(byte[] file)
        {
            try
            {
                return _read.Invoke(null, [file])!;
            }
            catch (TargetInvocationException error)
            {
                return error.InnerException!;
            }
        }

        /// <summary>The package's <see cref="ImageFormats.Register"/>, for the copy.</summary>
        public Action Register() => Package(typeof(ImageFormats)).GetMethod(nameof(ImageFormats.Register))!.CreateDelegate<Action>();

        /// <summary>The node that a page of a TIFF puts into an empty container of the copy.</summary>
        public object DrawTiff(byte[] file, int page)
        {
            var slot = Activator.CreateInstance(_read.DeclaringType!.Assembly.GetType(typeof(ContainerSlot).FullName!, throwOnError: true)!)!;
            var draw = Package(typeof(TiffFile)).GetMethods()
                .Single(method => method.Name == nameof(TiffFile.Tiff) && method.GetParameters()[1].ParameterType == typeof(byte[]));
            _ = draw.Invoke(null, [slot, file, page, draw.GetParameters()[3].DefaultValue]);
            return slot.GetType().GetProperty(nameof(ContainerSlot.Child))!.GetValue(slot)!;
        }

        private Type Package(Type type) =>
            _context.LoadFromAssemblyPath(typeof(ImageFormats).Assembly.Location).GetType(type.FullName!, throwOnError: true)!;
    }
}
