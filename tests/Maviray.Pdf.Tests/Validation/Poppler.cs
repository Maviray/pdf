using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>Renders and reads generated PDFs with poppler, a PDF reader we didn't write (spec D-11).</summary>
internal static class Poppler
{
    private static readonly XNamespace XhtmlNamespace = "http://www.w3.org/1999/xhtml";

    private static readonly Regex MissingDisplayFont = new("^Syntax Error: No display font for '[^']*'$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Renders every page at 72 dpi, so one point is one pixel, next to the PDF as <c>&lt;name&gt;-&lt;page&gt;.ppm</c>.
    /// Fails on a nonzero exit code or any of <see cref="Diagnostics"/>, because poppler reports syntax errors on
    /// stderr but may still exit with 0. Blind spots: it draws the whole media box, whatever the crop box is, it ignores
    /// <c>/UserUnit</c>, and it doesn't show what isn't drawn, such as invisible text and white on white.
    /// </summary>
    public static IReadOnlyList<PpmImage> Render(string path)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var stem = Path.GetFileNameWithoutExtension(path);
        foreach (var old in Directory.GetFiles(directory, stem + "-*.ppm"))
        {
            File.Delete(old);
        }

        var result = ExternalTool.Run("pdftoppm", "-r", "72", path, Path.Combine(directory, stem));
        var diagnostics = Diagnostics(result.StandardError);
        if (result.ExitCode != 0 || diagnostics.Count > 0)
        {
            Assert.Fail($"pdftoppm exited with {result.ExitCode} for {path}:\n{string.Join('\n', diagnostics)}");
        }

        return Directory.GetFiles(directory, stem + "-*.ppm")
            .Select(file => (Page: PageNumber(file, stem), File: file))
            .OrderBy(page => page.Page)
            .Select(page => PpmImage.Parse(File.ReadAllBytes(page.File)))
            .ToList();
    }

    /// <summary>
    /// Extracts the text with <c>pdftotext</c>, in its physical-layout mode (<c>-layout</c>) when
    /// <paramref name="physicalLayout"/> is true. Blind spots:
    /// <list type="bullet">
    /// <item>trailing whitespace and form feeds (page ends) are removed before returning;</item>
    /// <item>pdftotext writes every whitespace character, such as U+00A0 and U+202F, as U+0020;</item>
    /// <item>in physical-layout mode each line is indented by its x position. The default mode of poppler 26.09 instead
    /// joins a line that ends with a hyphen, U+002D or U+00AD, to the next, and drops the hyphen; that of 24.02, CI's,
    /// keeps a line that ends in U+00AD, with it (P3.16 log). <see cref="ExtractRawText"/> keeps it in both.</item>
    /// </list>
    /// </summary>
    public static string ExtractText(string path, bool physicalLayout = false)
    {
        string[] arguments = physicalLayout ? ["-enc", "UTF-8", "-layout", path, "-"] : ["-enc", "UTF-8", path, "-"];
        var result = ExternalTool.Run("pdftotext", arguments);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"pdftotext exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return result.StandardOutput.TrimEnd(' ', '\t', '\r', '\n', '\f');
    }

    /// <summary>
    /// Extracts the text of page <paramref name="page"/> with <c>pdftotext -raw</c>, in content order, so a line that ends
    /// with a hyphen, U+002D or U+00AD, keeps it and stays apart from the next. pdftotext writes every whitespace character
    /// as U+0020, and a form feed after the page.
    /// </summary>
    public static string ExtractRawText(string path, int page)
    {
        var number = page.ToString(CultureInfo.InvariantCulture);
        var result = ExternalTool.Run("pdftotext", "-raw", "-enc", "UTF-8", "-f", number, "-l", number, path, "-");
        if (result.ExitCode != 0)
        {
            Assert.Fail($"pdftotext -raw exited with {result.ExitCode} for page {page} of {path}:\n{result.StandardError}");
        }

        return result.StandardOutput;
    }

    /// <summary>
    /// The words of one page, with their boxes, as <c>pdftotext -bbox</c> reports them. A box spans its line's height,
    /// so two lines set one under the other share an edge.
    /// </summary>
    public static IReadOnlyList<PdfWord> Words(string path, int page)
    {
        var number = page.ToString(CultureInfo.InvariantCulture);
        var result = ExternalTool.Run("pdftotext", "-enc", "UTF-8", "-bbox", "-f", number, "-l", number, path, "-");
        if (result.ExitCode != 0)
        {
            Assert.Fail($"pdftotext -bbox exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return ReadWords(result.StandardOutput);
    }

    /// <summary>Reads <c>pdftotext -bbox</c>'s XHTML, as <see cref="Words"/> does: every page's words, in order.</summary>
    public static IReadOnlyList<PdfWord> ReadWords(string xhtml)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(new StringReader(xhtml), settings);
        return XDocument.Load(reader)
            .Descendants(XhtmlNamespace + "word")
            .Select(word => new PdfWord(word.Value, Coordinate(word, "xMin"), Coordinate(word, "yMin"), Coordinate(word, "xMax"), Coordinate(word, "yMax")))
            .ToList();
    }

    /// <summary>
    /// Renders page <paramref name="page"/> at <paramref name="resolution"/> dpi, next to the PDF as
    /// <c>&lt;name&gt;@&lt;resolution&gt;dpi-p&lt;page&gt;.ppm</c>, a name <see cref="Render"/> doesn't take for one of its
    /// pages. Fails as <see cref="Render"/> does.
    /// </summary>
    public static PpmImage RenderPage(string path, int page, int resolution)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var root = Path.Combine(directory, $"{Path.GetFileNameWithoutExtension(path)}@{resolution}dpi-p{page}");
        var number = page.ToString(CultureInfo.InvariantCulture);
        var result = ExternalTool.Run(
            "pdftoppm", "-r", resolution.ToString(CultureInfo.InvariantCulture), "-f", number, "-l", number, "-singlefile", path, root);
        var diagnostics = Diagnostics(result.StandardError);
        if (result.ExitCode != 0 || diagnostics.Count > 0)
        {
            Assert.Fail($"pdftoppm exited with {result.ExitCode} for page {page} of {path}:\n{string.Join('\n', diagnostics)}");
        }

        return PpmImage.Parse(File.ReadAllBytes(root + ".ppm"));
    }

    /// <summary>The images on every page, as <c>pdfimages -list</c> finds them. Fails on a nonzero exit code.</summary>
    public static IReadOnlyList<PdfImageReport> ListImages(string path)
    {
        var result = ExternalTool.Run("pdfimages", "-list", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"pdfimages -list exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return ReadImages(result.StandardOutput);
    }

    /// <summary>
    /// The images on every page, taken out by <c>pdfimages</c> and saved beside the PDF, in the order of
    /// <see cref="ListImages"/> (P4.13 plan, Task 4). Fails on a nonzero exit code.
    /// </summary>
    /// <param name="path">The PDF.</param>
    /// <param name="format">The option that says as what: TIFFs, or with <c>-j</c> JPEGs as the PDF holds them.</param>
    public static IReadOnlyList<string> SaveImages(string path, string format = "-tiff")
    {
        var folder = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path) + "-images");
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        Directory.CreateDirectory(folder);
        var result = ExternalTool.Run("pdfimages", format, path, Path.Combine(folder, "image"));
        if (result.ExitCode != 0)
        {
            Assert.Fail($"pdfimages {format} exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return [.. Directory.GetFiles(folder).Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Parses <c>pdfimages -list</c>: two heading lines, then one line per image whose columns are page, num, type,
    /// width, height, color, comp, bpc, enc, interp, object, generation, x-ppi, y-ppi, size and ratio.
    /// </summary>
    public static IReadOnlyList<PdfImageReport> ReadImages(string listing) => listing
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Skip(2)
        .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        .Select(columns => new PdfImageReport(
            int.Parse(columns[0], CultureInfo.InvariantCulture),
            columns[2],
            int.Parse(columns[3], CultureInfo.InvariantCulture),
            int.Parse(columns[4], CultureInfo.InvariantCulture),
            columns[5],
            int.Parse(columns[6], CultureInfo.InvariantCulture),
            int.Parse(columns[7], CultureInfo.InvariantCulture),
            columns[8],
            int.Parse(columns[10], CultureInfo.InvariantCulture),
            int.Parse(columns[12], CultureInfo.InvariantCulture),
            int.Parse(columns[13], CultureInfo.InvariantCulture)))
        .ToList();

    /// <summary>
    /// Lists the fonts with <c>pdffonts</c>. Fails on a nonzero exit code or any of <see cref="Diagnostics"/>, because poppler
    /// reports problems in a font's dictionaries there, such as a bad ToUnicode CMap, but still exits with 0. The
    /// columns are found by their header names over the dashed line, so the parse works with poppler's
    /// <c>encoding</c> column and with xpdf's pdffonts, which has none. pdffonts pads a name but never cuts it, so a
    /// name longer than its column, up to the next space, pushes every later column right by its overflow. Blind spot:
    /// a name containing a space and longer than its column would be cut at that space; embedded names never contain
    /// one (F-09).
    /// </summary>
    public static IReadOnlyList<PdfFontReport> ListFonts(string path) => ReadFonts(ExternalTool.Run("pdffonts", path), path);

    /// <summary>Reads pdffonts' result for <paramref name="path"/>, as <see cref="ListFonts"/> does.</summary>
    public static IReadOnlyList<PdfFontReport> ReadFonts(ToolResult result, string path)
    {
        ArgumentNullException.ThrowIfNull(result);
        var diagnostics = Diagnostics(result.StandardError);
        if (result.ExitCode != 0 || diagnostics.Count > 0)
        {
            Assert.Fail($"pdffonts exited with {result.ExitCode} for {path}:\n{string.Join('\n', diagnostics)}");
        }

        var lines = result.StandardOutput.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        var dashes = lines.FindIndex(line => line.StartsWith("---", StringComparison.Ordinal));
        Assert.True(dashes > 0, $"pdffonts printed no table for {path}:\n{result.StandardOutput}");

        var columns = new Dictionary<string, (int Start, int Length)>(StringComparer.Ordinal);
        for (var start = 0; start < lines[dashes].Length;)
        {
            var end = lines[dashes].IndexOf(' ', start);
            end = end < 0 ? lines[dashes].Length : end;
            columns[Cell(lines[dashes - 1], start, end - start)] = (start, end - start);
            start = end + 1;
        }

        return lines.Skip(dashes + 1)
            .Where(row => row.Trim().Length > 0)
            .Select(row => Report(row, columns))
            .ToList();
    }

    /// <summary>
    /// Each page's media box, in page order, as its width and height in points, from <c>pdfinfo -box</c>'s lines
    /// <c>Page    N MediaBox: x0 y0 x1 y1</c>.
    /// </summary>
    public static IReadOnlyList<(double Width, double Height)> MediaBoxes(string path)
    {
        var result = ExternalTool.Run("pdfinfo", "-box", "-f", "1", "-l", "9999", path);
        if (result.ExitCode != 0 || Diagnostics(result.StandardError).Count > 0)
        {
            Assert.Fail($"pdfinfo -box exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return [.. result.StandardOutput.Split('\n')
            .Select(line => Regex.Match(line, @"^Page\s+\d+\s+MediaBox:\s+(\S+)\s+(\S+)\s+(\S+)\s+(\S+)"))
            .Where(match => match.Success)
            .Select(match => (Number(match, 3) - Number(match, 1), Number(match, 4) - Number(match, 2)))];

        static double Number(Match match, int group) => double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
    }

    /// <summary>The document information <c>pdfinfo</c> reports, by its labels such as <c>Title</c>, in UTF-8.</summary>
    public static IReadOnlyDictionary<string, string> Info(string path)
    {
        var result = ExternalTool.Run("pdfinfo", "-enc", "UTF-8", path);
        if (result.ExitCode != 0 || Diagnostics(result.StandardError).Count > 0)
        {
            Assert.Fail($"pdfinfo exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return result.StandardOutput.Split('\n')
            .Select(line => line.TrimEnd('\r'))
            .Where(line => line.Contains(':', StringComparison.Ordinal))
            .Select(line => (Key: line[..line.IndexOf(':', StringComparison.Ordinal)], Value: line[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim()))
            .GroupBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Value, StringComparer.Ordinal);
    }

    /// <summary>
    /// The XMP metadata packet that <c>pdfinfo -meta</c> reads. On Windows it prints every line feed as a carriage return
    /// and a line feed, which are turned back, and the line end it adds after the packet is removed.
    /// </summary>
    public static string Metadata(string path)
    {
        var result = ExternalTool.Run("pdfinfo", "-meta", path);
        if (result.ExitCode != 0 || Diagnostics(result.StandardError).Count > 0)
        {
            Assert.Fail($"pdfinfo -meta exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return result.StandardOutput.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n');
    }

    /// <summary>
    /// The bytes of the attached files, in the order of the file's name tree, as <c>pdfdetach -save</c> writes them. Blind
    /// spot: <c>pdfdetach -list</c> prints the two halves of a surrogate pair as two characters, so the names come from
    /// <see cref="Qpdf.AttachmentNames"/>.
    /// </summary>
    public static IReadOnlyList<byte[]> EmbeddedFiles(string path)
    {
        // The first line is the count, such as "2 embedded files". The files go to a short path, which pdfdetach needs.
        var list = Detach(path, "-list").StandardOutput;
        var count = int.Parse(list[..list.IndexOf(' ', StringComparison.Ordinal)], CultureInfo.InvariantCulture);
        var directory = Directory.CreateTempSubdirectory("maviray-");
        try
        {
            var files = new List<byte[]>(count);
            for (var number = 1; number <= count; number++)
            {
                var saved = Path.Combine(directory.FullName, number.ToString(CultureInfo.InvariantCulture));
                Detach(path, "-save", number.ToString(CultureInfo.InvariantCulture), "-o", saved);
                files.Add(File.ReadAllBytes(saved));
            }

            return files;
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    /// <summary>
    /// The lines of poppler's <paramref name="standardError"/> that report a problem with the file. Poppler's Windows
    /// build also writes <c>Syntax Error: No display font for '&lt;name&gt;'</c> for a substitute font the machine
    /// lacks, such as Symbol or Arial Unicode, whenever a file has a font that isn't embedded. That line is about the
    /// machine, so it is dropped; any other wording is kept.
    /// </summary>
    public static IReadOnlyList<string> Diagnostics(string standardError) => standardError
        .Split('\n')
        .Select(line => line.TrimEnd('\r'))
        .Where(line => line.Length > 0 && !MissingDisplayFont.IsMatch(line))
        .ToList();

    private static ToolResult Detach(string path, params string[] arguments)
    {
        var result = ExternalTool.Run("pdfdetach", [.. arguments, path]);
        if (result.ExitCode != 0 || Diagnostics(result.StandardError).Count > 0)
        {
            Assert.Fail($"pdfdetach {string.Join(' ', arguments)} exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return result;
    }

    private static PdfFontReport Report(string row, Dictionary<string, (int Start, int Length)> columns)
    {
        // A name that fills its column runs on to the next space, and every later column moves right by as much.
        var (nameStart, nameLength) = columns["name"];
        var nameEnd = nameStart + nameLength;
        var overflow = 0;
        if (nameEnd < row.Length && row[nameEnd] != ' ')
        {
            var space = row.IndexOf(' ', nameEnd);
            overflow = (space < 0 ? row.Length : space) - nameEnd;
        }

        string Column(string header)
        {
            var (start, length) = columns[header];
            return header == "name" ? Cell(row, start, length + overflow) : Cell(row, start + overflow, length);
        }

        return new PdfFontReport(Column("name"), Column("type"), Column("emb") == "yes", Column("sub") == "yes", Column("uni") == "yes");
    }

    private static string Cell(string row, int start, int length) =>
        start >= row.Length ? string.Empty : row.Substring(start, Math.Min(length, row.Length - start)).Trim();

    private static double Coordinate(XElement word, string name) =>
        double.Parse((string?)word.Attribute(name) ?? throw new FormatException($"A word has no {name}."), CultureInfo.InvariantCulture);

    private static int PageNumber(string file, string stem) =>
        int.Parse(Path.GetFileNameWithoutExtension(file)[(stem.Length + 1)..], CultureInfo.InvariantCulture);
}
