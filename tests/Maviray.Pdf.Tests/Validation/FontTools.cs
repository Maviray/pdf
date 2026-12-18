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
    /// <paramref name="originalPath"/>: outline, components, instructions and metrics. The test fails on any difference,
    /// or if fontTools can't read the subset with checksum errors raised.
    /// </summary>
    /// <returns>The number of glyphs fontTools compared.</returns>
    public static int CheckSubset(string originalPath, string subsetPath, IReadOnlyList<ushort> originalGlyphIds)
    {
        var ids = subsetPath + ".glyphs.txt";
        File.WriteAllText(ids, string.Join(' ', originalGlyphIds.Select(g => g.ToString(CultureInfo.InvariantCulture))), Encoding.ASCII);
        using var result = JsonDocument.Parse(Run("subset", originalPath, subsetPath, ids).StandardOutput);
        return result.RootElement.GetProperty("glyphs").GetInt32();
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
    /// <returns>How many glyphs fontTools compared, and how many Font DICTs the program has.</returns>
    public static (int Glyphs, int FontDicts) CheckCidProgram(string fontPath, byte[] program, IReadOnlyList<ushort> glyphs)
    {
        var directory = Directory.CreateTempSubdirectory("maviray-cid-");
        try
        {
            var programPath = Path.Combine(directory.FullName, "program.cff");
            var ids = Path.Combine(directory.FullName, "glyphs.txt");
            File.WriteAllBytes(programPath, program);
            File.WriteAllText(ids, string.Join(' ', glyphs.Select(g => g.ToString(CultureInfo.InvariantCulture))), Encoding.ASCII);
            using var result = JsonDocument.Parse(Run("cid", fontPath, programPath, ids).StandardOutput);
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
