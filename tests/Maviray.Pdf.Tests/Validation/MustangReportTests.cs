namespace Maviray.Pdf.Tests.Validation;

// Reading Mustang's XML report, on reports of the shapes 2.26.0 writes. No Mustang is needed.
public sealed class MustangReportTests
{
    private const string Pdf = "<pdf>ValidationResult [flavour=3b, isCompliant=true]<info><signature>unknown</signature></info><summary status=\"{0}\"/></pdf>";
    private const string Xml = "<xml><info><profile>urn:cen.eu:en16931:2017</profile></info><messages>{1}</messages><summary status=\"{0}\"/></xml>";

    [Fact]
    public void AValidReport()
    {
        var report = MustangReport.Parse(Report("valid", "valid", "valid", "<notice type=\"27\">Business process MUST be provided.</notice>"));

        Assert.Equal(["valid", "valid", "valid"], report.Summaries);
        Assert.Empty(report.Errors);
        Assert.True(report.Passes);
    }

    // Its exit code is 0 when only the PDF's part is invalid, and the whole is called valid.
    [Fact]
    public void AnInvalidPdfPartFails()
    {
        var report = MustangReport.Parse(Report(
            "invalid", "valid", "valid", "<error type=\"12\">XMP Metadata: ConformanceLevel contains invalid value</error>"));

        Assert.Equal(["XMP Metadata: ConformanceLevel contains invalid value"], report.Errors);
        Assert.False(report.Passes);
    }

    [Theory]
    [InlineData("valid", "invalid", "invalid")]
    [InlineData("valid", "invalid", "valid")]
    [InlineData("valid", "valid", "invalid")]
    [InlineData("valid", "valid", "unknown")]
    public void AnyOtherInvalidPartFails(string pdf, string xml, string whole) =>
        Assert.False(MustangReport.Parse(Report(pdf, xml, whole, "")).Passes);

    [Fact]
    public void ErrorsExceptionsAndWarningsAreNamed() => Assert.Equal(
        ["one", "two", "three"],
        MustangReport.Parse(Report(
            "valid", "invalid", "invalid", "<error type=\"4\">one</error><exception type=\"18\">two</exception><warning type=\"7\">three</warning><notice>four</notice>")).Errors);

    // Without an XML it can take out, or a PDF it can read, Mustang writes fewer summaries. It never writes more.
    [Theory]
    [InlineData("<validation><pdf><summary status=\"valid\"/></pdf><xml><summary status=\"valid\"/></xml><xml><summary status=\"valid\"/></xml><summary status=\"valid\"/></validation>")]
    [InlineData("<validation><pdf><summary status=\"valid\"/></pdf><messages><error type=\"17\">XML could not be extracted</error></messages><summary status=\"valid\"/></validation>")]
    [InlineData("<validation><messages><error type=\"5\">File too small</error></messages><summary status=\"valid\"/></validation>")]
    [InlineData("<validation></validation>")]
    public void AnyOtherNumberOfSummariesFails(string xml) => Assert.False(MustangReport.Parse(xml).Passes);

    [Theory]
    [InlineData("")]
    [InlineData("Error: Unable to access jarfile")]
    [InlineData("<validation>")]
    public void AnOutputWithoutAReportThrows(string output) =>
        Assert.Throws<InvalidDataException>(() => MustangReport.Parse(output));

    private static string Report(string pdf, string xml, string whole, string messages) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n\n<validation filename=\"a.pdf\" datetime=\"2026-12-01 10:25:16\">"
        + string.Format(System.Globalization.CultureInfo.InvariantCulture, Pdf, pdf)
        + string.Format(System.Globalization.CultureInfo.InvariantCulture, Xml, xml, messages)
        + $"<messages></messages><summary status=\"{whole}\"/></validation>\n\r\n";
}
