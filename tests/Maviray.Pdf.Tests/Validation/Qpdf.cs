using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>Runs <c>qpdf --check</c>, the structure check every generated file has to pass (spec D-11).</summary>
internal static class Qpdf
{
    // The lines of a page's content that EmbeddedFonts reads: a font set, and text shown by a TJ array or a Tj, each in
    // hex strings, the library's form.
    private static readonly Regex FontSet = new(@"^/(\S+) \S+ Tf$", RegexOptions.CultureInvariant);
    private static readonly Regex ShownText = new(@"^(?:\[(?:<[0-9A-Fa-f]*>|-?[0-9.]+| )*\] TJ|<[0-9A-Fa-f]*> Tj)$", RegexOptions.CultureInvariant);
    private static readonly Regex HexString = new("<([0-9A-Fa-f]*)>", RegexOptions.CultureInvariant);

    // Any line with an operator that sets a font, shows text, or saves or restores the graphics state, read or not: the
    // operator as a token, after the line's start, white space or a delimiter, and before white space, a delimiter or the
    // line's end (P3.28 review, minor 1).
    private static readonly Regex AnyText = new(@"(?<![^\s)>\]])(?:Tf|TJ|Tj|'|""|q|Q)(?![^\s(<\[/%])", RegexOptions.CultureInvariant);

    private static readonly Regex BfChar = new(@"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]*)>", RegexOptions.CultureInvariant);

    // The lines of --show-xref, as qpdf 12.4.2 prints them (P4.1 plan, ruling 13).
    private static readonly Regex UncompressedEntry = new(@"^(\d+)/0: uncompressed; offset = (\d+)$", RegexOptions.CultureInvariant);
    private static readonly Regex CompressedEntry = new(@"^(\d+)/0: compressed; stream = (\d+), index = (\d+)$", RegexOptions.CultureInvariant);

    /// <summary>Fails the test unless qpdf finds no errors and no warnings: exit code 2 is errors, 3 is warnings.</summary>
    public static void Check(string path)
    {
        var result = ExternalTool.Run("qpdf", "--check", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --check exited with {result.ExitCode} for {path}:\n{result.StandardOutput}\n{result.StandardError}");
        }
    }

    /// <summary>
    /// Fails unless qpdf parses the whole file, every object and stream, without errors or warnings, and without decoding
    /// any stream: through its JSON, with no stream data. A file whose JPEG data isn't real passes, where <see cref="Check"/>
    /// decodes it and warns, so this checks files built with made-up or damaged JPEGs (P2.11 review).
    /// </summary>
    public static void CheckStructure(string path)
    {
        var result = ExternalTool.Run("qpdf", "--json=2", "--json-stream-data=none", "--decode-level=none", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --json exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }
    }

    /// <summary>
    /// The decoded data of stream object <paramref name="number"/> as UTF-8 text. Fails unless qpdf finds no errors and no
    /// warnings.
    /// </summary>
    public static string StreamData(string path, int number)
    {
        var result = ExternalTool.Run("qpdf", $"--show-object={number}", "--filtered-stream-data", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --show-object={number} exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return result.StandardOutput;
    }

    /// <summary>
    /// The dictionary and the raw data, as stored and not decoded, of stream object <paramref name="number"/>, through
    /// qpdf's JSON. Fails unless qpdf finds no errors and no warnings.
    /// </summary>
    public static (JsonElement Dictionary, byte[] RawData) Stream(string path, int number) => Stream(path, number, "none");

    /// <summary>
    /// The data of stream object <paramref name="number"/>, decoded by all of its filters, a JPEG's <c>DCTDecode</c> too.
    /// Fails unless qpdf finds no errors and no warnings.
    /// </summary>
    public static byte[] DecodedData(string path, int number) => Stream(path, number, "all").Data;

    private static (JsonElement Dictionary, byte[] Data) Stream(string path, int number, string decodeLevel)
    {
        var result = ExternalTool.Run(
            "qpdf", "--json=2", "--json-key=qpdf", $"--json-object={number}", "--json-stream-data=inline", $"--decode-level={decodeLevel}", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --json-object={number} exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        using var json = JsonDocument.Parse(result.StandardOutput);
        var stream = json.RootElement.GetProperty("qpdf")[1].GetProperty($"obj:{number} 0 R").GetProperty("stream");
        return (stream.GetProperty("dict").Clone(), Convert.FromBase64String(stream.GetProperty("data").GetString()!));
    }

    /// <summary>
    /// Where qpdf finds each object, from <c>--show-xref</c>: at an offset at the top level, or in an object stream (P4.1
    /// plan, ruling 13). Fails on a line it doesn't read, and unless qpdf finds no errors and no warnings.
    /// </summary>
    public static IReadOnlyDictionary<int, (long? Offset, int? Stream)> CrossReference(string path)
    {
        var result = ExternalTool.Run("qpdf", "--show-xref", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --show-xref exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        var entries = new Dictionary<int, (long? Offset, int? Stream)>();
        foreach (var line in result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (UncompressedEntry.Match(line) is { Success: true } top)
            {
                entries.Add(int.Parse(top.Groups[1].Value, CultureInfo.InvariantCulture), (long.Parse(top.Groups[2].Value, CultureInfo.InvariantCulture), null));
            }
            else if (CompressedEntry.Match(line) is { Success: true } packed)
            {
                entries.Add(int.Parse(packed.Groups[1].Value, CultureInfo.InvariantCulture), (null, int.Parse(packed.Groups[2].Value, CultureInfo.InvariantCulture)));
            }
            else
            {
                Assert.Fail($"qpdf --show-xref printed a line this check doesn't read, for {path}: {line}");
            }
        }

        return entries;
    }

    /// <summary>
    /// The numbers of the stream objects qpdf finds, the cross-reference stream's among them, through its JSON (P4.1 plan,
    /// ruling 13). Fails unless qpdf finds no errors and no warnings.
    /// </summary>
    public static IReadOnlySet<int> StreamObjects(string path)
    {
        var result = ExternalTool.Run("qpdf", "--json=2", "--json-key=qpdf", "--json-stream-data=none", "--decode-level=none", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --json exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        using var json = JsonDocument.Parse(result.StandardOutput);
        var numbers = new HashSet<int>();
        foreach (var property in json.RootElement.GetProperty("qpdf")[1].EnumerateObject())
        {
            if (property.Name.StartsWith("obj:", StringComparison.Ordinal) && property.Value.TryGetProperty("stream", out _))
            {
                numbers.Add(int.Parse(property.Name["obj:".Length..property.Name.IndexOf(' ', StringComparison.Ordinal)], CultureInfo.InvariantCulture));
            }
        }

        return numbers;
    }

    /// <summary>
    /// Each font descriptor's embedded program (P3.25 plan, ruling 15): the descriptor's <c>/FontName</c>, the key that
    /// holds the program (<c>FontFile</c>, <c>FontFile2</c> or <c>FontFile3</c>), the stream's <c>/Subtype</c> or null, and
    /// its data decoded, through qpdf's JSON. Fails unless qpdf finds no errors and no warnings.
    /// </summary>
    public static IReadOnlyList<(string FontName, string Key, string? Subtype, byte[] Data)> FontFiles(string path)
    {
        using var json = DecodedObjects(path);
        var objects = json.RootElement.GetProperty("qpdf")[1];
        var files = new List<(string, string, string?, byte[])>();
        foreach (var entry in objects.EnumerateObject())
        {
            if (!entry.Value.TryGetProperty("value", out var value)
                || value.ValueKind != JsonValueKind.Object
                || !value.TryGetProperty("/Type", out var type)
                || type.GetString() != "/FontDescriptor")
            {
                continue;
            }

            foreach (var key in new[] { "FontFile", "FontFile2", "FontFile3" })
            {
                if (value.TryGetProperty("/" + key, out var reference))
                {
                    var stream = objects.GetProperty($"obj:{reference.GetString()}").GetProperty("stream");
                    var subtype = stream.GetProperty("dict").TryGetProperty("/Subtype", out var name) ? name.GetString()![1..] : null;
                    files.Add((
                        value.GetProperty("/FontName").GetString()![1..],
                        key,
                        subtype,
                        Convert.FromBase64String(stream.GetProperty("data").GetString()!)));
                }
            }
        }

        return files;
    }

    /// <summary>
    /// Each embedded font, in the order the pages' content first draws it, as the file alone gives it (P3.28 plan, ruling
    /// 3): its names, its program, the CIDs its text draws, and its ToUnicode texts, through qpdf's JSON. It reads the
    /// page tree from <c>/Root /Pages</c>, each page's fonts from its resources or the nearest ancestor's, and each page's
    /// content, its <c>/Contents</c> streams joined with a line feed, one operator to a line, as the library writes it, a
    /// line ending in a line feed, a carriage return or both. Fails unless qpdf finds no errors and no warnings, on a line
    /// that sets a font, shows text, or saves or restores the graphics state in another form, on a <c>Q</c> with no
    /// <c>q</c> before it, on text before any font, on a font that isn't a Type 0 font with one descendant, and on a
    /// ToUnicode map with a <c>bfrange</c>.
    /// </summary>
    public static IReadOnlyList<PdfEmbeddedFont> EmbeddedFonts(string path)
    {
        using var json = DecodedObjects(path);
        var objects = json.RootElement.GetProperty("qpdf")[1];
        var root = Resolve(objects, objects.GetProperty("trailer").GetProperty("value").GetProperty("/Root"));
        var drawn = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var (page, resources) in Pages(objects, root.GetProperty("/Pages"), default))
        {
            var fonts = resources.ValueKind == JsonValueKind.Object && resources.TryGetProperty("/Font", out var fontNames)
                ? Resolve(objects, fontNames).EnumerateObject()
                    .ToDictionary(font => font.Name[1..], font => font.Value.GetString()!, StringComparer.Ordinal)
                : [];
            var contents = page.GetProperty("/Contents");
            JsonElement[] streams = contents.ValueKind == JsonValueKind.Array ? [.. contents.EnumerateArray()] : [contents];
            var content = string.Join('\n', streams.Select(stream => Encoding.Latin1.GetString(StreamData(objects, stream))));
            ReadText(content, fonts, drawn, order);
        }

        return [.. order.Select(reference => Font(objects, reference, drawn[reference]))];
    }

    /// <summary>
    /// The names of the attached files, each from its file specification's <c>/UF</c>, in the order of the name tree's
    /// keys. Fails unless qpdf finds no errors and no warnings.
    /// </summary>
    public static IReadOnlyList<string> AttachmentNames(string path)
    {
        var result = ExternalTool.Run("qpdf", "--json", "--json-key=attachments", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --json exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        using var json = JsonDocument.Parse(result.StandardOutput);
        return [.. json.RootElement.GetProperty("attachments").EnumerateObject()
            .OrderBy(attachment => attachment.Name, StringComparer.Ordinal)
            .Select(attachment => attachment.Value.GetProperty("names").GetProperty("/UF").GetString()!)];
    }

    // The file's objects in qpdf's JSON, each stream's data decoded where qpdf can and given inline. Fails unless qpdf
    // finds no errors and no warnings.
    private static JsonDocument DecodedObjects(string path)
    {
        var result = ExternalTool.Run(
            "qpdf", "--json=2", "--json-key=qpdf", "--json-stream-data=inline", "--decode-level=generalized", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --json exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return JsonDocument.Parse(result.StandardOutput);
    }

    // Each font's CIDs as the content's text draws them, the fonts in the order of their first text. The font set is part
    // of the graphics state, so q saves it and Q restores it.
    private static void ReadText(
        string content, Dictionary<string, string> fonts, Dictionary<string, SortedSet<int>> drawn, List<string> order)
    {
        string? current = null;
        var saved = new Stack<string?>();
        foreach (var line in content.Split(["\r\n", "\r", "\n"], StringSplitOptions.None))
        {
            if (line == "q")
            {
                saved.Push(current);
            }
            else if (line == "Q")
            {
                if (saved.Count == 0)
                {
                    Assert.Fail("A Q has no q before it to restore the graphics state it saved.");
                }

                current = saved.Pop();
            }
            else if (FontSet.Match(line) is { Success: true } set)
            {
                if (!fonts.TryGetValue(set.Groups[1].Value, out current))
                {
                    Assert.Fail($"The page's resources have no font {set.Groups[1].Value}.");
                }
            }
            else if (ShownText.IsMatch(line))
            {
                if (current is null)
                {
                    Assert.Fail($"This line shows text before any font is set: {line}");
                }

                if (!drawn.TryGetValue(current, out var cids))
                {
                    drawn.Add(current, cids = []);
                    order.Add(current);
                }

                foreach (Match hex in HexString.Matches(line))
                {
                    if (hex.Groups[1].Value.Length % 4 != 0)
                    {
                        Assert.Fail($"This line's hex string isn't two bytes to a CID: {line}");
                    }

                    var bytes = Convert.FromHexString(hex.Groups[1].Value);
                    for (var i = 0; i < bytes.Length; i += 2)
                    {
                        cids.Add((bytes[i] << 8) | bytes[i + 1]);
                    }
                }
            }
            else if (AnyText.IsMatch(line))
            {
                Assert.Fail($"This line sets a font or shows text in a form that isn't read: {line}");
            }
        }
    }

    private static PdfEmbeddedFont Font(JsonElement objects, string reference, SortedSet<int> cids)
    {
        var font = Value(objects, reference);
        var descendants = font.GetProperty("/Subtype").GetString() == "/Type0" && font.TryGetProperty("/DescendantFonts", out var array)
            ? Resolve(objects, array)
            : default;
        if (descendants.ValueKind != JsonValueKind.Array || descendants.GetArrayLength() != 1)
        {
            Assert.Fail($"Font {reference} isn't a Type 0 font with one descendant.");
        }

        var descendant = Resolve(objects, descendants[0]);
        var descriptor = Resolve(objects, descendant.GetProperty("/FontDescriptor"));
        var keys = new[] { "FontFile", "FontFile2", "FontFile3" }.Where(key => descriptor.TryGetProperty("/" + key, out _)).ToList();
        if (keys.Count != 1)
        {
            Assert.Fail($"Font {reference}'s descriptor has {keys.Count} programs.");
        }

        var program = objects.GetProperty($"obj:{descriptor.GetProperty("/" + keys[0]).GetString()}").GetProperty("stream");
        var map = Encoding.Latin1.GetString(StreamData(objects, font.GetProperty("/ToUnicode")));
        if (map.Contains("beginbfrange", StringComparison.Ordinal))
        {
            Assert.Fail($"Font {reference}'s ToUnicode map has a bfrange, which isn't read.");
        }

        var texts = new Dictionary<int, string>();
        foreach (Match entry in BfChar.Matches(map[map.IndexOf("endcodespacerange", StringComparison.Ordinal)..]))
        {
            texts.Add(Convert.ToInt32(entry.Groups[1].Value, 16), Encoding.BigEndianUnicode.GetString(Convert.FromHexString(entry.Groups[2].Value)));
        }

        return new PdfEmbeddedFont(
            font.GetProperty("/BaseFont").GetString()![1..],
            descendant.GetProperty("/Subtype").GetString()![1..],
            descendant.TryGetProperty("/CIDToGIDMap", out var gidMap) ? gidMap.GetString()![1..] : null,
            keys[0],
            program.GetProperty("dict").TryGetProperty("/Subtype", out var subtype) ? subtype.GetString()![1..] : null,
            Convert.FromBase64String(program.GetProperty("data").GetString()!),
            [.. cids],
            texts);
    }

    // The pages under a node of the page tree, in order, each with its resources: its own, or else the nearest
    // ancestor's, which a page inherits.
    private static IEnumerable<(JsonElement Page, JsonElement Resources)> Pages(JsonElement objects, JsonElement node, JsonElement inherited)
    {
        var value = Resolve(objects, node);
        var resources = value.TryGetProperty("/Resources", out var own) ? Resolve(objects, own) : inherited;
        if (value.GetProperty("/Type").GetString() != "/Pages")
        {
            yield return (value, resources);
            yield break;
        }

        foreach (var kid in Resolve(objects, value.GetProperty("/Kids")).EnumerateArray())
        {
            foreach (var page in Pages(objects, kid, resources))
            {
                yield return page;
            }
        }
    }

    // An element's value: a reference's object, or the element itself.
    private static JsonElement Resolve(JsonElement objects, JsonElement element) =>
        element.ValueKind == JsonValueKind.String && element.GetString() is { } text && text.Length > 0 && char.IsAsciiDigit(text[0])
            ? Value(objects, text)
            : element;

    private static JsonElement Value(JsonElement objects, string reference) => objects.GetProperty($"obj:{reference}").GetProperty("value");

    private static byte[] StreamData(JsonElement objects, JsonElement reference) =>
        Convert.FromBase64String(objects.GetProperty($"obj:{reference.GetString()}").GetProperty("stream").GetProperty("data").GetString()!);
}
