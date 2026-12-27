using System.Globalization;
using System.Text;
using Maviray.Pdf.Tests.Fonts;
using Maviray.Pdf.Tests.Imaging;

namespace Maviray.Pdf.Tests.Fluent;

// The conformance setting and what PDF/A refuses (E-01, E-04, E-08), through the public API. No tool is needed:
// ConformanceVeraPdfTests checks what it accepts.
public sealed class ConformanceTests
{
    private const string Chinese = "中"; // U+4E2D, which Noto Sans doesn't have

    private static readonly FontRegistry Fonts = new FontRegistry()
        .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")));

    // A space, A, B and the digit 1, and nothing else.
    private static readonly FontRegistry OneDigit = new FontRegistry()
        .Register("Test Font", new TestFontBuilder().Map('1', 2).Build());

    public static TheoryData<PdfConformance> Conforming => new() { PdfConformance.PdfA2b, PdfConformance.PdfA3b };

    [Theory]
    [InlineData(PdfConformance.PdfA2b, "PDF/A-2b")]
    [InlineData(PdfConformance.PdfA3b, "PDF/A-3b")]
    public void PdfARefusesACmykJpeg(PdfConformance conformance, string name)
    {
        var cmyk = new TestJpegBuilder().Adobe().Tables().Frame(48, 32, 4).Scan(1).End().Build();
        var output = new MemoryStream();
        var document = Document.Create(d =>
        {
            d.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            d.Page(page => page.Content().Image(cmyk));
        });

        var error = Assert.Throws<InvalidOperationException>(() => document.Save(output));

        Assert.Equal(
            $"{name} doesn't allow the CMYK JPEG of 48 \u00D7 32 pixels: it has no usable colour profile, and PDF/A needs its colours to match the document's sRGB profile or a profile of their own. Convert the image to RGB, give it a colour profile, or leave the conformance unset.",
            error.Message);
        Assert.Equal(0, output.Length); // refused before anything is written (E-08)
    }

    // IC-04: a colour profile that can't be used is as none, and the message says why it is ignored (P4.2 review,
    // minor 2).
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "PDF/A-2b")]
    [InlineData(PdfConformance.PdfA3b, "PDF/A-3b")]
    public void ACmykJpegWithoutAUsableProfileIsRefused(PdfConformance conformance, string name)
    {
        var plain = new TestJpegBuilder().Adobe().Tables().Frame(48, 32, 4).Scan(1).End().Build();
        var cmyk = ProfiledImages.Jpeg(plain, TestProfiles.DisplayP3V4);
        var output = new MemoryStream();
        var document = Document.Create(d =>
        {
            d.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            d.Page(page => page.Content().Image(cmyk));
        });

        var error = Assert.Throws<InvalidOperationException>(() => document.Save(output));

        Assert.Equal(
            $"{name} doesn't allow the CMYK JPEG of 48 \u00D7 32 pixels: it has no usable colour profile, and PDF/A needs its colours to match the document's sRGB profile or a profile of their own. The colour profile it carries is ignored: the profile is for RGB colours, and the image's are CMYK. Convert the image to RGB, give it a colour profile, or leave the conformance unset.",
            error.Message);
        Assert.Equal(0, output.Length); // refused before anything is written (E-08)
    }

    // A CMYK profile without A2B0 can't draw its colours (spec IC-06), so the JPEG has no usable profile.
    [Theory]
    [InlineData(PdfConformance.PdfA2b, "PDF/A-2b")]
    [InlineData(PdfConformance.PdfA3b, "PDF/A-3b")]
    public void ACmykJpegWhoseProfileHasNoA2B0IsRefused(PdfConformance conformance, string name)
    {
        var plain = new TestJpegBuilder().Adobe().Tables().Frame(48, 32, 4).Scan(1).End().Build();
        var cmyk = ProfiledImages.Jpeg(plain, TestProfiles.RenameTag(TestProfiles.Cmyk, "A2B0", "A2B1"));
        var output = new MemoryStream();
        var document = Document.Create(d =>
        {
            d.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
            d.Page(page => page.Content().Image(cmyk));
        });

        var error = Assert.Throws<InvalidOperationException>(() => document.Save(output));

        Assert.Equal(
            $"{name} doesn't allow the CMYK JPEG of 48 \u00D7 32 pixels: it has no usable colour profile, and PDF/A needs its colours to match the document's sRGB profile or a profile of their own. The colour profile it carries is ignored: the profile has no 'A2B0' tag to draw its colours. Convert the image to RGB, give it a colour profile, or leave the conformance unset.",
            error.Message);
        Assert.Equal(0, output.Length);
    }

    [Theory]
    [MemberData(nameof(Conforming))]
    public void PdfAAcceptsGreyAndRgbJpegs(PdfConformance conformance)
    {
        foreach (var components in new[] { 1, 3 })
        {
            var jpeg = new TestJpegBuilder().Jfif().Tables().Frame(48, 32, components).Scan(1).End().Build();
            _ = Document.Create(d =>
            {
                d.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
                d.Page(page => page.Content().Image(jpeg));
            }).ToBytes();
        }
    }

    [Theory]
    [InlineData(PdfConformance.PdfA2b, "2")]
    [InlineData(PdfConformance.PdfA3b, "3")]
    public void TheConformanceIsWritten(PdfConformance conformance, string part)
    {
        var text = Latin1(Text("Hallo", conformance).ToBytes());

        Assert.Contains($"<pdfaid:part>{part}</pdfaid:part><pdfaid:conformance>B</pdfaid:conformance>", text, StringComparison.Ordinal);
        Assert.Contains("/OutputIntents [", text, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutAConformanceNothingIsWritten()
    {
        var none = Latin1(Text("Hallo", PdfConformance.None).ToBytes());
        var unset = Latin1(Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts));
            document.Page(page => page.Content().Text("Hallo"));
        }).ToBytes());

        foreach (var text in new[] { none, unset })
        {
            Assert.DoesNotContain("pdfaid", text, StringComparison.Ordinal);
            Assert.DoesNotContain("/OutputIntents", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheLastConformanceCounts()
    {
        var bytes = Document.Create(document =>
        {
            document.Settings(settings => settings.Conformance(PdfConformance.PdfA2b));
            document.Settings(settings => settings.Conformance(PdfConformance.None));
            document.Page(_ => { });
        }).ToBytes();

        Assert.DoesNotContain("pdfaid", Latin1(bytes), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void AnUndefinedConformanceThrows(int value) =>
        Assert.Equal("conformance", Assert.Throws<ArgumentOutOfRangeException>(() =>
            Document.Create(document => document.Settings(settings => settings.Conformance((PdfConformance)value))).ToBytes()).ParamName);

    [Theory]
    [InlineData(2.99999, 100, "Page set 1 is 2.99999 points wide, and PDF/A allows 3 to 14,400.")]
    [InlineData(14400.01, 100, "Page set 1 is 14400.01 points wide, and PDF/A allows 3 to 14,400.")]
    [InlineData(100, 2.99999, "Page set 1 is 2.99999 points high, and PDF/A allows 3 to 14,400.")]
    [InlineData(100, 14400.01, "Page set 1 is 14400.01 points high, and PDF/A allows 3 to 14,400.")]
    public void APageSideOutsideTheLimitsThrows(double width, double height, string message)
    {
        Document Make(PdfConformance conformance) => Document.Create(document =>
        {
            document.Settings(settings => settings.Conformance(conformance));
            document.Page(page => page.Size(width, height));
        });

        AssertRefused(Make, message);
    }

    [Fact]
    public void ASideOfALaterPageSetThrows()
    {
        static Document Make(PdfConformance conformance) => Document.Create(document =>
        {
            document.Settings(settings => settings.Conformance(conformance));
            document.Page(page => page.Size(PageSize.A4));
            document.Page(page => page.Size(14401, 14402));
        });

        AssertRefused(Make, "Page set 2 is 14401 points wide, and PDF/A allows 3 to 14,400.");
    }

    [Theory]
    [MemberData(nameof(Conforming))]
    public void PageSidesAtTheLimitsAreAllowed(PdfConformance conformance) => Assert.NotEmpty(Document.Create(document =>
    {
        document.Settings(settings => settings.Conformance(conformance));
        document.Page(page => page.Size(3, 3));
        document.Page(page => page.Size(14400, 14400));
        document.Page(page => page.Size(3, 14400));
    }).ToBytes());

    [Theory]
    [InlineData("Title")]
    [InlineData("Author")]
    [InlineData("Subject")]
    [InlineData("Keywords")]
    [InlineData("Creator")]
    public void ATextLongerThanAPdfStringThrows(string property)
    {
        var message = $"The metadata's {property} is 32768 bytes long as a PDF string, and PDF/A allows 32,767.";

        AssertRefused(conformance => Metadata(property, new string('a', 32768), conformance), message);

        // As UTF-16: two bytes for the mark, and two for each of 16,383 letters.
        AssertRefused(conformance => Metadata(property, new string('a', 16382) + "é", conformance), message);

        // A control character is written as U+FFFD, which makes an ASCII text UTF-16.
        AssertRefused(conformance => Metadata(property, new string('a', 16382) + (char)1, conformance), message);
    }

    [Theory]
    [InlineData("Title")]
    [InlineData("Author")]
    [InlineData("Subject")]
    [InlineData("Keywords")]
    [InlineData("Creator")]
    public void ATextAsLongAsAPdfStringIsAllowed(string property)
    {
        Assert.NotEmpty(Metadata(property, new string('a', 32767), PdfConformance.PdfA2b).ToBytes());
        Assert.NotEmpty(Metadata(property, new string('a', 16381) + "é", PdfConformance.PdfA2b).ToBytes());
    }

    [Fact]
    public void ALanguageTagLongerThanAPdfStringThrows()
    {
        var tag = string.Join('-', Enumerable.Repeat("abcdefgh", 4000));

        AssertRefused(
            conformance => Metadata("Language", tag, conformance),
            "The metadata's Language is 35999 bytes long as a PDF string, and PDF/A allows 32,767.");
    }

    // PDF/A-2 allows only attachments that are PDF/A themselves, which the library can't check.
    [Fact]
    public void AnAttachmentInPdfA2bThrows()
    {
        static Document Make(PdfConformance conformance) => Document.Create(document =>
        {
            document.Settings(settings => settings.Conformance(conformance));
            document.Attachment("a.xml", "<a/>"u8.ToArray()).Attachment("b.xml", "<b/>"u8.ToArray());
            document.Page(_ => { });
        });
        using var stream = new MemoryStream();

        var error = Assert.Throws<InvalidOperationException>(() => Make(PdfConformance.PdfA2b).Save(stream));

        Assert.Equal(
            "PDF/A-2b doesn't allow the attachment 'a.xml'. Make the document PDF/A-3b, or leave the attachment out.",
            error.Message);
        Assert.Equal(0, stream.Length);
        Assert.NotEmpty(Make(PdfConformance.PdfA3b).ToBytes());
        Assert.NotEmpty(Make(PdfConformance.None).ToBytes());
    }

    [Fact]
    public void ASingleAttachmentInPdfA2bThrows()
    {
        var document = Document.Create(builder =>
        {
            builder.Settings(settings => settings.Conformance(PdfConformance.PdfA2b));
            builder.Attachment("a.xml", "<a/>"u8.ToArray());
            builder.Page(_ => { });
        });

        Assert.StartsWith("PDF/A-2b doesn't allow the attachment 'a.xml'.", Assert.Throws<InvalidOperationException>(document.ToBytes).Message, StringComparison.Ordinal);
    }

    // A diagnostic's handler runs while the document is written, after everything was checked. What it attaches then must
    // not reach the file.
    [Theory]
    [InlineData(PdfConformance.None)]
    [InlineData(PdfConformance.PdfA2b)]
    [InlineData(PdfConformance.PdfA3b)]
    public void AnAttachmentAddedWhileSavingIsntWritten(PdfConformance conformance)
    {
        var late = 0;

        var bytes = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance).OnDiagnostic(_ =>
            {
                late++;
                document.Attachment($"late{late}.txt", "late"u8.ToArray());
            }));
            document.Page(page => page.Content().Text("Hallo").Bold());
        }).ToBytes();

        Assert.Equal(1, late);
        Assert.DoesNotContain("/Filespec", Latin1(bytes), StringComparison.Ordinal);
    }

    // ISO 32000-2 asks for the date of a file that is associated with the document. veraPDF doesn't look at it.
    [Fact]
    public void AnAttachmentWithoutADateThrowsInPdfA3b()
    {
        static Document Make(PdfConformance conformance, bool deterministic, bool created, bool modified) => Document.Create(document =>
        {
            var date = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
            document.Settings(settings => settings.Conformance(conformance).Deterministic(deterministic));
            document.Metadata(metadata => _ = created ? metadata.CreationDate(date) : metadata);
            document.Attachment("a.xml", "<a/>"u8.ToArray(), file => file.ModificationDate(date));
            document.Attachment("b.xml", "<b/>"u8.ToArray(), file => _ = modified ? file.ModificationDate(date) : file);
            document.Page(_ => { });
        });
        using var stream = new MemoryStream();

        var error = Assert.Throws<InvalidOperationException>(() =>
            Make(PdfConformance.PdfA3b, deterministic: true, created: false, modified: false).Save(stream));

        Assert.Equal(
            "PDF/A-3b needs a date for the attachment 'b.xml'. Set its ModificationDate, or the metadata's CreationDate.",
            error.Message);
        Assert.Equal(0, stream.Length);
        Assert.StartsWith(
            "PDF/A-3b needs a date for the attachment 'only.xml'.",
            Assert.Throws<InvalidOperationException>(Document.Create(document =>
            {
                document.Settings(settings => settings.Conformance(PdfConformance.PdfA3b).Deterministic());
                document.Attachment("only.xml", "<a/>"u8.ToArray());
                document.Page(_ => { });
            }).ToBytes).Message,
            StringComparison.Ordinal);
        Assert.NotEmpty(Make(PdfConformance.PdfA3b, deterministic: true, created: true, modified: false).ToBytes());
        Assert.NotEmpty(Make(PdfConformance.PdfA3b, deterministic: true, created: false, modified: true).ToBytes());
        Assert.NotEmpty(Make(PdfConformance.PdfA3b, deterministic: false, created: false, modified: false).ToBytes());
        Assert.NotEmpty(Make(PdfConformance.None, deterministic: true, created: false, modified: false).ToBytes());
    }

    [Fact]
    public void ADescriptionLongerThanAPdfStringThrows()
    {
        static Document Make(string description, PdfConformance conformance) => Document.Create(document =>
        {
            document.Settings(settings => settings.Conformance(conformance));
            document.Attachment("a.xml", "<a/>"u8.ToArray());
            document.Attachment("b.xml", "<b/>"u8.ToArray(), file => file.Description(description));
            document.Page(_ => { });
        });

        foreach (var description in new[] { new string('a', 32768), new string('a', 16382) + "é" })
        {
            using var stream = new MemoryStream();
            var error = Assert.Throws<InvalidOperationException>(() => Make(description, PdfConformance.PdfA3b).Save(stream));
            Assert.Equal(
                "The description of the attachment 'b.xml' is 32768 bytes long as a PDF string, and PDF/A allows 32,767.",
                error.Message);
            Assert.Equal(0, stream.Length);
            Assert.NotEmpty(Make(description, PdfConformance.None).ToBytes());
        }

        Assert.NotEmpty(Make(new string('a', 32767), PdfConformance.PdfA3b).ToBytes());
        Assert.NotEmpty(Make(new string('a', 16381) + "é", PdfConformance.PdfA3b).ToBytes());
    }

    [Theory]
    [MemberData(nameof(Conforming))]
    public void AMissingCharacterThrows(PdfConformance conformance)
    {
        var seen = new List<Diagnostic>();
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance).OnDiagnostic(seen.Add));
            document.Page(page => page.Content().Text("Hallo " + Chinese));
        });

        var error = Assert.Throws<LayoutException>(document.ToBytes);

        Assert.Equal(
            "Page 1 > Content > Text: NotoSans-Regular has no glyph for U+4E2D, and PDF/A doesn't allow .notdef in its place. "
            + "Use a font that has it.",
            error.Message);
        Assert.Equal("Page 1 > Content > Text", error.ElementPath);
        Assert.Equal((PageSize.A4.Width, PageSize.A4.Height), (error.AvailableWidth, error.AvailableHeight));
        Assert.Empty(seen);
    }

    // Outside the basic plane, and the first of several.
    [Fact]
    public void TheFirstMissingCharacterIsNamed()
    {
        var error = Assert.Throws<LayoutException>(Text("ab" + char.ConvertFromUtf32(0x1F600) + Chinese, PdfConformance.PdfA2b).ToBytes);

        Assert.Contains("no glyph for U+1F600,", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFontOfTheCharactersSpanIsNamed()
    {
        var fonts = new FontRegistry()
            .Register("Test Font", new TestFontBuilder().Build())
            .Register("Noto Sans", File.ReadAllBytes(TestFonts.NotoSansPath("Regular")));

        var error = Assert.Throws<LayoutException>(Conforming2b(fonts, page => page.Content().Text(text =>
        {
            text.Span("AB ").FontFamily("Test Font");
            text.Span("Hallo ");
            text.Span(Chinese);
        })).ToBytes);

        Assert.Contains(" NotoSans-Regular has no glyph for U+4E2D,", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AMissingCharacterOnALaterPageThrows()
    {
        var error = Assert.Throws<LayoutException>(Conforming2b(Fonts, page => page.Content().Column(column =>
        {
            for (var i = 1; i <= 200; i++)
            {
                column.Item().Text(i == 200 ? Chinese : "Zeile");
            }
        })).ToBytes);

        Assert.EndsWith("> Content > Column > Item 200 > Text", error.ElementPath, StringComparison.Ordinal);
        Assert.False(error.ElementPath.StartsWith("Page 1 ", StringComparison.Ordinal), error.ElementPath);
    }

    [Fact]
    public void AMissingCharacterInTheFooterThrows()
    {
        var error = Assert.Throws<LayoutException>(Conforming2b(Fonts, page =>
        {
            page.Content().Text("Hallo");
            page.Footer().Text(Chinese);
        }).ToBytes);

        Assert.Equal("Page 1 > Footer > Text", error.ElementPath);
    }

    [Fact]
    public void AMissingCharacterIsNamedOnItsPage()
    {
        var lines = string.Concat(Enumerable.Repeat("Zeile\n", 120)) + Chinese;
        var seen = new List<Diagnostic>();
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(PdfConformance.PdfA2b).OnDiagnostic(seen.Add));
            document.Page(page =>
            {
                page.Size(600, 600); // 50 lines of 12 points
                page.Content().Text(lines).FontSize(12).LineHeight(1);
            });
        });

        var error = Assert.Throws<LayoutException>(document.ToBytes);

        Assert.Equal("Page 3 > Content > Text", error.ElementPath);
        Assert.Empty(seen); // the error replaces the diagnostic, also on the pages before
    }

    // The page number changes the text from page to page: 2 is missing, and is drawn first on page 2.
    [Fact]
    public void AMissingPageNumberDigitThrows()
    {
        var error = Assert.Throws<LayoutException>(NumberedLines(numberEveryLine: true).ToBytes);

        Assert.StartsWith("Page 2 > Content > Text: TestFont-Regular has no glyph for U+0032,", error.Message, StringComparison.Ordinal);
    }

    // On page 2 the text starts with a 2, but that line was drawn on page 1, as a 1.
    [Fact]
    public void AMissingCharacterThatIsntDrawnIsAllowed() => Assert.NotEmpty(NumberedLines(numberEveryLine: false).ToBytes());

    [Fact]
    public void AMissingCharacterLeavesTheFileAtThePath()
    {
        var directory = Directory.CreateTempSubdirectory("maviray-conformance-");
        try
        {
            var path = Path.Combine(directory.FullName, "rechnung.pdf");
            File.WriteAllText(path, "old");

            Assert.Throws<LayoutException>(() => Text(Chinese, PdfConformance.PdfA2b).Save(path));

            Assert.Equal("old", File.ReadAllText(path));
            Assert.Equal(["rechnung.pdf"], directory.GetFiles().Select(file => file.Name));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    // A digit that appears on page 2 only, in the header and in the footer: both draw again on every page.
    [Theory]
    [InlineData("Header")]
    [InlineData("Footer")]
    public void AMissingDigitOnALaterPageOfAHeaderOrFooterThrows(string slot)
    {
        var error = Assert.Throws<LayoutException>(TwoPages((page, text) =>
        {
            var container = slot == "Header" ? page.Header() : page.Footer();
            container.Text(text);
        }, text => text.PageNumber()).ToBytes);

        Assert.StartsWith($"Page 2 > {slot} > Text: TestFont-Regular has no glyph for U+0032,", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Header")]
    [InlineData("Footer")]
    public void AMissingDigitOfThePageCountThrows(string slot)
    {
        var error = Assert.Throws<LayoutException>(TwoPages((page, text) =>
        {
            var container = slot == "Header" ? page.Header() : page.Footer();
            container.Text(text);
        }, text => text.PageCount()).ToBytes);

        Assert.StartsWith($"Page 1 > {slot} > Text: TestFont-Regular has no glyph for U+0032,", error.Message, StringComparison.Ordinal);
    }

    // The outline of C is cut short: a viewer would draw nothing for it. Outside PDF/A that is the font's own problem.
    [Theory]
    [InlineData(0x0000)]
    [InlineData(0x0100)]
    public void ADamagedGlyphThrows(ushort fsType)
    {
        var font = new TestFontBuilder().FsType(fsType).RawGlyph(500, [0, 5, 0, 0, 0, 0, 0, 0, 0, 0]).Map('C', 4).Build();
        var fonts = new FontRegistry().Register("Test Font", font);
        Document Make(string text, PdfConformance conformance) => Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(fonts).Conformance(conformance));
            document.Page(page =>
            {
                page.DefaultTextStyle(style => style.FontFamily("Test Font"));
                page.Content().Text(text);
            });
        });

        foreach (var conformance in new[] { PdfConformance.PdfA2b, PdfConformance.PdfA3b })
        {
            var error = Assert.Throws<InvalidDataException>(Make("ABC", conformance).ToBytes);
            Assert.StartsWith("TestFont-Regular: The 'glyf' table holds glyph 4 ", error.Message, StringComparison.Ordinal);
            Assert.EndsWith(" PDF/A needs an undamaged font.", error.Message, StringComparison.Ordinal);
            Assert.NotEmpty(Make("AB", conformance).ToBytes());
        }

        Assert.NotEmpty(Make("ABC", PdfConformance.None).ToBytes());
    }

    [Fact]
    public void ASubstitutedFaceIsStillADiagnostic()
    {
        var seen = new List<Diagnostic>();
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Conformance(PdfConformance.PdfA2b).OnDiagnostic(seen.Add));
            document.Page(page => page.Content().Text("Hallo").Bold());
        });

        Assert.NotEmpty(document.ToBytes());
        Assert.Equal(DiagnosticKind.FontFaceSubstituted, Assert.Single(seen).Kind);
    }

    // Characters that draw nothing: tab, line breaks, soft hyphen, zero-width space and joiner, a variation selector, word
    // joiner, byte-order mark, a control character.
    [Fact]
    public void CharactersThatDrawNothingAreAllowed()
    {
        int[] characters = ['\t', '\n', '\r', 0x00AD, 0x200B, 0x200D, 0xFE0F, 0x2060, 0xFEFF, 0x0001, 0x2028];
        var text = string.Concat(characters.Select(character => "a" + (char)character)) + "a";

        Assert.NotEmpty(Text(text, PdfConformance.PdfA2b).ToBytes());
    }

    [Fact]
    public void NoneRefusesNothing()
    {
        var seen = new List<Diagnostic>();
        var document = Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).OnDiagnostic(seen.Add));
            document.Page(page => page.Content().Text("Hallo " + Chinese));
        });

        Assert.NotEmpty(document.ToBytes());
        Assert.Equal(DiagnosticKind.MissingGlyph, Assert.Single(seen).Kind);
    }

    [Theory]
    [MemberData(nameof(Conforming))]
    public void DeterministicConformingSavesAreIdentical(PdfConformance conformance)
    {
        Document Make() => Document.Create(document =>
        {
            document.Settings(settings => settings.Fonts(Fonts).Deterministic().Conformance(conformance));
            document.Metadata(metadata => metadata.Title("Rechnung").CreationDate(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(1))));
            document.Page(page => page.Content().Text("Hallo"));
        });
        var expected = Make().ToBytes();
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("th-TH");
            Assert.Equal(expected, Make().ToBytes());
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    // P3.19 review, minor 3: PDF/A allows graphics states nested 28 deep (veraPDF's rule 6.1.13-8), and each rounded
    // card below nests one more. The 29th is refused where it is drawn; without a conformance it saves.
    // ConformanceVeraPdfTests checks that 28 pass.
    [Theory]
    [MemberData(nameof(Conforming))]
    public void GraphicsStatesNestedDeeperThanPdfAAllowsThrow(PdfConformance conformance)
    {
        var error = Assert.Throws<InvalidOperationException>(Nested(29, conformance).ToBytes);

        Assert.Equal(
            "PDF/A allows graphics states (q) nested at most 28 deep, and this page nests them deeper. "
            + "Nest fewer transforms, rounded corners or clips.",
            error.Message);
        Assert.NotEmpty(Nested(29, PdfConformance.None).ToBytes());
    }

    // Both parts refuse it with the message, also under a culture that writes numbers differently, before anything is
    // written; without a conformance it saves.
    private static void AssertRefused(Func<PdfConformance, Document> make, string message)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            foreach (var culture in new[] { "", "de-DE" })
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                foreach (var conformance in new[] { PdfConformance.PdfA2b, PdfConformance.PdfA3b })
                {
                    using var stream = new MemoryStream();
                    Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => make(conformance).Save(stream)).Message);
                    Assert.Equal(0, stream.Length);
                }
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }

        Assert.NotEmpty(make(PdfConformance.None).ToBytes());
    }

    private static Document Text(string text, PdfConformance conformance) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
        document.Page(page => page.Content().Text(text));
    });

    private static Document Conforming2b(FontRegistry fonts, Action<PageBuilder> compose) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(fonts).Conformance(PdfConformance.PdfA2b));
        document.Page(compose);
    });

    // One text over two pages of 12 lines each, in a font that has the digit 1 and no other.
    private static Document NumberedLines(bool numberEveryLine) => Conforming2b(OneDigit, page =>
    {
        page.Size(200, 120);
        page.DefaultTextStyle(style => style.FontFamily("Test Font").FontSize(10).LineHeight(1));
        page.Content().Text(text =>
        {
            for (var line = 0; line < 18; line++)
            {
                text.Span("A");
                if (numberEveryLine || line == 0)
                {
                    text.PageNumber();
                }

                text.Span("\n");
            }
        });
    });

    // Two pages of text in the font with the one digit, and a header or footer.
    private static Document TwoPages(Action<PageBuilder, Action<TextBuilder>> slot, Action<TextBuilder> number) =>
        Conforming2b(OneDigit, page =>
        {
            page.Size(200, 120);
            page.DefaultTextStyle(style => style.FontFamily("Test Font").FontSize(10).LineHeight(1));
            page.Content().Text(string.Concat(Enumerable.Repeat("A\n", 15)));
            slot(page, text =>
            {
                text.Span("B ");
                number(text);
            });
        });

    private static Document Metadata(string property, string value, PdfConformance conformance) => Document.Create(document =>
    {
        document.Settings(settings => settings.Conformance(conformance));
        document.Metadata(metadata => _ = property switch
        {
            "Title" => metadata.Title(value),
            "Author" => metadata.Author(value),
            "Subject" => metadata.Subject(value),
            "Keywords" => metadata.Keywords(value),
            "Creator" => metadata.Creator(value),
            _ => metadata.Language(value),
        });
        document.Page(_ => { });
    });

    // A text inside rounded cards nested `depth` deep, each clipping its content.
    private static Document Nested(int depth, PdfConformance conformance) => Document.Create(document =>
    {
        document.Settings(settings => settings.Fonts(Fonts).Conformance(conformance));
        document.Page(page =>
        {
            var container = page.Content();
            for (var i = 0; i < depth; i++)
            {
                container = container.CornerRadius(6).Background(Color.FromHex("#EEEEEE")).Padding(4);
            }

            container.Text("Tief");
        });
    });

    private static string Latin1(byte[] file) => Encoding.Latin1.GetString(file);
}
