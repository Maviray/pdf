using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Invoice;

/// <summary>
/// Compares the driving invoice as an e-invoice with the plain one (E-10). <see cref="CheckPages"/> compares what poppler
/// draws, and <see cref="CheckFile"/> what no pixel at 72 dpi shows, such as a crop box, text that isn't drawn, and the
/// document's properties. It reads the files as our writer writes them, in its uncompressed parts.
/// </summary>
internal static class EInvoiceComparison
{
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";

    /// <summary>Fails the test unless every page is the plain invoice's, pixel for pixel, and no page is like the next.</summary>
    public static void CheckPages(string plainPath, string path)
    {
        CheckDifferent(File.ReadAllBytes(plainPath), File.ReadAllBytes(path));
        var expected = Poppler.Render(plainPath);
        var actual = Poppler.Render(path);
        Assert.Equal(expected.Count, actual.Count);
        for (var n = 0; n < expected.Count; n++)
        {
            Assert.True(actual[n].IsSameAs(expected[n]), $"Page {n + 1} isn't the plain invoice's.");
            Assert.False(actual[n].IsSameAs(expected[(n + 1) % expected.Count]), $"Page {n + 1} can't be told from the next one.");
        }
    }

    /// <summary>
    /// Fails the test unless the two files are the same but for what an e-invoice adds: the pages, their content and fonts
    /// and the page tree byte for byte, the Info dictionary, the metadata, the catalog and the trailer.
    /// </summary>
    public static void CheckFile(byte[] plain, byte[] eInvoice)
    {
        CheckDifferent(plain, eInvoice);
        var (expected, actual) = (Encoding.Latin1.GetString(plain), Encoding.Latin1.GetString(eInvoice));

        Assert.Equal(BeforeMetadata(expected), BeforeMetadata(actual));
        Assert.Equal(Info(expected), Info(actual));
        Assert.Equal(Trailer(expected), Trailer(actual));

        var catalog = Catalog(actual);
        foreach (var added in new[] { @" /OutputIntents \[\d+ 0 R\]", @" /Names <</EmbeddedFiles <</Names \[\(factur-x\.xml\) \d+ 0 R\]>>>>", @" /AF \[\d+ 0 R\]" })
        {
            Assert.Single(Regex.Matches(catalog, added));
            catalog = Regex.Replace(catalog, added, "");
        }

        Assert.Equal(Catalog(expected), catalog);

        var (plainProperties, properties) = (Properties(expected), Properties(actual));
        Assert.Equal(["pdfaid", "fx", "pdfaExtension"], properties.Where(property => !plainProperties.ContainsKey(property.Key)).Select(property => property.Key));
        Assert.All(plainProperties, property => Assert.Equal(property.Value, properties.GetValueOrDefault(property.Key)));
    }

    private static void CheckDifferent(byte[] plain, byte[] eInvoice) =>
        Assert.False(plain.AsSpan().SequenceEqual(eInvoice), "A file is compared with itself.");

    // The header, the pages with their content and fonts, and the page tree, up to the metadata's length.
    private static string BeforeMetadata(string file)
    {
        var before = file[..Math.Max(0, file.IndexOf("<</Type /Metadata ", StringComparison.Ordinal))];
        Assert.Contains("/Type /Page ", before, StringComparison.Ordinal);
        Assert.Contains("/Type /Pages ", before, StringComparison.Ordinal);
        Assert.Contains("/Type /Font ", before, StringComparison.Ordinal);
        return before;
    }

    private static string Catalog(string file) => Assert.Single(Regex.Matches(file, "<</Type /Catalog [^\n]*\n")).Value;

    // Without the numbers and the hash, which differ.
    private static string Trailer(string file) =>
        Regex.Replace(Assert.Single(Regex.Matches(file, "(?<=\ntrailer\n)<<[^\n]*\n")).Value, "<[0-9A-F]+>|[0-9]+", "#");

    private static string Info(string file)
    {
        var number = Assert.Single(Regex.Matches(file, @"(?<=/Info )\d+(?= 0 R)")).Value;
        return Assert.Single(Regex.Matches(file, $"(?<=\n{number} 0 obj\n)<<[^\n]*\n")).Value;
    }

    // Each description of the metadata, by the prefix it declares for its properties, in the order of the file.
    private static Dictionary<string, string> Properties(string file)
    {
        var packet = Assert.Single(Regex.Matches(file, "<x:xmpmeta .*?</x:xmpmeta>", RegexOptions.Singleline)).Value;
        return XDocument.Parse(Encoding.UTF8.GetString(Encoding.Latin1.GetBytes(packet))).Descendants(Rdf + "RDF").Single().Elements()
            .ToDictionary(
                description => description.Attributes().First(attribute => attribute.IsNamespaceDeclaration).Name.LocalName,
                description => description.ToString(SaveOptions.DisableFormatting),
                StringComparer.Ordinal);
    }
}
