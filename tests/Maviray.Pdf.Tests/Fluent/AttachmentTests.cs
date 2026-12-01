using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Validation;
using Maviray.Pdf.Tests.Writer;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Fluent;

// Attachments through the public API (E-01, E-05): their arguments, what is written, and that the bytes come back.
public sealed class AttachmentTests
{
    private static readonly byte[] Hello = "hello"u8.ToArray();

    private static readonly DateTimeOffset Date = new(2026, 11, 24, 9, 0, 0, TimeSpan.FromHours(1));

    public static TheoryData<string> AllowedNames =>
    [
        "a", "a.txt", new string('a', 255), ".htaccess", "...", "a.", " ", "Ağrı – Счёт.pdf", "a (1) [b].txt",
        char.ConvertFromUtf32(0x1F600), new string('a', 253) + char.ConvertFromUtf32(0x1F600), ((char)0xA0).ToString(),
    ];

    [Theory]
    [MemberData(nameof(AllowedNames))]
    public void ANameIsAllowed(string name)
    {
        var expected = $"/UF {Serialized.Of(PdfString.FromText(name))} ";

        Assert.Contains(expected, Latin1(Make(document => document.Attachment(name, Hello)).ToBytes()), StringComparison.Ordinal);
        Assert.Contains(expected, Latin1(Make(document => document.Attachment(name, Hello, _ => { })).ToBytes()), StringComparison.Ordinal);
    }

    // Numbers stand for characters: theory data can't hold half a surrogate pair.
    [Theory]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("a:b")]
    [InlineData("a*b")]
    [InlineData("a?b")]
    [InlineData("a\"b")]
    [InlineData("a<b")]
    [InlineData("a>b")]
    [InlineData("a|b")]
    [InlineData("a", 0)]
    [InlineData("a", 0x1F)]
    [InlineData("a", 0x7F)]
    [InlineData("a", 0x85)]
    [InlineData("a", 0x9F)]
    [InlineData("a", 0xD83D)]
    [InlineData("", 0xD83D, 0x61)]
    [InlineData("a", 0xDE00)]
    [InlineData("a", 0xDE00, 0xD83D)]
    public void ANameIsRefused(string start, params int[] characters)
    {
        var name = start + string.Concat(characters.Select(character => (char)character));

        AssertNameRefused(name);
    }

    [Fact]
    public void ANameOf256CharactersIsRefused()
    {
        AssertNameRefused(new string('a', 256));
        AssertNameRefused(new string('a', 254) + char.ConvertFromUtf32(0x1F600));
    }

    [Theory]
    [InlineData("a.txt", "a.txt")]
    [InlineData("a.txt", "A.TXT")]
    [InlineData("I.txt", "i.txt")]
    [InlineData("Ä.txt", "ä.txt")]
    [InlineData("Счёт.txt", "СЧЁТ.TXT")]
    public void ADuplicateNameThrows(string first, string second)
    {
        void Check(Action<DocumentBuilder> attach)
        {
            var error = Assert.Throws<ArgumentException>(Make(document =>
            {
                document.Attachment(first, Hello);
                attach(document);
            }).ToBytes);
            Assert.Equal("fileName", error.ParamName);
            Assert.StartsWith(
                $"The document already has an attachment named '{second}'. Names are compared without case.",
                error.Message,
                StringComparison.Ordinal);
        }

        InCulture("tr-TR", () =>
        {
            Check(document => document.Attachment(second, Hello));
            Check(document => document.Attachment(second, Hello, _ => { }));
        });
    }

    // Different names, also under a culture where they are the same without case, and in either normalization form.
    [Theory]
    [InlineData("I.txt", "ı.txt")]
    [InlineData("a.txt", "a.txt ")]
    [InlineData("\u00E9.txt", "e\u0301.txt")] // the same é, composed and decomposed
    public void OtherNamesAreNoDuplicates(string first, string second) => InCulture("tr-TR", () =>
        Assert.Equal(2, Regex.Count(Latin1(Make(document => document.Attachment(first, Hello).Attachment(second, Hello)).ToBytes()), "/Type /Filespec")));

    // The callback can attach files of its own, and the name may be taken by then.
    [Fact]
    public void ANestedCallWithTheSameNameThrows() =>
        Assert.Throws<ArgumentException>(Make(document =>
            document.Attachment("a.txt", Hello, _ => document.Attachment("A.txt", Hello))).ToBytes);

    [Fact]
    public void ACallThatFailedCanBeRepeated()
    {
        var bytes = Make(document =>
        {
            Assert.Throws<ArgumentException>(() => document.Attachment("a.txt", Hello, file => file.MimeType("text")));
            document.Attachment("a.txt", Hello, file => file.MimeType("text/plain"));
        }).ToBytes();

        Assert.Contains("/Subtype /text#2Fplain", Latin1(bytes), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("text/xml")]
    [InlineData("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("image/svg+xml")]
    [InlineData("a/b_c-d.e+f")]
    [InlineData("A0/Z9")]
    public void AMimeTypeIsAllowed(string mimeType) => Assert.Contains(
        $"/Subtype /{mimeType.Replace("/", "#2F", StringComparison.Ordinal)} ",
        Latin1(Make(document => document.Attachment("a", Hello, file => file.MimeType(mimeType))).ToBytes()),
        StringComparison.Ordinal);

    [Fact]
    public void AMimeTypeOf127CharactersIsAllowed() =>
        Assert.Contains(
            "/Subtype /text#2F" + new string('a', 122) + " ",
            Latin1(Make(document => document.Attachment("a", Hello, file => file.MimeType("text/" + new string('a', 122)))).ToBytes()),
            StringComparison.Ordinal);

    public static TheoryData<string> RefusedMimeTypes
    {
        get
        {
            var data = new TheoryData<string>
            {
                "", "/", "text", "/xml", "text/", "text/xml/a", "text//xml", "text/xml; charset=utf-8", "text /xml", " text/xml", "text/xml ",
                "text/ä", "text/٣", "text/" + new string('a', 123),
            };
            foreach (var character in "!#$%&'*^`|~,;=@\"\\()<>?[]{}\t\n")
            {
                data.Add("text/a" + character);
                data.Add(character + "a/xml");
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(RefusedMimeTypes))]
    public void AMimeTypeIsRefused(string mimeType)
    {
        var error = Assert.Throws<ArgumentException>(Make(document => document.Attachment("a", Hello, file => file.MimeType(mimeType))).ToBytes);

        Assert.Equal("mimeType", error.ParamName);
        Assert.StartsWith(
            $"'{mimeType}' isn't a MIME type: write two names joined by a slash, such as text/xml, of letters, digits and . + - _, "
            + "with at most 127 characters in all.",
            error.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        void Throws(string parameter, Action<DocumentBuilder> attach) =>
            Assert.Equal(parameter, Assert.Throws<ArgumentNullException>(Make(attach).ToBytes).ParamName);

        Throws("fileName", document => document.Attachment(null!, Hello));
        Throws("fileName", document => document.Attachment(null!, Hello, _ => { }));
        Throws("content", document => document.Attachment("a", null!));
        Throws("content", document => document.Attachment("a", null!, _ => { }));
        Throws("configure", document => document.Attachment("a", Hello, null!));
        Throws("mimeType", document => document.Attachment("a", Hello, file => file.MimeType(null!)));
        Throws("description", document => document.Attachment("a", Hello, file => file.Description(null!)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void AnUndefinedRelationshipThrows(int value) => Assert.Equal(
        "relationship",
        Assert.Throws<ArgumentOutOfRangeException>(
            Make(document => document.Attachment("a", Hello, file => file.Relationship((AttachmentRelationship)value))).ToBytes).ParamName);

    [Fact]
    public void TheDefaults()
    {
        var plain = Latin1(Make(document => document.Attachment("a.txt", Hello)).ToBytes());
        var configured = Latin1(Make(document => document.Attachment("a.txt", Hello, _ => { })).ToBytes());

        foreach (var text in new[] { plain, configured })
        {
            Assert.Contains("/Type /EmbeddedFile /Subtype /application#2Foctet-stream /Params <</Size 5>>", text, StringComparison.Ordinal);
            Assert.Contains("/F (a.txt) /UF (a.txt) /AFRelationship /Unspecified /EF", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EverythingIsWritten()
    {
        var text = Latin1(Make(document => document.Attachment("a.txt", Hello, file => file
            .MimeType("text/plain")
            .Description("Ein Text")
            .Relationship(AttachmentRelationship.Supplement)
            .ModificationDate(Date))).ToBytes());

        Assert.Contains("/Type /EmbeddedFile /Subtype /text#2Fplain /Params <</Size 5 /ModDate (D:20261124090000+01'00')>>", text, StringComparison.Ordinal);
        Assert.Contains("/F (a.txt) /UF (a.txt) /Desc (Ein Text) /AFRelationship /Supplement /EF", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLastCallCounts() => Assert.Contains(
        "/Desc (zwei) /AFRelationship /Data",
        Latin1(Make(document => document.Attachment("a", Hello, file => file
            .Description("eins").Description("zwei").Relationship(AttachmentRelationship.Source).Relationship(AttachmentRelationship.Data))).ToBytes()),
        StringComparison.Ordinal);

    [Fact]
    public void TheDateIsTheDocumentsUnlessSet()
    {
        var created = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);
        static string Text(Action<DocumentBuilder> compose, bool deterministic) => Latin1(Document.Create(document =>
        {
            document.Settings(settings => settings.Deterministic(deterministic));
            compose(document);
            document.Page(_ => { });
        }).ToBytes());

        var withDate = Text(document => document.Metadata(metadata => metadata.CreationDate(created)).Attachment("a", Hello), deterministic: true);
        var without = Text(document => document.Attachment("a", Hello), deterministic: true);
        var fromTheClock = Text(document => document.Attachment("a", Hello), deterministic: false);

        Assert.Contains("/ModDate (D:20250102030405Z)", withDate, StringComparison.Ordinal);
        Assert.DoesNotContain("/ModDate", without, StringComparison.Ordinal);
        var start = fromTheClock.IndexOf("/CreationDate (", StringComparison.Ordinal) + "/CreationDate (".Length;
        var date = fromTheClock[start..fromTheClock.IndexOf(')', start)];
        Assert.Contains($"/ModDate ({date})", fromTheClock, StringComparison.Ordinal);
    }

    // One buffer for several files, as a loop that reads them would use it, and changed afterwards too.
    [Fact]
    public void TheContentIsCopied()
    {
        var path = GeneratedFiles.Save(Make(document =>
        {
            var buffer = "eins!"u8.ToArray();
            document.Attachment("a.txt", buffer);
            "zwei!"u8.CopyTo(buffer);
            document.Attachment("b.txt", buffer, _ => "drei!"u8.CopyTo(buffer));
            "vier!"u8.CopyTo(buffer);
        }).ToBytes());

        Assert.Equal(
            [("a.txt", "eins!"), ("b.txt", "zwei!")],
            EmbeddedFile.ReadAll(path).Select(file => (file.Name, Encoding.ASCII.GetString(file.Content))));
    }

    [Fact]
    public void ACallAfterTheCallbackHasNoEffect()
    {
        AttachmentBuilder? kept = null;

        var text = Latin1(Make(document =>
        {
            document.Attachment("a.txt", Hello, file => kept = file);
            kept!.Description("zu spät").MimeType("text/plain");
        }).ToBytes());

        Assert.DoesNotContain("/Desc", text, StringComparison.Ordinal);
        Assert.Contains("/application#2Foctet-stream", text, StringComparison.Ordinal);
    }

    [Fact]
    public void SavesAreIdentical()
    {
        var document = Make(builder => builder
            .Attachment("Ağrı.pdf", Hello, file => file.Description("Счёт").ModificationDate(Date))
            .Attachment("ö.txt", Hello)
            .Attachment("_.txt", []));
        var expected = document.ToBytes();

        Assert.Equal(3, Regex.Count(Latin1(expected), "/Type /Filespec"));
        InCulture("th-TH", () => Assert.Equal(expected, document.ToBytes()));
        var saves = new byte[16][];
        Parallel.For(0, saves.Length, i => saves[i] = document.ToBytes());
        Assert.All(saves, save => Assert.Equal(expected, save));
    }

    [Fact]
    public void AnAttachmentOf20MegabytesComesBack()
    {
        var content = new byte[20_000_000];
        new Random(20261201).NextBytes(content);

        var path = GeneratedFiles.Save(Make(document => document.Attachment("gross.bin", content)).ToBytes());

        Qpdf.Check(path);
        Assert.Contains("/Params <</Size 20000000>>", Latin1(File.ReadAllBytes(path)), StringComparison.Ordinal);
        Assert.True(content.AsSpan().SequenceEqual(Assert.Single(EmbeddedFile.ReadAll(path)).Content), "The bytes differ.");
    }

    [Fact]
    public void AttachmentsAreInTheOrderOfTheCalls()
    {
        var text = Latin1(Make(document => document.Attachment("z", Hello).Attachment("a", Hello)).ToBytes());

        Assert.True(
            text.IndexOf("/UF (z)", StringComparison.Ordinal) < text.IndexOf("/UF (a)", StringComparison.Ordinal),
            "The attachments aren't in the order of the calls.");
    }

    [Fact]
    public void ADocumentWithoutAttachmentsIsUnchanged() =>
        Assert.DoesNotContain("/Names", Latin1(Make(_ => { }).ToBytes()), StringComparison.Ordinal);

    private static void AssertNameRefused(string name)
    {
        foreach (var attach in new Action<DocumentBuilder>[] { document => document.Attachment(name, Hello), document => document.Attachment(name, Hello, _ => { }) })
        {
            var error = Assert.Throws<ArgumentException>(Make(attach).ToBytes);
            Assert.Equal("fileName", error.ParamName);
            Assert.StartsWith(
                $"'{name}' isn't a file name: an attachment's is 1 to 255 characters, without / \\ : * ? \" < > |, control characters "
                + "or half a surrogate pair, and isn't '.' or '..'.",
                error.Message,
                StringComparison.Ordinal);
        }
    }

    private static Document Make(Action<DocumentBuilder> compose) => Document.Create(document =>
    {
        document.Settings(settings => settings.Deterministic());
        compose(document);
        document.Page(_ => { });
    });

    private static void InCulture(string culture, Action action)
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    private static string Latin1(byte[] file) => Encoding.Latin1.GetString(file);
}
