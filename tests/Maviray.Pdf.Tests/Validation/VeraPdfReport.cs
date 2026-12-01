using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>What veraPDF says about one file, from its XML report.</summary>
/// <param name="Profile">The profile it checked against, such as <c>PDF/A-2B validation profile</c>.</param>
/// <param name="Compliant">Whether it calls the file compliant.</param>
/// <param name="PassedChecks">How many checks passed.</param>
/// <param name="FailedRules">The failed rules, each as its clause and test number, such as <c>6.6.4-1</c>.</param>
internal sealed record VeraPdfReport(string Profile, bool Compliant, int PassedChecks, IReadOnlyList<string> FailedRules)
{
    /// <exception cref="InvalidDataException">It isn't a report, or has no result, for example because veraPDF couldn't
    /// read the file.</exception>
    public static VeraPdfReport Parse(string xml)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(xml);
        }
        catch (XmlException error)
        {
            throw new InvalidDataException($"veraPDF wrote no report: {xml}", error);
        }

        if (document.Descendants("validationReport").SingleOrDefault() is not { } result)
        {
            var message = document.Descendants("exceptionMessage").FirstOrDefault()?.Value ?? "it names no reason";
            throw new InvalidDataException($"veraPDF's report has no result: {message}");
        }

        var details = result.Element("details") ?? throw new InvalidDataException("veraPDF's result has no details.");
        return new VeraPdfReport(
            (string?)result.Attribute("profileName") ?? "",
            (string?)result.Attribute("isCompliant") == "true",
            int.Parse((string?)details.Attribute("passedChecks") ?? "0", CultureInfo.InvariantCulture),
            [.. details.Elements("rule")
                .Where(rule => (string?)rule.Attribute("status") == "failed")
                .Select(rule => $"{(string?)rule.Attribute("clause")}-{(string?)rule.Attribute("testNumber")}")]);
    }

    /// <summary>
    /// Whether the file passed as <paramref name="flavour"/>, such as <c>2b</c>: checked against that profile, called
    /// compliant, with no failed rule and at least one passed check.
    /// </summary>
    public bool Passes(string flavour) =>
        Compliant && FailedRules.Count == 0 && PassedChecks > 0
        && Profile == $"PDF/A-{flavour.ToUpperInvariant()} validation profile";
}
