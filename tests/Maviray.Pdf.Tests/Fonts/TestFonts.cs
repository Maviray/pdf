using System.Collections.Concurrent;
using Maviray.Pdf.Fonts;

namespace Maviray.Pdf.Tests.Fonts;

/// <summary>
/// The committed Noto Sans files (spec F-12). They live where the <c>Maviray.Pdf.Fonts.Default</c> package will be
/// built from, and are found at run time by searching upward from the test output, so no build step copies them. DejaVu
/// Sans, the font the fallback tests fall back to (P2.20 plan, ruling 10), lives in the test project and is found the
/// same way, as do the CFF fonts, Noto Serif and a cut of Noto Sans CJK SC (P3.24 plan, ruling 1).
/// </summary>
internal static class TestFonts
{
    private const string Folder = "src/Maviray.Pdf.Fonts.Default/Fonts";
    private const string DejaVuFolder = "tests/Maviray.Pdf.Tests/Fonts/DejaVu";
    private const string NotoSerifFolder = "tests/Maviray.Pdf.Tests/Fonts/NotoSerif";
    private const string NotoSansCjkFolder = "tests/Maviray.Pdf.Tests/Fonts/NotoSansCJK";

    public static TheoryData<string> Styles => new() { "Regular", "Bold", "Italic", "BoldItalic" };

    private static readonly ConcurrentDictionary<string, TrueTypeFont> Loaded = new(StringComparer.Ordinal);

    /// <summary>Noto Sans in one style, loaded once and shared: a loaded font is immutable.</summary>
    public static TrueTypeFont NotoSans(string style) =>
        Loaded.GetOrAdd(style, s => TrueTypeFont.Load(File.ReadAllBytes(NotoSansPath(s))));

    /// <summary>The path of <c>NotoSans-&lt;style&gt;.ttf</c>.</summary>
    public static string NotoSansPath(string style) => FilePath($"NotoSans-{style}.ttf");

    /// <summary>DejaVu Sans 2.37 in one style, <c>Regular</c> or <c>Bold</c>, loaded once and shared.</summary>
    public static TrueTypeFont DejaVuSans(string style) =>
        Loaded.GetOrAdd("DejaVu " + style, _ => TrueTypeFont.Load(File.ReadAllBytes(DejaVuSansPath(style))));

    /// <summary>The path of <c>DejaVuSans.ttf</c> or <c>DejaVuSans-Bold.ttf</c>.</summary>
    public static string DejaVuSansPath(string style) => DejaVuFilePath(style == "Regular" ? "DejaVuSans.ttf" : $"DejaVuSans-{style}.ttf");

    /// <summary>The path of <c>DejaVuSans.ttc</c>, a collection of DejaVu Sans and DejaVu Sans Bold, which
    /// <c>make_test_fonts.py --collections</c> makes (P3.26 plan, ruling 1).</summary>
    public static string DejaVuSansCollectionPath() => DejaVuFilePath("DejaVuSans.ttc");

    /// <summary>The path of a file in the DejaVu folder, such as <c>LICENSE</c>.</summary>
    public static string DejaVuFilePath(string fileName) => Find(Path.Combine(DejaVuFolder, fileName));

    /// <summary>The path of a file in the fonts folder, such as <c>OFL.txt</c>.</summary>
    public static string FilePath(string fileName) => Find(Path.Combine(Folder, fileName));

    /// <summary>Noto Serif 2.015 with CFF outlines, <c>Regular</c> or <c>Bold</c>, loaded once and shared (P3.24 plan,
    /// ruling 1).</summary>
    public static TrueTypeFont NotoSerif(string style) =>
        Loaded.GetOrAdd("Noto Serif " + style, _ => TrueTypeFont.Load(File.ReadAllBytes(NotoSerifPath(style))));

    /// <summary>The path of <c>NotoSerif-&lt;style&gt;.otf</c>.</summary>
    public static string NotoSerifPath(string style) => NotoSerifFilePath($"NotoSerif-{style}.otf");

    /// <summary>The path of <c>NotoSerif.otc</c>, a collection of Noto Serif Regular and Bold, which
    /// <c>make_test_fonts.py --collections</c> makes (P3.26 plan, ruling 1).</summary>
    public static string NotoSerifCollectionPath() => NotoSerifFilePath("NotoSerif.otc");

    /// <summary>The path of a file in the Noto Serif folder, such as <c>OFL.txt</c>.</summary>
    public static string NotoSerifFilePath(string fileName) => Find(Path.Combine(NotoSerifFolder, fileName));

    /// <summary>The cut of Noto Sans CJK SC Regular that <c>make_test_fonts.py</c> makes, loaded once and shared: a
    /// CID-keyed CFF font of 708 glyphs (P3.24 plan, rulings 1 and 17).</summary>
    public static TrueTypeFont NotoSansCjkCut() =>
        Loaded.GetOrAdd("Noto Sans CJK cut", _ => TrueTypeFont.Load(File.ReadAllBytes(NotoSansCjkCutPath())));

    /// <summary>The path of <c>NotoSansCJKsc-Regular-cut.otf</c>.</summary>
    public static string NotoSansCjkCutPath() => NotoSansCjkFilePath("NotoSansCJKsc-Regular-cut.otf");

    /// <summary>The path of a file in the Noto Sans CJK folder, such as <c>LICENSE</c>.</summary>
    public static string NotoSansCjkFilePath(string fileName) => Find(Path.Combine(NotoSansCjkFolder, fileName));

    private static string Find(string relative)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException(
            $"'{relative}' isn't in any parent of {AppContext.BaseDirectory}.", relative);
    }
}
