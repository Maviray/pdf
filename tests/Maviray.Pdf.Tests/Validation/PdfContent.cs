using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>A page's content as qpdf decodes it, and the matrices it sets (P3.23 plan, ruling 3).</summary>
internal static class PdfContent
{
    // A matrix on the line after a q, or after a q and a graphics state, and the image the next line paints, if it paints
    // one.
    private static readonly Regex Matrix = new(
        @"(?m)^q\n(?:/\S+ gs\n)?(\S+) (\S+) (\S+) (\S+) (\S+) (\S+) cm\n(/\S+ Do\n)?", RegexOptions.CultureInvariant);

    // Any line that ends in a cm.
    private static readonly Regex AnyMatrix = new(@"(?m)^.* cm$", RegexOptions.CultureInvariant);

    /// <summary>
    /// The content of page <paramref name="page"/>, counted from 1, of the PDF at <paramref name="path"/>: the streams of
    /// its <c>/Contents</c>, as qpdf's JSON lists them, each decoded by <see cref="Qpdf.StreamData"/>, joined with a line
    /// feed. Fails unless qpdf finds no errors and no warnings.
    /// </summary>
    public static string Page(string path, int page)
    {
        var result = ExternalTool.Run("qpdf", "--json", "--json-key=pages", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --json exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        using var json = JsonDocument.Parse(result.StandardOutput);
        var pages = json.RootElement.GetProperty("pages");
        if (page < 1 || page > pages.GetArrayLength())
        {
            Assert.Fail($"{path} has {pages.GetArrayLength()} pages, so there is no page {page}.");
        }

        return string.Join('\n', pages[page - 1].GetProperty("contents").EnumerateArray()
            .Select(reference => Qpdf.StreamData(path, ObjectNumber(reference.GetString()!))));
    }

    /// <summary>
    /// Each matrix that <paramref name="content"/> sets with a <c>cm</c> on the line right after a <c>q</c>, or after a
    /// <c>q</c> and a <c>gs</c>, in content order, and whether the line after it paints an image XObject. The library
    /// places images this way, and shadows' masks after the graphics state that sets their opacity, and draws each
    /// transformation's matrix too. Fails if a <c>cm</c> stands anywhere else, so that a matrix written another way fails
    /// a check instead of being left out of it.
    /// </summary>
    public static IReadOnlyList<PdfMatrix> Matrices(string content)
    {
        var matches = Matrix.Matches(content);
        var read = matches.Select(match => match.Groups[1].Index).ToHashSet();
        var unread = AnyMatrix.Matches(content).Where(line => !read.Contains(line.Index)).ToList();
        if (unread.Count > 0)
        {
            Assert.Fail(
                "These lines aren't right after a q, or after a q and a gs, so their matrices aren't read: " +
                $"{string.Join(", ", unread.Select(line => line.Value))}.");
        }

        return [.. matches.Select(match => new PdfMatrix(
            Number(match.Groups[1].Value),
            Number(match.Groups[2].Value),
            Number(match.Groups[3].Value),
            Number(match.Groups[4].Value),
            Number(match.Groups[5].Value),
            Number(match.Groups[6].Value),
            match.Groups[7].Success))];
    }

    private static int ObjectNumber(string reference) =>
        int.Parse(reference.Split(' ')[0], CultureInfo.InvariantCulture);

    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
}
