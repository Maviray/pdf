using System.Runtime.InteropServices;
using System.Text.Json;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// The setup renders are made with (spec VR-03; P2.22 plan, ruling 3): the platform, Ubuntu's snapshot date, which CI
/// passes in <c>MAVIRAY_PDF_UBUNTU_SNAPSHOT</c>, and each renderer's version as it reports it. A value that can't be
/// found is empty.
/// </summary>
internal sealed record RenderSetup(string Platform, string UbuntuSnapshot, string Poppler, string Pdfium, string Pypdfium2)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private static readonly Lazy<RenderSetup> Found = new(Find);

    /// <summary>The setup of this run.</summary>
    public static RenderSetup Current => Found.Value;

    /// <summary>The setup in the manifest at <paramref name="path"/>, a JSON object with one string for each value.</summary>
    public static RenderSetup Read(string path) =>
        JsonSerializer.Deserialize<RenderSetup>(File.ReadAllText(path), Json)
        ?? throw new InvalidDataException($"{path} holds no setup.");

    /// <summary>Each value that differs, as <c>name: approved → current</c>, with an empty value shown as <c>none</c>.</summary>
    public static IReadOnlyList<string> Differences(RenderSetup approved, RenderSetup current)
    {
        ArgumentNullException.ThrowIfNull(approved);
        ArgumentNullException.ThrowIfNull(current);

        return new[]
        {
            ("platform", approved.Platform, current.Platform),
            ("ubuntuSnapshot", approved.UbuntuSnapshot, current.UbuntuSnapshot),
            ("poppler", approved.Poppler, current.Poppler),
            ("pdfium", approved.Pdfium, current.Pdfium),
            ("pypdfium2", approved.Pypdfium2, current.Pypdfium2),
        }
        .Where(value => !string.Equals(value.Item2, value.Item3, StringComparison.Ordinal))
        .Select(value => $"{value.Item1}: {Shown(value.Item2)} → {Shown(value.Item3)}")
        .ToList();
    }

    private static string Shown(string value) => value.Length == 0 ? "none" : value;

    private static RenderSetup Find()
    {
        var (pypdfium2, pdfium) = Validation.Pdfium.Versions();
        return new RenderSetup(
            RuntimeInformation.RuntimeIdentifier,
            Environment.GetEnvironmentVariable("MAVIRAY_PDF_UBUNTU_SNAPSHOT") ?? "",
            PopplerVersion(),
            pdfium,
            pypdfium2);
    }

    /// <summary>The version <c>pdftoppm -v</c> prints first, such as <c>24.02.0</c>, or empty when poppler isn't installed.</summary>
    private static string PopplerVersion()
    {
        if (ExternalTool.Find("pdftoppm") is not { } path)
        {
            return "";
        }

        var result = ExternalTool.RunFile(path, "-v");
        var first = (result.StandardError + result.StandardOutput).Split('\n', StringSplitOptions.TrimEntries)[0];
        return first.StartsWith("pdftoppm version ", StringComparison.Ordinal) ? first["pdftoppm version ".Length..] : first;
    }
}
