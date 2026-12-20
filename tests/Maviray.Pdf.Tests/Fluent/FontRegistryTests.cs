using Maviray.Pdf.Tests.Fonts;

namespace Maviray.Pdf.Tests.Fluent;

// The font registry (spec L-09), with the four Noto Sans files.
public sealed class FontRegistryTests
{
    private static readonly byte[] Regular = File.ReadAllBytes(TestFonts.NotoSansPath("Regular"));
    private static readonly byte[] Bold = File.ReadAllBytes(TestFonts.NotoSansPath("Bold"));
    private static readonly byte[] Italic = File.ReadAllBytes(TestFonts.NotoSansPath("Italic"));

    [Fact]
    public void AFaceTakesItsWeightAndStyleFromTheFont()
    {
        var registry = new FontRegistry().Register("Noto Sans", Regular).Register("Noto Sans", Bold).Register("Noto Sans", Italic);

        var bold = registry.Match("Noto Sans", 700, italic: false)!;
        var italic = registry.Match("Noto Sans", 400, italic: true)!;

        Assert.Equal((700, false, false, "NotoSans-Bold"), (bold.Face.Weight, bold.Face.Italic, bold.Substituted, bold.Face.Font.PostScriptName));
        Assert.Equal((400, true, false), (italic.Face.Weight, italic.Face.Italic, italic.Substituted));
    }

    [Fact]
    public void OverridesWin()
    {
        var match = new FontRegistry().Register("Mine", Regular, FontWeight.Light, italic: true).Match("Mine", 300, italic: true)!;

        Assert.Equal((300, true, false), (match.Face.Weight, match.Face.Italic, match.Substituted));
    }

    [Fact]
    public void FamiliesIgnoreCaseAndKeepTheirSpelling()
    {
        var registry = new FontRegistry().Register("Noto Sans", Regular);

        Assert.NotNull(registry.Match("NOTO SANS", 400, italic: false));
        Assert.Equal(["Noto Sans"], registry.Families);
    }

    [Fact]
    public void ASecondFaceWithTheSameWeightAndStyleThrows()
    {
        var registry = new FontRegistry().Register("Noto Sans", Regular);

        Assert.Throws<ArgumentException>(() => registry.Register("noto sans", Regular));
    }

    [Fact]
    public void ItalicFallsBackToUprightAndIsSubstituted()
    {
        var match = new FontRegistry().Register("Noto Sans", Regular).Register("Noto Sans", Bold).Match("Noto Sans", 400, italic: true)!;

        Assert.Equal((400, false, true), (match.Face.Weight, match.Face.Italic, match.Substituted));
    }

    [Fact]
    public void UprightFallsBackToItalicAndIsSubstituted()
    {
        var match = new FontRegistry().Register("Noto Sans", Italic).Match("Noto Sans", 400, italic: false)!;

        Assert.Equal((true, true), (match.Face.Italic, match.Substituted));
    }

    [Fact]
    public void AnotherWeightIsSubstituted()
    {
        var match = new FontRegistry().Register("Noto Sans", Regular).Match("Noto Sans", 700, italic: false)!;

        Assert.Equal((400, true), (match.Face.Weight, match.Substituted));
    }

    [Fact]
    public void AnUnknownFamilyMatchesNothing() => Assert.Null(new FontRegistry().Register("Noto Sans", Regular).Match("Arial", 400, italic: false));

    [Fact]
    public void AFontThatCantBeLoadedThrowsAtRegistration() =>
        Assert.Throws<InvalidDataException>(() => new FontRegistry().Register("Broken", new byte[] { 1, 2, 3 }));

    // A CFF font registers as a TrueType font does, its weight and style its own (P3.25 plan, ruling 13).
    [Theory]
    [InlineData("bytes")]
    [InlineData("stream")]
    [InlineData("path")]
    public void ACffFontRegistersAsATrueTypeFontDoes(string source)
    {
        var registry = new FontRegistry();

        foreach (var style in new[] { "Regular", "Bold" })
        {
            var path = TestFonts.NotoSerifPath(style);
            switch (source)
            {
                case "bytes":
                    registry.Register("Noto Serif", File.ReadAllBytes(path));
                    break;
                case "stream":
                    using (var stream = File.OpenRead(path))
                    {
                        registry.Register("Noto Serif", stream);
                    }

                    break;
                default:
                    registry.Register("Noto Serif", path);
                    break;
            }
        }

        var regular = registry.Match("Noto Serif", 400, italic: false)!;
        var bold = registry.Match("Noto Serif", 700, italic: false)!;
        Assert.Equal((400, false, "NotoSerif-Regular"), (regular.Face.Weight, regular.Substituted, regular.Face.Font.PostScriptName));
        Assert.Equal((700, false, "NotoSerif-Bold"), (bold.Face.Weight, bold.Substituted, bold.Face.Font.PostScriptName));
        Assert.Equal(["Noto Serif"], registry.Families);
    }

    [Fact]
    public void StreamAndPathRegisterTheSameFace()
    {
        using var stream = new MemoryStream(Regular);
        var fromStream = new FontRegistry().Register("A", stream);
        var fromPath = new FontRegistry().Register("A", TestFonts.NotoSansPath("Regular"));

        Assert.True(stream.CanRead, "The registry disposed the caller's stream.");
        Assert.Equal("NotoSans-Regular", fromStream.Match("A", 400, false)!.Face.Font.PostScriptName);
        Assert.Equal("NotoSans-Regular", fromPath.Match("A", 400, false)!.Face.Font.PostScriptName);
    }

    [Fact]
    public void RegistrationIsSafeFromManyThreads()
    {
        var registry = new FontRegistry();

        Parallel.For(0, 8, i =>
        {
            registry.Register($"Family {i}", Regular);
            Assert.NotNull(registry.Match($"Family {i}", 400, italic: false));
        });

        Assert.Equal(8, registry.Families.Count);
    }

    [Fact]
    public void DefaultIsOneRegistry() => Assert.Same(FontRegistry.Default, FontRegistry.Default);

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void RefusesABlankFamily(string family) => Assert.Throws<ArgumentException>(() => new FontRegistry().Register(family, Regular));

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public void RefusesAWeightOutOfRange(int weight) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new FontRegistry().Register("A", Regular, (FontWeight)weight));

    [Fact]
    public void RefusesNullData() => Assert.Throws<ArgumentNullException>(() => new FontRegistry().Register("A", (byte[])null!));

    // Each face of a collection registers by its index, from each source (spec FC-01; P3.26 plan, ruling 8).
    [Theory]
    [InlineData("bytes", "ttc")]
    [InlineData("stream", "ttc")]
    [InlineData("path", "ttc")]
    [InlineData("bytes", "otc")]
    [InlineData("stream", "otc")]
    [InlineData("path", "otc")]
    public void EachFaceOfACollectionRegisters(string source, string collection)
    {
        var (path, regular, bold) = collection == "ttc"
            ? (TestFonts.DejaVuSansCollectionPath(), "DejaVuSans", "DejaVuSans-Bold")
            : (TestFonts.NotoSerifCollectionPath(), "NotoSerif-Regular", "NotoSerif-Bold");
        var registry = new FontRegistry();

        RegisterFace(registry, source, path, 0);
        RegisterFace(registry, source, path, 1);

        var first = registry.Match("F", 400, italic: false)!;
        var second = registry.Match("F", 700, italic: false)!;
        Assert.Equal((regular, false), (first.Face.Font.PostScriptName, first.Substituted));
        Assert.Equal((bold, false), (second.Face.Font.PostScriptName, second.Substituted));
    }

    // A collection given to the overloads without an index registers its face 0, where it was refused (P3.26 plan,
    // Review Focus 3).
    [Theory]
    [InlineData("bytes")]
    [InlineData("stream")]
    [InlineData("path")]
    public void TheOldOverloadsRegisterFaceZero(string source)
    {
        var registry = new FontRegistry();

        RegisterFace(registry, source, TestFonts.DejaVuSansCollectionPath(), faceIndex: null);

        var match = registry.Match("F", 400, italic: false)!;
        Assert.Equal(("DejaVuSans", false), (match.Face.Font.PostScriptName, match.Substituted));
    }

    // A face index the file doesn't have throws at the call, and registers nothing (P3.26 plan, ruling 5). A negative
    // one is refused before the file is read, so its message can't give the face count (the review's minor 4).
    [Theory]
    [InlineData("bytes", "ttc", -1)]
    [InlineData("stream", "ttc", -1)]
    [InlineData("path", "ttc", -1)]
    [InlineData("bytes", "ttc", 2)]
    [InlineData("stream", "ttc", 2)]
    [InlineData("path", "ttc", 2)]
    [InlineData("bytes", "ttf", 1)]
    [InlineData("stream", "ttf", 1)]
    [InlineData("path", "ttf", 1)]
    public void TheFaceIndexIsCheckedAtTheCall(string source, string file, int faceIndex)
    {
        var (path, count) = file == "ttc"
            ? (TestFonts.DejaVuSansCollectionPath(), "The file has 2 faces, so the face index must be from 0 to 1.")
            : (TestFonts.DejaVuSansPath("Regular"), "The file has 1 face, so the face index must be 0.");
        var text = faceIndex < 0 ? "A file's faces are counted from 0, so the face index can't be negative." : count;
        var registry = new FontRegistry();

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => RegisterFace(registry, source, path, faceIndex));

        Assert.Equal("faceIndex", error.ParamName);
        Assert.Equal(faceIndex, error.ActualValue);
        Assert.StartsWith(text, error.Message, StringComparison.Ordinal);
        Assert.Empty(registry.Families);
    }

    // A negative face index, which no file has, is refused before the file is read (the review's minor 4): a path that
    // doesn't exist isn't opened, and a stream isn't read.
    [Fact]
    public void ANegativeFaceIndexIsRefusedBeforeTheFileIsRead()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.ttc");
        using var stream = new MemoryStream(File.ReadAllBytes(TestFonts.DejaVuSansCollectionPath()));
        var registry = new FontRegistry();

        Assert.Throws<ArgumentOutOfRangeException>(() => registry.Register("F", missing, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => registry.Register("F", stream, -1));
        Assert.Equal(0, stream.Position);
    }

    // A stream not at its start, as a font inside an archive is, is read from its position, and kept open (P3.26
    // plan, Review Focus 2).
    [Fact]
    public void AStreamIsReadFromItsPosition()
    {
        using var stream = new MemoryStream([1, 2, 3, 4, 5, 6, 7, .. File.ReadAllBytes(TestFonts.NotoSerifCollectionPath())]);

        stream.Position = 7;
        var match = new FontRegistry().Register("F", stream, 1).Match("F", 700, italic: false)!;
        stream.Position = 7;
        var faces = FontRegistry.ReadFaces(stream);

        Assert.Equal(("NotoSerif-Bold", false), (match.Face.Font.PostScriptName, match.Substituted));
        Assert.Equal(["NotoSerif-Regular", "NotoSerif-Bold"], faces.Select(face => face.PostScriptName));
        Assert.True(stream.CanRead, "A call disposed the caller's stream.");
    }

    // Each face's fields, from each source (spec FC-02; P3.26 plan, rulings 6 and 8).
    [Theory]
    [InlineData("bytes")]
    [InlineData("stream")]
    [InlineData("path")]
    public void ReadFacesListsEachFace(string source)
    {
        (int, string?, FontWeight, bool, int, string?, string?)[] dejaVu =
        [
            (0, "DejaVu Sans", FontWeight.Normal, false, 5, "DejaVuSans", null),
            (1, "DejaVu Sans", FontWeight.Bold, false, 5, "DejaVuSans-Bold", null),
        ];
        (int, string?, FontWeight, bool, int, string?, string?)[] notoSerif =
        [
            (0, "Noto Serif", FontWeight.Normal, false, 5, "NotoSerif-Regular", null),
            (1, "Noto Serif", FontWeight.Bold, false, 5, "NotoSerif-Bold", null),
        ];
        (int, string?, FontWeight, bool, int, string?, string?)[] single =
        [
            (0, "DejaVu Sans", FontWeight.Normal, false, 5, "DejaVuSans", null),
        ];

        Assert.Equal(dejaVu, ReadFaces(source, TestFonts.DejaVuSansCollectionPath()).Select(Fields));
        Assert.Equal(notoSerif, ReadFaces(source, TestFonts.NotoSerifCollectionPath()).Select(Fields));
        Assert.Equal(single, ReadFaces(source, TestFonts.DejaVuSansPath("Regular")).Select(Fields));
    }

    [Fact]
    public void ReadFacesChecksItsArguments()
    {
        Assert.Throws<ArgumentNullException>(() => FontRegistry.ReadFaces((string)null!));
        Assert.Throws<ArgumentNullException>(() => FontRegistry.ReadFaces((byte[])null!));
        Assert.Throws<ArgumentNullException>(() => FontRegistry.ReadFaces((Stream)null!));
        Assert.Throws<ArgumentException>(() => FontRegistry.ReadFaces(string.Empty));
        Assert.Throws<FileNotFoundException>(() => FontRegistry.ReadFaces(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.ttc")));
    }

    [Fact]
    public void ReadFacesRefusesWhatIsntAFont()
    {
        var web = Assert.Throws<NotSupportedException>(() => FontRegistry.ReadFaces("wOFF\0\0\0\0\0\0\0\0"u8.ToArray()));
        var other = Assert.Throws<InvalidDataException>(() => FontRegistry.ReadFaces(new byte[] { 0x12, 0x34, 0x56, 0x78, 0, 0, 0, 0, 0, 0, 0, 0 }));
        var empty = Assert.Throws<InvalidDataException>(() => FontRegistry.ReadFaces(new TestCollectionBuilder().Build()));

        Assert.Equal("The file is a web font (WOFF or WOFF2), which isn't supported. Use the font's .ttf file.", web.Message);
        Assert.Equal("The file isn't a TrueType or OpenType font: its version is 0x12345678.", other.Message);
        Assert.Equal("The collection has no faces.", empty.Message);
    }

    private static (int, string?, FontWeight, bool, int, string?, string?) Fields(FontFaceInfo face) =>
        (face.Index, face.Family, face.Weight, face.Italic, face.WidthClass, face.PostScriptName, face.NotSupportedReason);

    // Registers face faceIndex of the file at path, or the file through the overload without an index when it is null,
    // as family "F", from the source named.
    private static void RegisterFace(FontRegistry registry, string source, string path, int? faceIndex)
    {
        switch (source)
        {
            case "bytes":
                var data = File.ReadAllBytes(path);
                if (faceIndex is { } dataIndex)
                {
                    registry.Register("F", data, dataIndex);
                }
                else
                {
                    registry.Register("F", data);
                }

                break;
            case "stream":
                using (var stream = File.OpenRead(path))
                {
                    if (faceIndex is { } streamIndex)
                    {
                        registry.Register("F", stream, streamIndex);
                    }
                    else
                    {
                        registry.Register("F", stream);
                    }
                }

                break;
            default:
                if (faceIndex is { } pathIndex)
                {
                    registry.Register("F", path, pathIndex);
                }
                else
                {
                    registry.Register("F", path);
                }

                break;
        }
    }

    private static IReadOnlyList<FontFaceInfo> ReadFaces(string source, string path)
    {
        switch (source)
        {
            case "bytes":
                return FontRegistry.ReadFaces(File.ReadAllBytes(path));
            case "stream":
                using (var stream = File.OpenRead(path))
                {
                    return FontRegistry.ReadFaces(stream);
                }

            default:
                return FontRegistry.ReadFaces(path);
        }
    }
}
