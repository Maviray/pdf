# P2.1 XMP metadata: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every file carries an XMP metadata stream, never compressed, that says the same as its Info dictionary (E-02, E-07). qpdf and poppler read it.

**Architecture:**
- **`XmlCharacters`** replaces what XML can't hold. `PdfDocumentWriter` cleans the document information once, when it closes, and writes both the Info dictionary and the packet from the cleaned values, so the two can't differ.
- **`XmpPacket`** turns the cleaned values into the packet's bytes with `System.Xml.XmlWriter`. It knows nothing about PDF objects.
- **`PdfStream`** gains `Compress`, and `PdfFileWriter` leaves a stream without it as it is. `PdfDocumentWriter.Close` writes the metadata stream between the page tree and the catalog.

**Tech Stack:** .NET 10, C#, `System.Xml`, xUnit v3; qpdf and poppler.

**Spec:** [P2 E-invoices](../specs/2026-11-30-p2-e-invoices-design.md), decisions E-02 and E-07. Work item [#56](https://github.com/Maviray/pdf/issues/56). Branch `feature/56-xmp-metadata`, cut from `develop` at `9e49cc2`.

## Global Constraints

- No runtime dependencies, no native code, trimming- and AOT-safe, `net10.0` only, one type per file, tests first. No public name changes: `PublicApi.txt` stays as it is.
- The packet is UTF-8 without a byte-order mark at the start. It starts with `<?xpacket begin="U+FEFF" id="W5M0MpCehiHzreSzNTczkc9d"?>`, where `U+FEFF` is that one character, and ends with `<?xpacket end="w"?>`. It has no padding, and its header has neither a `bytes` nor an `encoding` attribute.
- Properties come in the order of E-02's table.
- The same document and settings give the same bytes on every platform and under every culture.
- The pages don't change.
- Each task ends with one commit, subject `#56 <summary>`. The records are the last commit.

## Rulings made while planning

1. **What XML can't hold** is exactly what `XmlWriter` refuses: U+0000 to U+001F other than tab, line feed and carriage return; U+FFFE; U+FFFF; and each half of a surrogate pair on its own. U+007F to U+009F and noncharacters such as U+FDD0 and U+1FFFE are valid XML 1.0, so they stay. Checked on all 65,536 UTF-16 units.
2. **Carriage returns.** An XML reader turns a raw one into a line feed, and `XmlWriter`'s default turns every line break into the platform's. So the writer uses `NewLineHandling.Entitize`: a carriage return becomes `&#xD;`, and a line feed and a tab stay.
3. **An empty or white-space text is set,** so it is written, as the Info dictionary does. veraPDF accepts both.
4. **`xmp:CreateDate` ends in `Z` when the offset is zero,** as `/CreationDate` does, and in `+hh:mm` or `-hh:mm` otherwise. Both leave out fractions of a second.
5. **One `rdf:Description` per namespace,** in the order `dc`, `pdf`, `xmp`. One with no properties isn't written. P2.2 puts `pdfaid` before them, and P2.4 puts `fx` after them.
6. **No line breaks between elements.** The packet is one line, unless a value has a line feed.

## Review Focus

1. **A line break in a title, above all a carriage return:** the Info dictionary and the packet read back as the same text, the caller's.
2. **A save under a culture with another calendar or time separator** (`th-TH` has the year 2569, `fi-FI` writes `09.00.00`): the same bytes.
3. **Markup in a value** (`<`, `&`, `]]>`, or a whole `<?xpacket end="w"?>`): escaped, so the packet stays well-formed and a tool that scans for its end finds the real one.
4. **Half a surrogate pair, such as a title cut in the middle of an emoji:** U+FFFD in both places, and the save succeeds. A whole pair stays.
5. **`Fastest`, `SmallestSize` and `Optimal` compression:** the packet stays readable in the file, and every other stream is compressed as before.

---

### Task 1: Characters XML can't hold

**Files:**
- Create: `src/Maviray.Pdf/Writer/XmlCharacters.cs`
- Modify: `src/Maviray.Pdf/Writer/PdfDocumentInfo.cs`, `PdfDocumentWriter.cs`; `src/Maviray.Pdf/Fluent/MetadataBuilder.cs` (its summary)
- Test: `tests/Maviray.Pdf.Tests/Writer/XmlCharactersTests.cs`, `MetadataTests.cs`

**Interfaces, produced:**
- `internal static class XmlCharacters` with `public static string Clean(string text)`. It returns the same instance when there is nothing to replace.
- `PdfDocumentInfo` gains:
  - `public const string Producer = "Maviray.Pdf " + PackageVersion.Value`;
  - `public static PdfDocumentInfo None { get; }`, with every value null;
  - `public PdfDocumentInfo Cleaned()`, with `Clean` applied to each text that is set.
- `PdfDocumentWriter.Close` uses `(_options.Info ?? PdfDocumentInfo.None).Cleaned()` for everything it writes.

- [ ] **Step 1: the failing tests.**

```csharp
[Theory]
[InlineData("a\u0000b", "a\uFFFDb")]
[InlineData("\u0008\u000B\u000C\u001F", "\uFFFD\uFFFD\uFFFD\uFFFD")]
[InlineData("\uFFFE\uFFFF", "\uFFFD\uFFFD")]
public void ReplacesWhatXmlCantHold(string text, string expected) => Assert.Equal(expected, XmlCharacters.Clean(text));

// Not InlineData: an attribute's strings are stored as UTF-8, which can't hold half a surrogate pair.
[Fact]
public void ReplacesEachLoneSurrogate()
{
    Assert.Equal("a\uFFFD", XmlCharacters.Clean("a" + (char)0xD83D));
    Assert.Equal("\uFFFDa", XmlCharacters.Clean((char)0xDE00 + "a"));
    Assert.Equal("\uFFFD\uFFFD", XmlCharacters.Clean(new string([(char)0xDE00, (char)0xD83D])));
}

[Fact]
public void KeepsEverythingElse()
{
    var text = "Fatura – Счёт № 42\t\r\n\u007F\u0085\u009F\u2028\uFDD0\uFFFD" + char.ConvertFromUtf32(0x1F600) + char.ConvertFromUtf32(0x1FFFE);

    Assert.Same(text, XmlCharacters.Clean(text));
}

// Every UTF-16 unit, against the framework's own rule.
[Fact]
public void AgreesWithXmlConvert() => Assert.All(Enumerable.Range(0, 0x10000), unit =>
    Assert.Equal(XmlConvert.IsXmlChar((char)unit), XmlCharacters.Clean(((char)unit).ToString())[0] == unit));

// MetadataTests: each of the five texts.
[Fact]
public void TheInfoDictionaryReplacesWhatXmlCantHold()
{
    var text = Text(Write(new PdfDocumentInfo("a\0", "b\u0001", "c\u0002", "d\u0003", "e\u0004", null)));

    foreach (var (key, value) in new[] { ("Title", "a"), ("Author", "b"), ("Subject", "c"), ("Keywords", "d"), ("Creator", "e") })
    {
        Assert.Contains($"/{key} {Serialized.Of(PdfString.FromText(value + "\uFFFD"))}", text, StringComparison.Ordinal);
    }
}
```

- [ ] **Step 2:** `dotnet test --project tests/Maviray.Pdf.Tests --filter-class "*XmlCharactersTests" --filter-class "*MetadataTests"`. Expected: the build fails, because `XmlCharacters` doesn't exist. With an empty `Clean` that returns its argument, the replacing tests fail.
- [ ] **Step 3: implement.** `Clean` goes through `text.EnumerateRunes()`, which already gives U+FFFD for each lone surrogate. `MetadataBuilder`'s summary gains: "A character XML can't hold, such as a control character, is written as U+FFFD."
- [ ] **Step 4:** the two classes, then the suite. Expected: all pass.
- [ ] **Step 5:** commit `#56 replace what XML can't hold in the document information`.

### Task 2: The packet

**Files:**
- Create: `src/Maviray.Pdf/Writer/XmpPacket.cs`
- Test: `tests/Maviray.Pdf.Tests/Writer/XmpPacketTests.cs`

**Interfaces:**
- Consumes: `PdfDocumentInfo` and `PdfDocumentInfo.Producer` of Task 1.
- Produces: `internal static class XmpPacket` with `public static byte[] Write(PdfDocumentInfo info, string? language)`. Its caller cleans `info` first; text `XmlWriter` refuses throws `ArgumentException`.

- [ ] **Step 1: the failing tests.** `Full` is `MetadataTests.Full`, made `internal`. `Text` decodes UTF-8 without dropping anything. `Value(packet, name)` parses the packet with `XDocument.Parse(text, LoadOptions.PreserveWhitespace)` and returns the `Value` of the one element with that local name; it is `internal static`, for Task 3. `Properties(packet)` returns the local names of the elements directly under every `rdf:Description`.

```csharp
[Fact]
public void TheWholePacket() => Assert.Equal(
    "<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\">"
    + "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">"
    + "<rdf:Description rdf:about=\"\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\">"
    + "<dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">Fatura – Счёт № 42</rdf:li></rdf:Alt></dc:title>"
    + "<dc:description><rdf:Alt><rdf:li xml:lang=\"x-default\">Rechnung</rdf:li></rdf:Alt></dc:description>"
    + "<dc:creator><rdf:Seq><rdf:li>Ayşe Yılmaz</rdf:li></rdf:Seq></dc:creator>"
    + "<dc:language><rdf:Bag><rdf:li>tr-TR</rdf:li></rdf:Bag></dc:language></rdf:Description>"
    + "<rdf:Description rdf:about=\"\" xmlns:pdf=\"http://ns.adobe.com/pdf/1.3/\">"
    + "<pdf:Keywords>Rechnung, November</pdf:Keywords>"
    + $"<pdf:Producer>Maviray.Pdf {PackageVersion.Value}</pdf:Producer></rdf:Description>"
    + "<rdf:Description rdf:about=\"\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\">"
    + "<xmp:CreatorTool>Maviray.Pdf.Tests</xmp:CreatorTool>"
    + "<xmp:CreateDate>2026-11-23T14:05:00+01:00</xmp:CreateDate></rdf:Description>"
    + "</rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>",
    Text(XmpPacket.Write(Full, "tr-TR")));

[Fact]
public void WithNothingSetOnlyTheProducerIsWritten() => Assert.Equal(
    "<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\">"
    + "<rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">"
    + $"<rdf:Description rdf:about=\"\" xmlns:pdf=\"http://ns.adobe.com/pdf/1.3/\"><pdf:Producer>Maviray.Pdf {PackageVersion.Value}</pdf:Producer></rdf:Description>"
    + "</rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>",
    Text(XmpPacket.Write(PdfDocumentInfo.None, null)));

// Each property is written when its own value is set, and not for another's.
[Theory]
[InlineData("title")]
[InlineData("description")]
[InlineData("creator")]
[InlineData("language")]
[InlineData("Keywords")]
[InlineData("CreatorTool")]
[InlineData("CreateDate")]
public void EachPropertyIsWrittenAlone(string name)
{
    var info = new PdfDocumentInfo(
        name == "title" ? "x" : null, name == "creator" ? "x" : null, name == "description" ? "x" : null,
        name == "Keywords" ? "x" : null, name == "CreatorTool" ? "x" : null, name == "CreateDate" ? Full.CreationDate : null);

    var properties = Properties(XmpPacket.Write(info, name == "language" ? "x" : null));

    Assert.Equal(new[] { name, "Producer" }.Order(StringComparer.Ordinal), properties.Order(StringComparer.Ordinal));
}

[Theory]
[InlineData("a\rb\nc\r\nd\te")]
[InlineData("<a> & </a> ]]> \"b\" 'c'")]
[InlineData("<?xpacket end=\"w\"?>")]
[InlineData("")]
[InlineData(" ")]
[InlineData("\n")]
[InlineData("  x  ")]
[InlineData("\u007F\u0085\u2028\uFDD0\uFFFD")]
[InlineData("Fatura – Счёт № 42 \U0001F600\U0001FFFE")]
public void ATextReadsBackUnchanged(string text)
{
    var packet = XmpPacket.Write(new PdfDocumentInfo(text, text, text, text, text, null), null);

    Assert.All(new[] { "title", "description", "creator", "Keywords", "CreatorTool" }, name => Assert.Equal(text, Value(packet, name)));
    Assert.Single(Regex.Matches(Text(packet), Regex.Escape("<?xpacket end=")));
    Assert.DoesNotContain((byte)'\r', packet);
}

[Theory]
[InlineData(1, 0, "2026-11-23T14:05:00+01:00")]
[InlineData(-5, -30, "2026-11-23T14:05:00-05:30")]
[InlineData(0, 0, "2026-11-23T14:05:00Z")]
public void TheDateFormat(int hours, int minutes, string expected)
{
    var date = new DateTimeOffset(2026, 11, 23, 14, 5, 0, 987, new TimeSpan(hours, minutes, 0));

    Assert.Equal(expected, Value(XmpPacket.Write(PdfDocumentInfo.None with { CreationDate = date }, null), "CreateDate"));
}

[Theory]
[InlineData("th-TH")]
[InlineData("ar-SA")]
[InlineData("fi-FI")]
public void TheCultureChangesNothing(string culture)
{
    var expected = XmpPacket.Write(Full, "tr-TR");
    var before = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = new CultureInfo(culture);
        Assert.Equal(expected, XmpPacket.Write(Full, "tr-TR"));
    }
    finally
    {
        CultureInfo.CurrentCulture = before;
    }
}
```

- [ ] **Step 2:** `dotnet test --project tests/Maviray.Pdf.Tests --filter-class "*XmpPacketTests"`. Expected: the build fails, because `XmpPacket` doesn't exist.
- [ ] **Step 3: implement.** An `XmlWriter` over a `MemoryStream`, with `new UTF8Encoding(false)`, `OmitXmlDeclaration` and `NewLineHandling.Entitize`. The two packet lines are processing instructions. On an `rdf:Description`, `rdf:about` is written before the `xmlns` attribute.
- [ ] **Step 4:** the class, then the suite. Expected: all pass.
- [ ] **Step 5: mutants.** Each must fail a test, and is then undone: `NewLineHandling` left at its default; the date formatted with the current culture; title and description swapped.
- [ ] **Step 6:** commit `#56 add the XMP packet`.

### Task 3: The metadata stream in every file

**Files:**
- Modify: `src/Maviray.Pdf/Writer/PdfStream.cs`, `PdfFileWriter.cs`, `PdfDocumentWriter.cs`
- Modify: `tests/Maviray.Pdf.Tests/Validation/Poppler.cs`, `Qpdf.cs`
- Test: `tests/Maviray.Pdf.Tests/Writer/PdfFileWriterTests.cs`, `PdfDocumentWriterTests.cs`, `MetadataTests.cs`, `Fluent/DocumentTests.cs`, `Invoice/InvoiceGateTests.cs`

**Interfaces:**
- Consumes: `XmpPacket.Write`, and the cleaned information of Task 1.
- Produces:
  - `PdfStream.Compress`, `public bool Compress { get; init; } = true`. `PdfFileWriter.Write` compresses a stream only when it is true and the level isn't `NoCompression`.
  - The catalog's `/Metadata`, after `/Pages`. The stream's dictionary is `<</Type /Metadata /Subtype /XML /Length …>>`.
  - Test helpers: `Poppler.Metadata(string path)`, which runs `pdfinfo -meta`, fails as `Info` does, and returns its output with `\r\n` as `\n` and without the final line end; `Qpdf.StreamData(string path, int number)`, which runs `qpdf --show-object=<number> --filtered-stream-data` and fails on any exit code but 0. `MetadataTests.Packet(byte[] file)` returns the UTF-8 text from `<?xpacket begin` to the end of `<?xpacket end="w"?>`.

- [ ] **Step 1: the failing tests.**

```csharp
// PdfFileWriterTests
[Fact]
public void AStreamThatIsntCompressedIsWrittenAsItIs()
{
    var file = PdfFileStructure.Parse(WriteFile(writer =>
        writer.Write(new PdfStream(new PdfDictionary(), "0 0 m\n"u8.ToArray()) { Compress = false })));

    Assert.Equal("1 0 obj\n<</Length 6>>\nstream\n0 0 m\n\nendstream\nendobj\n", file.ObjectText(1));
}

// PdfDocumentWriterTests.WritesABlankA4Page: objects 3 and 4 replace the old object 3.
Assert.StartsWith("3 0 obj\n<</Type /Metadata /Subtype /XML /Length ", file.ObjectText(3), StringComparison.Ordinal);
Assert.Equal("4 0 obj\n<</Type /Catalog /Pages 1 0 R /Metadata 3 0 R>>\nendobj\n", file.ObjectText(4));
Assert.Contains("/Root 4 0 R", file.Trailer, StringComparison.Ordinal);

// MetadataTests
[Theory]
[InlineData(CompressionLevel.NoCompression)]
[InlineData(CompressionLevel.Fastest)]
[InlineData(CompressionLevel.Optimal)]
[InlineData(CompressionLevel.SmallestSize)]
public void ThePacketIsReadableAtEveryCompressionLevel(CompressionLevel level)
{
    var file = Write(Full, language: "tr-TR", compression: level);

    Assert.Equal(Encoding.UTF8.GetString(XmpPacket.Write(Full, "tr-TR")), Packet(file));
}

[Fact]
public void QpdfAndPopplerReadThePacket()
{
    var path = GeneratedFiles.Save(Write(Full, language: "tr-TR", compression: CompressionLevel.Optimal));
    var packet = Packet(File.ReadAllBytes(path));

    Qpdf.Check(path);
    Assert.Equal(packet, Qpdf.StreamData(path, 3));
    Assert.Equal(packet, Poppler.Metadata(path));
}

// The caller's text, in the Info dictionary and in the packet. Control characters and half a pair become U+FFFD in both.
[Fact]
public void TheInfoDictionaryAndThePacketSayTheSame()
{
    string[] texts = ["Rechnung", "a\r\nb\rc\nd", "<&]]>", "", "a\0b", "cut " + (char)0xD83D, "\U0001F600", "(x\\y)"];
    foreach (var text in texts)
    {
        var expected = XmlCharacters.Clean(text);
        var file = Write(new PdfDocumentInfo(text, text, text, text, text, null));

        foreach (var (key, name) in new[] { ("Title", "title"), ("Author", "creator"), ("Subject", "description"), ("Keywords", "Keywords"), ("Creator", "CreatorTool") })
        {
            Assert.Contains($"/{key} {Serialized.Of(PdfString.FromText(expected))}", Text(file), StringComparison.Ordinal);
            Assert.Equal(expected, XmpPacketTests.Value(Encoding.UTF8.GetBytes(Packet(file)), name));
        }
    }
}

// DocumentTests: through the public API, deterministic or not, with the date only when the Info dictionary has one.
[Fact]
public void EveryDocumentCarriesItsMetadataAsXmp()
{
    var date = new DateTimeOffset(2026, 11, 23, 14, 5, 0, TimeSpan.FromHours(1));
    var path = GeneratedFiles.Save(Hello(title: "Fatura – Счёт № 42", language: "tr-TR").ToBytes());

    var metadata = Poppler.Metadata(path);

    Assert.Contains(">Fatura – Счёт № 42<", metadata, StringComparison.Ordinal);
    Assert.Contains(">Maviray GmbH<", metadata, StringComparison.Ordinal);
    Assert.Contains("<rdf:li>tr-TR</rdf:li>", metadata, StringComparison.Ordinal);
    Assert.Contains("<xmp:CreateDate>", Latin1(Hello().ToBytes()), StringComparison.Ordinal);
    Assert.DoesNotContain("CreateDate", Latin1(Hello(deterministic: true).ToBytes()), StringComparison.Ordinal);
    Assert.Contains("<xmp:CreateDate>2026-11-23T14:05:00+01:00<", Latin1(Hello(deterministic: true, date: date).ToBytes()), StringComparison.Ordinal);
}

// DocumentTests: the whole file, under another calendar.
[Fact]
public void TheCultureChangesNothingInDeterministicMode()
{
    var date = new DateTimeOffset(2026, 11, 23, 14, 5, 0, TimeSpan.FromHours(1));
    var expected = Hello(deterministic: true, date: date).ToBytes();
    var before = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = new CultureInfo("th-TH");
        Assert.Equal(expected, Hello(deterministic: true, date: date).ToBytes());
    }
    finally
    {
        CultureInfo.CurrentCulture = before;
    }
}

// InvoiceGateTests, beside its qpdf check.
Assert.Contains("<?xpacket end=\"w\"?>", Poppler.Metadata(path), StringComparison.Ordinal);
```

- [ ] **Step 2:** `dotnet test --project tests/Maviray.Pdf.Tests --filter-class "*MetadataTests" --filter-class "*DocumentTests" --filter-class "*PdfFileWriterTests" --filter-class "*PdfDocumentWriterTests"`. Expected: the build fails for `Compress`. With the property added and not used, the new assertions fail.
- [ ] **Step 3: implement.** A test that fails only because an object number moved gets the new number. One that fails for another reason is a finding for the log.
- [ ] **Step 4:** the suite in Debug and in Release with `MAVIRAY_PDF_REQUIRE_VALIDATORS=true`, then the text tests without ICU as `CONTRIBUTING.md` says. Expected: all pass, nothing skipped but the Release-only test in Debug.
- [ ] **Step 5: mutants.** Each must fail a test, and is then undone: the stream compressed; the packet written from the uncleaned values; `/Metadata` left out of the catalog.
- [ ] **Step 6: three checks made once, for the log.**
  - **The pages are the same.** The invoice of `9e49cc2` and the branch's are rendered at 100 dpi with `pdftoppm`, into a folder outside the repository. All ten pages have the same bytes. As a control, page 1 and page 2 differ.
  - **Trimming.** A console app that saves a document with a title is published with `PublishTrimmed=true`, outside the repository. The publish has no IL warnings, and the file it writes has the packet.
  - **Size.** The invoice's size before and after, in bytes.
- [ ] **Step 7:** commit `#56 write the metadata stream in every file`.

### Task 4: Records

**Files:**
- Create: `docs/releases/0.2.0/execution-logs/<date>-issue-56-xmp-metadata.md`
- Modify: `docs/releases/0.2.0/README.md`, `docs/releases/0.2.0/specs/2026-11-30-p2-e-invoices-design.md` (its status line only)

- [ ] The spec's status: `approved, 2026-12-01`.
- [ ] The index: the spec's row says approved and merged in [#55](https://github.com/Maviray/pdf/pull/55); a row for #56 with its plan and log; a row for each of #57 to #60, not started; the sentence about the issues names the milestone [v0.2.0](https://github.com/Maviray/pdf/milestone/2); the layout lists `plans/` and `execution-logs/`.
- [ ] The log: each task's commit, what differed from this plan and why, the mutants, the three one-off checks, and the review.
- [ ] Commit `#56 add the P2.1 plan and execution log`. Then the pull request into `develop`, and its CI run.
