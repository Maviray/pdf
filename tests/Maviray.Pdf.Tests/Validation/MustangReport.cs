using System.Xml;
using System.Xml.Linq;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>What Mustang says about one e-invoice, from its XML report.</summary>
/// <param name="Summaries">The verdicts in the order of the report: the PDF's, the XML's and the whole.</param>
/// <param name="Errors">What it found wrong.</param>
internal sealed record MustangReport(IReadOnlyList<string> Summaries, IReadOnlyList<string> Errors)
{
    private static readonly string[] Kinds = ["error", "exception", "warning"];

    /// <summary>
    /// Whether all three parts are valid. The exit code isn't enough: it is 0 for a file whose PDF's part is invalid. A
    /// file whose XML it can't take out has only two parts.
    /// </summary>
    public bool Passes => Summaries.Count == 3 && Summaries.All(summary => summary == "valid");

    /// <exception cref="InvalidDataException">It isn't a report.</exception>
    public static MustangReport Parse(string xml)
    {
        try
        {
            var document = XDocument.Parse(xml.Trim());
            return new MustangReport(
                [.. document.Descendants("summary").Select(summary => (string?)summary.Attribute("status") ?? "")],
                [.. document.Descendants().Where(element => Kinds.Contains(element.Name.LocalName)).Select(element => element.Value)]);
        }
        catch (XmlException error)
        {
            throw new InvalidDataException($"Mustang wrote no report: {xml}", error);
        }
    }
}
