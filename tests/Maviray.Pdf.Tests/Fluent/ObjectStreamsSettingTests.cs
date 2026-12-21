using System.Text;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;

namespace Maviray.Pdf.Tests.Fluent;

/// <summary>The setting that writes a document with object streams (spec NA-01, OS-01, OS-02).</summary>
public sealed class ObjectStreamsSettingTests
{
    internal const string Paragraph = "Every object that isn't a stream goes into an object stream, and a cross-reference stream indexes the file.";

    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")))
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Bold")));

    private static readonly byte[] Png = new TestPngBuilder(4, 4, 2, 8)
        .Pixels([.. Enumerable.Range(0, 48).Select(i => (ushort)(i * 5))])
        .Build();

    [Fact]
    public void ObjectStreamsAreOffUnlessSet()
    {
        var plain = Sample(_ => { }).ToBytes();
        var text = Encoding.Latin1.GetString(plain);

        Assert.Contains("\nxref\n", text, StringComparison.Ordinal);
        Assert.Contains("\ntrailer\n", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/ObjStm", text, StringComparison.Ordinal);
        Assert.Equal(plain, Sample(settings => settings.ObjectStreams(false)).ToBytes());
    }

    // Every object at the top level is a stream, and the rest are in object streams (OS-01).
    [Fact]
    public void ObjectStreamsPackADocument()
    {
        var bytes = Sample(settings => settings.ObjectStreams()).ToBytes();
        Qpdf.Check(GeneratedFiles.Save(bytes));
        var file = ObjectStreamFile.Parse(bytes);

        var topLevel = Enumerable.Range(1, file.Entries.Count - 1).Where(number => file.Entries[number].Type == 1).ToList();
        Assert.All(topLevel, number => Assert.Contains(">>\nstream\n", file.ObjectText(number), StringComparison.Ordinal));
        Assert.Contains(file.Entries, entry => entry.Type == 2);
        Assert.All(file.Entries.Skip(1), entry => Assert.InRange(entry.Type, 1, 2));
    }

    [Fact]
    public void TheLastCallWins()
    {
        var plain = Sample(_ => { }).ToBytes();

        Assert.Equal(plain, Sample(settings => settings.ObjectStreams().ObjectStreams(false)).ToBytes());
    }

    [Fact]
    public void ADeterministicDocumentWithObjectStreamsIsTheSameEveryTime()
    {
        var first = Sample(settings => settings.ObjectStreams()).ToBytes();
        var second = Sample(settings => settings.ObjectStreams()).ToBytes();

        Assert.Contains("/Type /ObjStm", Encoding.Latin1.GetString(first), StringComparison.Ordinal);
        Assert.Equal(first, second);
    }

    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2b")]
    [InlineData(PdfConformance.PdfA3b, "3b")]
    public void PdfAWithObjectStreamsPassesVeraPdf(PdfConformance conformance, string flavour)
    {
        var path = GeneratedFiles.SaveAs(Sample(settings => settings.ObjectStreams().Conformance(conformance)).ToBytes(), $"-{flavour}.pdf");

        VeraPdf.Check(path, flavour);
        Qpdf.Check(path);
    }

    /// <summary>A one-page document of a heading, a paragraph and a PNG, deterministic, with the settings given.</summary>
    internal static Document Sample(Action<SettingsBuilder> configure, string paragraph = Paragraph) => Document.Create(document =>
    {
        document.Settings(settings =>
        {
            settings.Fonts(Fonts).Deterministic();
            configure(settings);
        });
        document.Page(page =>
        {
            page.Margin(2, Unit.Centimetre);
            page.Content().Column(column =>
            {
                column.Item().Text("Object streams").FontSize(20).Bold();
                column.Item().Text(paragraph);
                column.Item().Width(48).Image(Png);
            });
        });
    });
}
