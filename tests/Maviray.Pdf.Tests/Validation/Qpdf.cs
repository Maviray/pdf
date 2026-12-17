using System.Text.Json;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>Runs <c>qpdf --check</c>, the structure check every generated file has to pass (spec D-11).</summary>
internal static class Qpdf
{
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
    public static (JsonElement Dictionary, byte[] RawData) Stream(string path, int number)
    {
        var result = ExternalTool.Run(
            "qpdf", "--json=2", "--json-key=qpdf", $"--json-object={number}", "--json-stream-data=inline", "--decode-level=none", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --json-object={number} exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        using var json = JsonDocument.Parse(result.StandardOutput);
        var stream = json.RootElement.GetProperty("qpdf")[1].GetProperty($"obj:{number} 0 R").GetProperty("stream");
        return (stream.GetProperty("dict").Clone(), Convert.FromBase64String(stream.GetProperty("data").GetString()!));
    }

    /// <summary>
    /// Each font descriptor's embedded program (P3.25 plan, ruling 15): the descriptor's <c>/FontName</c>, the key that
    /// holds the program (<c>FontFile</c>, <c>FontFile2</c> or <c>FontFile3</c>), the stream's <c>/Subtype</c> or null, and
    /// its data decoded, through qpdf's JSON. Fails unless qpdf finds no errors and no warnings.
    /// </summary>
    public static IReadOnlyList<(string FontName, string Key, string? Subtype, byte[] Data)> FontFiles(string path)
    {
        var result = ExternalTool.Run(
            "qpdf", "--json=2", "--json-key=qpdf", "--json-stream-data=inline", "--decode-level=generalized", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --json exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        using var json = JsonDocument.Parse(result.StandardOutput);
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
}
