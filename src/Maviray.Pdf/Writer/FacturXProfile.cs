namespace Maviray.Pdf.Writer;

/// <summary>
/// A profile of Factur-X / ZUGFeRD: how an invoice's XML names it, and what that means for the PDF (spec E-06). The
/// XRECHNUNG and EXTENDED-CTC-FR profiles aren't supported.
/// </summary>
/// <param name="Guideline">The identifier in the XML (BT-24), which is compared exactly.</param>
/// <param name="ConformanceLevel">The profile's name in the XMP metadata.</param>
/// <param name="Relationship">What the XML is to the PDF: another form of the invoice, or only data of it.</param>
internal sealed record FacturXProfile(string Guideline, string ConformanceLevel, AttachmentRelationship Relationship)
{
    /// <summary>The name of the attached XML.</summary>
    public const string FileName = "factur-x.xml";

    /// <summary>Every profile, from the one with the fewest data to the one with the most.</summary>
    public static IReadOnlyList<FacturXProfile> All { get; } =
    [
        new("urn:factur-x.eu:1p0:minimum", "MINIMUM", AttachmentRelationship.Data),
        new("urn:factur-x.eu:1p0:basicwl", "BASIC WL", AttachmentRelationship.Data),
        new("urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic", "BASIC", AttachmentRelationship.Alternative),
        new("urn:cen.eu:en16931:2017", "EN 16931", AttachmentRelationship.Alternative),
        new("urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended", "EXTENDED", AttachmentRelationship.Alternative),
    ];

    /// <summary>The profile of <paramref name="guideline"/>, or null.</summary>
    public static FacturXProfile? Find(string guideline) =>
        All.FirstOrDefault(profile => string.Equals(profile.Guideline, guideline, StringComparison.Ordinal));
}
