using System.Collections.Concurrent;
using Maviray.Pdf.Fonts;

namespace Maviray.Pdf.Tests.Fonts;

/// <summary>
/// The committed Noto Sans files (spec F-12). They live where the <c>Maviray.Pdf.Fonts.Default</c> package will be
/// built from, and are found at run time by searching upward from the test output, so no build step copies them. DejaVu
/// Sans, the font the fallback tests fall back to (P2.20 plan, ruling 10), lives in the test project and is found the
/// same way.
/// </summary>
internal static class TestFonts
{
    private const string Folder = "src/Maviray.Pdf.Fonts.Default/Fonts";
    private const string DejaVuFolder = "tests/Maviray.Pdf.Tests/Fonts/DejaVu";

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

    /// <summary>The path of a file in the DejaVu folder, such as <c>LICENSE</c>.</summary>
    public static string DejaVuFilePath(string fileName) => Find(Path.Combine(DejaVuFolder, fileName));

    /// <summary>The path of a file in the fonts folder, such as <c>OFL.txt</c>.</summary>
    public static string FilePath(string fileName) => Find(Path.Combine(Folder, fileName));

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
