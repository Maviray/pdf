using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;
using Xunit.Sdk;

namespace Maviray.Pdf.Tests.Invoice;

// The comparison of the e-invoice with the plain invoice (E-10) can fail. The gate can't prove that, because there the two
// are the same.
public sealed class EInvoiceComparisonTests
{
    private static readonly Lazy<byte[]> Plain = new(() => Write(InvoiceSample.Create(45)));
    private static readonly Lazy<byte[]> EInvoice = new(() => Write(InvoiceSample.Create(45), InvoiceCii.Write(InvoiceSample.Create(45))));

    [Fact]
    public void TheSameInvoicePasses()
    {
        EInvoiceComparison.CheckPages(Save(Plain.Value, "-plain"), Save(EInvoice.Value, "-e-invoice"));
        EInvoiceComparison.CheckFile(Plain.Value, EInvoice.Value);
    }

    // Whichever of the two is wrong, and whichever of its pages.
    [Theory]
    [InlineData(1)]
    [InlineData(45)]
    public void AnotherPageFails(int position)
    {
        var sample = InvoiceSample.Create(45);
        var other = sample with { Items = [.. sample.Items.Select(item => item.Position == position ? item with { Unit = "Tag" } : item)] };
        var (plain, invoice) = (Write(other), Write(other, InvoiceCii.Write(other)));
        var (plainPath, path) = (Save(plain, $"-{position}-plain"), Save(invoice, $"-{position}-e-invoice"));
        var (samplePlain, sampleInvoice) = (Save(Plain.Value, $"-{position}-sample-plain"), Save(EInvoice.Value, $"-{position}-sample"));

        Fails("isn't the plain invoice's", () => EInvoiceComparison.CheckPages(plainPath, sampleInvoice));
        Fails("isn't the plain invoice's", () => EInvoiceComparison.CheckPages(samplePlain, path));
        Fails("", () => EInvoiceComparison.CheckFile(plain, EInvoice.Value));
        Fails("", () => EInvoiceComparison.CheckFile(Plain.Value, invoice));
    }

    [Fact]
    public void AnotherNumberOfPagesFails()
    {
        // The same pages, but for the last one.
        static byte[] Make(int pages) => Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(new FontRegistry().RegisterNotoSans()));
            for (var n = 1; n <= pages; n++)
            {
                var text = $"Seite {n}";
                document.Page(page => page.Content().Text(text));
            }
        }).ToBytes();
        var (two, three) = (Save(Make(2), "-2"), Save(Make(3), "-3"));

        Fails("Assert.Equal() Failure: Values differ", () => EInvoiceComparison.CheckPages(two, three));
        Fails("Assert.Equal() Failure: Values differ", () => EInvoiceComparison.CheckPages(three, two));
    }

    // A file compared with itself, under its own name or another, says nothing.
    [Fact]
    public void AFileComparedWithItselfFails()
    {
        var path = Save(EInvoice.Value, "-e-invoice");

        Fails("with itself", () => EInvoiceComparison.CheckPages(path, path));
        var copy = Save(EInvoice.Value, "-copy");
        Fails("with itself", () => EInvoiceComparison.CheckPages(copy, path));
        Fails("with itself", () => EInvoiceComparison.CheckFile(EInvoice.Value, EInvoice.Value));
        Fails("with itself", () => EInvoiceComparison.CheckFile(EInvoice.Value, [.. EInvoice.Value]));
    }

    // A comparison of pages that all look alike couldn't tell them apart.
    [Fact]
    public void PagesThatLookAlikeFail()
    {
        var plain = Document.Create(document => Blank(document)).ToBytes();
        var other = Document.Create(document => Blank(document.Metadata(metadata => metadata.Title("a")))).ToBytes();

        var (plainPath, path) = (Save(plain, "-plain"), Save(other, "-other"));

        Fails("can't be told from the next one", () => EInvoiceComparison.CheckPages(plainPath, path));

        static void Blank(DocumentBuilder document) => document.Page(page => page.Content().PageBreak());
    }

    // Faults that no pixel shows, in the e-invoice alone and in the plain invoice alone.
    [Theory]
    [InlineData("a crop box", @"/Type /Page /", "/Type /Page /CropBox [0 0 300 400] /")]
    [InlineData("a user unit", @"/Type /Page /", "/Type /Page /UserUnit 2 /")]
    [InlineData("a font", @"/Type /Font ", "/Type /Font /A 1 ")]
    [InlineData("the page tree", @"/Type /Pages ", "/Type /Pages /A 1 ")]
    [InlineData("the author in the info", @"/Author \([^)]*\)", "")]
    [InlineData("the title in the info", @"/Title \([^)]*\)", "/Title (a)")]
    [InlineData("the date in the info", @"/CreationDate \([^)]*\)", "")]
    [InlineData("no info", @" /Info \d+ 0 R", "")]
    [InlineData("another entry of the trailer", @"(?<=trailer\n)<<", "<</A 1 ")]
    [InlineData("the title in the metadata", @"<dc:title>.*?</dc:title>", "")]
    [InlineData("the author in the metadata", @"<dc:creator>.*?</dc:creator>", "")]
    [InlineData("the language in the metadata", @"<dc:language>.*?</dc:language>", "")]
    [InlineData("the date in the metadata", @"<xmp:CreateDate>.*?</xmp:CreateDate>", "")]
    [InlineData("the producer in the metadata", @"<pdf:Producer>.*?</pdf:Producer>", "<pdf:Producer>a</pdf:Producer>")]
    [InlineData("the language", @" /Lang \([^)]*\)", "")]
    [InlineData("the viewer preferences", @" /ViewerPreferences <<[^>]*>>", "")]
    [InlineData("full screen", @"/Type /Catalog ", "/Type /Catalog /PageMode /FullScreen ")]
    [InlineData("an action", @"/Type /Catalog ", "/Type /Catalog /OpenAction [3 0 R /Fit] ")]
    [InlineData("the header", @"%PDF-1\.7", "%PDF-1.4")]
    public void ADifferenceThatNoPixelShowsFails(string what, string pattern, string replacement)
    {
        Assert.NotEmpty(what);

        var (plain, eInvoice) = (Replace(Plain.Value, pattern, replacement), Replace(EInvoice.Value, pattern, replacement));

        Fails("", () => EInvoiceComparison.CheckFile(Plain.Value, eInvoice));
        Fails("", () => EInvoiceComparison.CheckFile(plain, EInvoice.Value));
    }

    // What only an e-invoice has must be there, once, and nothing else may be.
    [Theory]
    [InlineData("no identification", @"<rdf:Description rdf:about="""" xmlns:pdfaid=.*?</rdf:Description>", "")]
    [InlineData("no profile", @"<rdf:Description rdf:about="""" xmlns:fx=.*?</rdf:Description>", "")]
    [InlineData("another description", @"</rdf:RDF>", @"<rdf:Description rdf:about="""" xmlns:a=""b""><a:c>d</a:c></rdf:Description></rdf:RDF>")]
    [InlineData("no output intent", @" /OutputIntents \[\d+ 0 R\]", "")]
    [InlineData("no names", @" /Names <<.*?>>>>", "")]
    [InlineData("no associated file", @" /AF \[\d+ 0 R\]", "")]
    [InlineData("two associated files", @" /AF \[(\d+) 0 R\]", " /AF [$1 0 R $1 0 R]")]
    public void AnEInvoiceWithoutItsPartsFails(string what, string pattern, string replacement)
    {
        Assert.NotEmpty(what);
        var eInvoice = Replace(EInvoice.Value, pattern, replacement);

        Fails("", () => EInvoiceComparison.CheckFile(Plain.Value, eInvoice));
    }

    private static void Fails(string message, Action check) =>
        Assert.Contains(message, Assert.ThrowsAny<XunitException>(check).Message, StringComparison.Ordinal);

    // The first match, or every one in the metadata. The offsets of the cross-reference table are wrong then, and nothing
    // here reads them.
    private static byte[] Replace(byte[] file, string pattern, string replacement)
    {
        var text = Encoding.Latin1.GetString(file);
        var changed = new Regex(pattern, RegexOptions.Singleline).Replace(text, replacement, 1);
        Assert.NotEqual(text, changed);
        return Encoding.Latin1.GetBytes(changed);
    }

    private static byte[] Write(InvoiceData invoice, byte[]? xml = null) =>
        InvoiceDocument.Create(invoice, new FontRegistry().RegisterNotoSans(), xml).ToBytes();

    private static string Save(byte[] pdf, string suffix, [CallerMemberName] string name = "") => GeneratedFiles.SaveAs(pdf, ".pdf", name: name + suffix);
}
