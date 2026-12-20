using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Runs fontTools, through <c>fonttools_check.py</c>, as an independent check of fonts (spec F-13). Python counts as
/// installed only when <c>import fontTools</c> succeeds, so Windows' Microsoft Store placeholder for Python doesn't.
/// A missing fontTools skips the check, or fails it when <c>MAVIRAY_PDF_REQUIRE_VALIDATORS</c> is <c>true</c>.
/// </summary>
internal static class FontTools
{
    private const string Missing =
        "fontTools is not installed. Install it with 'pip install fonttools' or the python3-fonttools package to run this check.";

    private static readonly Lazy<string?> Interpreter = new(FindPython);

    /// <summary>The Python that can import fontTools, or skips or fails the test.</summary>
    public static string Python()
    {
        if (Interpreter.Value is { } path)
        {
            return path;
        }

        ExternalTool.Unavailable(Missing);
        throw new UnreachableException();
    }

    /// <summary>What fontTools reads from <paramref name="fontPath"/>. The test fails if fontTools can't read it.</summary>
    public static FontDump Dump(string fontPath) => FontDump.Parse(Run("dump", fontPath).StandardOutput);

    /// <summary>
    /// What fontTools reads of the layout tables of <paramref name="fontPath"/>, with the P3.2 plan's rules applied. The
    /// test fails if fontTools can't read them.
    /// </summary>
    public static LayoutDump Layout(string fontPath) => LayoutDump.Parse(Run("layout", fontPath).StandardOutput);

    /// <summary>
    /// Compares every glyph of the subset at <paramref name="subsetPath"/> with its original glyph in
    /// <paramref name="originalPath"/>, or in its face <paramref name="faceIndex"/> for a collection: outline, components,
    /// instructions and metrics. The test fails on any difference, or if fontTools can't read the subset with checksum
    /// errors raised.
    /// </summary>
    /// <returns>The number of glyphs fontTools compared.</returns>
    public static int CheckSubset(string originalPath, string subsetPath, IReadOnlyList<ushort> originalGlyphIds, int faceIndex = 0)
    {
        var directory = Directory.CreateTempSubdirectory("maviray-subset-");
        try
        {
            var ids = Path.Combine(directory.FullName, "glyphs.txt");
            WriteIds(ids, originalGlyphIds);
            using var result = JsonDocument.Parse(Run("subset", Face(originalPath, faceIndex), subsetPath, ids).StandardOutput);
            return result.RootElement.GetProperty("glyphs").GetInt32();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// The source glyph of each text, as fontTools finds it in face <paramref name="faceIndex"/> of the font at
    /// <paramref name="fontPath"/> (P3.28 plan, ruling 3): a code point's glyph in the best <c>cmap</c>, or the glyph of
    /// the <c>liga</c> rule that joins a longer text's <c>cmap</c> glyphs. The test fails on a text with neither.
    /// </summary>
    public static IReadOnlyList<ushort> SourceGlyphs(string fontPath, int faceIndex, IReadOnlyList<string> texts)
    {
        if (texts.Any(text => text.Length == 0 || text.Contains('\n', StringComparison.Ordinal)))
        {
            Assert.Fail("A text is empty or holds a line feed, so it can't be written one to a line.");
        }

        var directory = Directory.CreateTempSubdirectory("maviray-glyphs-");
        try
        {
            var file = Path.Combine(directory.FullName, "texts.txt");
            File.WriteAllText(file, string.Concat(texts.Select(text => text + "\n")), new UTF8Encoding(false));
            using var result = JsonDocument.Parse(Run("glyphs", Face(fontPath, faceIndex), file).StandardOutput);
            return [.. result.RootElement.EnumerateArray().Select(glyph => glyph.GetUInt16())];
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// <paramref name="glyphs"/>, the source glyphs of a TrueType subset's first glyphs, extended to every glyph of the
    /// subset (P3.28 plan, ruling 3): each glyph past them is a component that a composite earlier in the subset names,
    /// and its source glyph is the component's in face <paramref name="faceIndex"/> of the font at
    /// <paramref name="fontPath"/>. The test fails on a glyph that is neither, or when two composites disagree.
    /// </summary>
    public static IReadOnlyList<ushort> WithComponents(string fontPath, int faceIndex, byte[] subset, IReadOnlyList<ushort> glyphs)
    {
        var directory = Directory.CreateTempSubdirectory("maviray-components-");
        try
        {
            var subsetPath = Path.Combine(directory.FullName, "subset.ttf");
            var ids = Path.Combine(directory.FullName, "glyphs.txt");
            File.WriteAllBytes(subsetPath, subset);
            WriteIds(ids, glyphs);
            using var result = JsonDocument.Parse(Run("components", Face(fontPath, faceIndex), subsetPath, ids).StandardOutput);
            return [.. result.RootElement.EnumerateArray().Select(glyph => glyph.GetUInt16())];
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Checks our programs for every glyph of the CFF font at <paramref name="fontPath"/> (P3.24 plan, ruling 18): each
    /// one's tokens against the source's with its subroutines written in, its outline against the source's with an
    /// accented glyph's components placed as fontTools places them, and its width against <c>hmtx</c>. The test fails on
    /// any difference.
    /// </summary>
    /// <param name="fontPath">The font's path.</param>
    /// <param name="programs">A program for every glyph, in glyph order.</param>
    /// <returns>How many glyphs fontTools compared, and how many of them are accented (seac).</returns>
    public static (int Glyphs, int Seac) CheckPrograms(string fontPath, IReadOnlyList<byte[]> programs)
    {
        var directory = Directory.CreateTempSubdirectory("maviray-cff-");
        try
        {
            var file = Path.Combine(directory.FullName, "programs.txt");
            File.WriteAllLines(file, programs.Select(p => Convert.ToHexStringLower(p)), Encoding.ASCII);
            using var result = JsonDocument.Parse(Run("programs", fontPath, file).StandardOutput);
            return (result.RootElement.GetProperty("glyphs").GetInt32(), result.RootElement.GetProperty("seac").GetInt32());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// Checks an embedded CID-keyed program against the CFF font at <paramref name="fontPath"/> it was built from (P3.25
    /// plan, ruling 14): its ROS, CIDCount, charset and matrices, no subroutines, each Font DICT's Private entries, and
    /// each glyph's outline and width against its original glyph's. The test fails on any difference.
    /// </summary>
    /// <param name="fontPath">The source font's path.</param>
    /// <param name="program">The embedded program.</param>
    /// <param name="glyphs">The original glyph of each of the program's glyphs.</param>
    /// <param name="faceIndex">The source's face, for a collection.</param>
    /// <returns>How many glyphs fontTools compared, and how many Font DICTs the program has.</returns>
    public static (int Glyphs, int FontDicts) CheckCidProgram(string fontPath, byte[] program, IReadOnlyList<ushort> glyphs, int faceIndex = 0)
    {
        var directory = Directory.CreateTempSubdirectory("maviray-cid-");
        try
        {
            var programPath = Path.Combine(directory.FullName, "program.cff");
            var ids = Path.Combine(directory.FullName, "glyphs.txt");
            File.WriteAllBytes(programPath, program);
            WriteIds(ids, glyphs);
            using var result = JsonDocument.Parse(Run("cid", Face(fontPath, faceIndex), programPath, ids).StandardOutput);
            return (result.RootElement.GetProperty("glyphs").GetInt32(), result.RootElement.GetProperty("fontDicts").GetInt32());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// The SID fontTools gives each of the 256 codes of the standard encoding, through its standard strings, and 0 for
    /// <c>.notdef</c> (P3.24 plan, ruling 18).
    /// </summary>
    public static IReadOnlyList<int> StandardEncodingSids()
    {
        using var result = JsonDocument.Parse(Run("encoding").StandardOutput);
        return [.. result.RootElement.EnumerateArray().Select(sid => sid.GetInt32())];
    }

    // The script's spec of a font's face: face n of a collection, or the file itself, whose face 0 it is.
    private static string Face(string path, int faceIndex) => $"{path}#{faceIndex.ToString(CultureInfo.InvariantCulture)}";

    private static void WriteIds(string path, IReadOnlyList<ushort> glyphs) =>
        File.WriteAllText(path, string.Join(' ', glyphs.Select(g => g.ToString(CultureInfo.InvariantCulture))), Encoding.ASCII);

    private static ToolResult Run(params string[] arguments)
    {
        var script = Path.Combine(AppContext.BaseDirectory, "Validation", "fonttools_check.py");
        var result = ExternalTool.RunFile(Python(), ["-I", script, .. arguments]);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"fontTools rejected {string.Join(' ', arguments)} (exit code {result.ExitCode}):\n{result.StandardError}{result.StandardOutput}");
        }

        return result;
    }

    private static string? FindPython()
    {
        foreach (var name in new[] { "python3", "python" })
        {
            if (ExternalTool.Find(name) is { } path && ExternalTool.RunFile(path, "-I", "-c", "import fontTools").ExitCode == 0)
            {
                return path;
            }
        }

        return null;
    }
}
