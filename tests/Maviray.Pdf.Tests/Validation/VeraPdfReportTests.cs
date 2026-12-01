namespace Maviray.Pdf.Tests.Validation;

// Reading veraPDF's XML report, on reports of the shapes 1.28.2 writes. No veraPDF is needed.
public sealed class VeraPdfReportTests
{
    [Fact]
    public void ACompliantReport()
    {
        var report = VeraPdfReport.Parse(Report(
            """
            <validationReport jobEndStatus="normal" profileName="PDF/A-2B validation profile" statement="PDF file is compliant with Validation Profile requirements." isCompliant="true">
              <details passedRules="146" failedRules="0" passedChecks="31691" failedChecks="0"></details>
            </validationReport>
            """));

        Assert.True(report.Compliant);
        Assert.Equal("PDF/A-2B validation profile", report.Profile);
        Assert.Equal(31691, report.PassedChecks);
        Assert.Empty(report.FailedRules);
    }

    [Fact]
    public void TheFailedRulesAreNamed()
    {
        var report = VeraPdfReport.Parse(Report(
            """
            <validationReport jobEndStatus="normal" profileName="PDF/A-2B validation profile" statement="PDF file is not compliant with Validation Profile requirements." isCompliant="false">
              <details passedRules="142" failedRules="2" passedChecks="29003" failedChecks="2534">
                <rule specification="ISO 19005-2:2011" clause="6.6.4" testNumber="1" status="failed" failedChecks="1">
                  <description>The PDF/A version and conformance level of a file shall be specified</description>
                  <check status="failed"><context>root</context></check>
                </rule>
                <rule specification="ISO 19005-2:2011" clause="6.2.4.3" testNumber="2" status="failed" failedChecks="2533">
                  <description>DeviceRGB shall only be used if</description>
                </rule>
              </details>
            </validationReport>
            """));

        Assert.False(report.Compliant);
        Assert.Equal(["6.6.4-1", "6.2.4.3-2"], report.FailedRules);
        Assert.Equal(29003, report.PassedChecks);
    }

    // A rule that is listed as passed isn't a failed one.
    [Fact]
    public void APassedRuleIsNotAFailedOne()
    {
        var report = VeraPdfReport.Parse(Report(
            """
            <validationReport profileName="PDF/A-2B validation profile" isCompliant="true">
              <details passedRules="1" failedRules="0" passedChecks="3" failedChecks="0">
                <rule specification="ISO 19005-2:2011" clause="6.1.2" testNumber="1" status="passed" passedChecks="3" failedChecks="0"/>
              </details>
            </validationReport>
            """));

        Assert.Empty(report.FailedRules);
    }

    [Fact]
    public void AFileVeraPdfCantReadThrowsWithItsMessage()
    {
        var error = Assert.Throws<InvalidDataException>(() => VeraPdfReport.Parse(Report(
            """
            <taskException type="PARSE" isExecuted="true" isSuccess="false">
              <exceptionMessage>Exception: Couldn't parse stream caused by exception: End of file is reached</exceptionMessage>
            </taskException>
            """)));

        Assert.Contains("End of file is reached", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<report><jobs></jobs></report>")]
    [InlineData("<report><jobs><job></job></jobs></report>")]
    [InlineData("")]
    [InlineData("SEVERE: There are no files to process.")]
    public void AnOutputWithoutAReportThrows(string output) =>
        Assert.Throws<InvalidDataException>(() => VeraPdfReport.Parse(output));

    // Nothing checked is nothing proven: a profile that applied to no object of the file.
    [Theory]
    [InlineData(true, 1, "PDF/A-2B validation profile", "", true)]
    [InlineData(true, 0, "PDF/A-2B validation profile", "", false)]
    [InlineData(false, 1, "PDF/A-2B validation profile", "", false)]
    [InlineData(true, 1, "PDF/A-2B validation profile", "6.6.4-1", false)]
    [InlineData(true, 1, "PDF/A-3B validation profile", "", false)]
    public void WhatPasses(bool compliant, int passedChecks, string profile, string failedRule, bool passes) =>
        Assert.Equal(passes, new VeraPdfReport(profile, compliant, passedChecks, failedRule.Length > 0 ? [failedRule] : []).Passes("2b"));

    private static string Report(string content) =>
        $"""
        <?xml version="1.0" encoding="utf-8"?>
        <report>
          <buildInformation><releaseDetails id="core" version="1.28.2"></releaseDetails></buildInformation>
          <jobs><job><item size="51632"><name>a.pdf</name></item>
          {content}
          </job></jobs>
        </report>
        """;
}
