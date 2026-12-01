using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.EInvoice;

// The profiles and what each one means for the file, as literals (E-06).
public sealed class FacturXProfileTests
{
    [Fact]
    public void TheFive() => Assert.Equal(
        [
            ("urn:factur-x.eu:1p0:minimum", "MINIMUM", AttachmentRelationship.Data),
            ("urn:factur-x.eu:1p0:basicwl", "BASIC WL", AttachmentRelationship.Data),
            ("urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic", "BASIC", AttachmentRelationship.Alternative),
            ("urn:cen.eu:en16931:2017", "EN 16931", AttachmentRelationship.Alternative),
            ("urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended", "EXTENDED", AttachmentRelationship.Alternative),
        ],
        FacturXProfile.All.Select(profile => (profile.Guideline, profile.ConformanceLevel, profile.Relationship)));

    [Fact]
    public void EachIsFoundByItsGuideline() =>
        Assert.All(FacturXProfile.All, profile => Assert.Same(profile, FacturXProfile.Find(profile.Guideline)));

    [Theory]
    [InlineData("")]
    [InlineData("URN:CEN.EU:EN16931:2017")]
    [InlineData(" urn:cen.eu:en16931:2017")]
    [InlineData("urn:cen.eu:en16931:2017 ")]
    [InlineData("urn:cen.eu:en16931:2017#")]
    [InlineData("urn:cen.eu:en16931")]
    [InlineData("urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0")]
    [InlineData("urn:cen.eu:en16931:2017#conformant#urn.cpro.gouv.fr:1p0:extended-ctc-fr")]
    public void OnlyExactGuidelinesAreFound(string guideline) => Assert.Null(FacturXProfile.Find(guideline));

    [Fact]
    public void TheFileName() => Assert.Equal("factur-x.xml", FacturXProfile.FileName);
}
