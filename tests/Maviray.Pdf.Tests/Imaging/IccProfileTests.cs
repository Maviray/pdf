using System.Security.Cryptography;
using System.Text;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class IccProfileTests
{
    [Theory]
    [InlineData("DisplayP3-v2-micro.icc", 3)]
    [InlineData("DisplayP3-v4.icc", 3)]
    [InlineData("sGrey-v4.icc", 1)]
    [InlineData("CGATS001Compat-v2-micro.icc", 4)]
    [InlineData("sRGB.icc", 3)]
    public void EachTestProfileIsKept(string fileName, int components)
    {
        var bytes = fileName == "sRGB.icc" ? SrgbProfile.Data.ToArray() : TestProfiles.Bytes(fileName);

        var profile = IccProfile.Check(bytes, components, out var problem);

        Assert.Null(problem);
        Assert.NotNull(profile);
        Assert.Equal(components, profile.Components);
        Assert.Equal(bytes, profile.Bytes.ToArray());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), profile.Digest);
    }

    [Theory]
    [InlineData("GRAY", 1)]
    [InlineData("RGB ", 3)]
    [InlineData("CMYK", 4)]
    public void TheBuiltProfileIsKept(string space, int components)
    {
        // Its one tag, 20 bytes at 144, ends at the profile's last byte.
        var profile = IccProfile.Check(new TestProfileBuilder(space).Build(), components, out var problem);

        Assert.Null(problem);
        Assert.NotNull(profile);
        Assert.Equal(164, profile.Bytes.Length);
    }

    [Fact]
    public void TheLimitIs16MiB()
    {
        Assert.NotNull(IccProfile.Check(new TestProfileBuilder("RGB ").Length(16_777_216).Build(), 3, out _));

        Ignored(new TestProfileBuilder("RGB ").Length(16_777_217), 3, "the profile is larger than 16 MiB");
    }

    [Fact]
    public void AShortProfileIsIgnored() =>
        Ignored(new TestProfileBuilder("RGB ").Length(131), 3, "the profile is damaged: it is shorter than 132 bytes");

    [Fact]
    public void AWrongSizeIsIgnored() =>
        Ignored(new TestProfileBuilder("RGB ").Size(200), 3, "the profile is damaged: its header gives a size of 200 bytes, and it holds 164");

    [Fact]
    public void AMissingSignatureIsIgnored() =>
        Ignored(new TestProfileBuilder("RGB ").Signature("abcd"), 3, "the profile is damaged: it has no 'acsp' signature");

    [Fact]
    public void OtherVersionsAreIgnored()
    {
        Ignored(new TestProfileBuilder("RGB ").Version(1), 3, "the profile is of version 1, and PDF reads 2 and 4");
        Ignored(new TestProfileBuilder("RGB ").Version(3), 3, "the profile is of version 3, and PDF reads 2 and 4");
        Ignored(new TestProfileBuilder("RGB ").Version(5), 3, "the profile is of version 5, and PDF reads 2 and 4");

        Assert.NotNull(IccProfile.Check(new TestProfileBuilder("RGB ").Version(2).Build(), 3, out _));
        Assert.NotNull(IccProfile.Check(new TestProfileBuilder("RGB ").Version(4).Build(), 3, out _));
    }

    [Fact]
    public void OtherClassesAreIgnored()
    {
        foreach (var signature in new[] { "abst", "link", "nmcl" })
        {
            Ignored(
                new TestProfileBuilder("RGB ").Class(signature),
                3,
                $"the profile is of class '{signature}', and an image's must be scnr, mntr, prtr or spac");
        }

        foreach (var signature in new[] { "scnr", "mntr", "prtr", "spac" })
        {
            Assert.NotNull(IccProfile.Check(new TestProfileBuilder("RGB ").Class(signature).Build(), 3, out _));
        }
    }

    [Fact]
    public void OtherConnectionSpacesAreIgnored()
    {
        Ignored(new TestProfileBuilder("RGB ").Connection("RGB "), 3, "the profile's connection space is 'RGB', not XYZ or Lab");

        Assert.NotNull(IccProfile.Check(new TestProfileBuilder("RGB ").Connection("Lab ").Build(), 3, out _));
    }

    [Fact]
    public void AProfileForAnotherColourSpaceIsIgnored()
    {
        Ignored(new TestProfileBuilder("GRAY"), 3, "the profile is for grey colours, and the image's are RGB");
        Ignored(new TestProfileBuilder("CMYK"), 1, "the profile is for CMYK colours, and the image's are grey");
        Ignored(new TestProfileBuilder("RGB "), 4, "the profile is for RGB colours, and the image's are CMYK");
        Ignored(new TestProfileBuilder("Lab "), 3, "the profile is for 'Lab' colours, and the image's are RGB");
    }

    [Fact]
    public void ATagTableThatRunsPastTheEndIsIgnored()
    {
        // Three entries end at byte 168 of 164; two would end at 156, inside it.
        Ignored(new TestProfileBuilder("RGB ").TagCount(3), 3, "the profile is damaged: its tag table runs past its end");
        Ignored(new TestProfileBuilder("RGB ").TagCount(0xFFFFFFFF), 3, "the profile is damaged: its tag table runs past its end");
    }

    [Fact]
    public void ATagThatRunsPastTheEndIsIgnored()
    {
        Ignored(new TestProfileBuilder("RGB ").Tag("wtpt", 150, 20), 3, "the profile is damaged: its tag 'wtpt' runs past its end");

        // In 32 bits the end would wrap to 16, inside the profile.
        Ignored(new TestProfileBuilder("RGB ").Tag("wtpt", 0xFFFFFFF0, 32), 3, "the profile is damaged: its tag 'wtpt' runs past its end");
    }

    [Fact]
    public void ASignatureThatIsntTextIsShownInHex() =>
        Ignored(
            new TestProfileBuilder("RGB ").Class(Encoding.Latin1.GetString([0x00, 0x01, 0x02, 0x03])),
            3,
            "the profile is of class 0x00010203, and an image's must be scnr, mntr, prtr or spac");

    [Fact]
    public void TheCurvesAreEnough()
    {
        Kept(new TestProfileBuilder("GRAY").Tags(("kTRC", "curv")), 1);
        Kept(new TestProfileBuilder("GRAY").Tags(("kTRC", "para")), 1);
        Kept(Rgb(), 3);
        Kept(Rgb(("rTRC", "para"), ("gTRC", "para"), ("bTRC", "para")), 3);
        Kept(Rgb(("gTRC", "para")), 3);
    }

    [Theory]
    [InlineData("GRAY", 1)]
    [InlineData("RGB ", 3)]
    [InlineData("CMYK", 4)]
    public void AnA2B0IsEnough(string space, int components)
    {
        foreach (var type in new[] { "mft1", "mft2", "mAB " })
        {
            Kept(new TestProfileBuilder(space).Tags(("A2B0", type)), components);
        }
    }

    [Theory]
    [InlineData("GRAY", 1)]
    [InlineData("RGB ", 3)]
    [InlineData("CMYK", 4)]
    public void AnA2B0OfFourBytesIsEnough(string space, int components) =>
        Kept(new TestProfileBuilder(space).Tag("A2B0", 144, 4), components);

    [Fact]
    public void AMissingTagIsNamed()
    {
        Ignored(new TestProfileBuilder("GRAY").Tags(("wtpt", "XYZ ")), 1, "the profile has no 'kTRC' tag, and no 'A2B0' tag, to draw its colours");
        foreach (var tag in new[] { "rXYZ", "gXYZ", "bXYZ", "rTRC", "gTRC", "bTRC" })
        {
            Ignored(Rgb((tag, null)), 3, $"the profile has no '{tag}' tag, and no 'A2B0' tag, to draw its colours");
        }

        Ignored(new TestProfileBuilder("CMYK").Tags(("wtpt", "XYZ ")), 4, "the profile has no 'A2B0' tag to draw its colours");
        Ignored(new TestProfileBuilder("CMYK").Tags(("A2B1", "mft2")), 4, "the profile has no 'A2B0' tag to draw its colours");
    }

    [Fact]
    public void ATagOfAnotherTypeIsNamed()
    {
        Ignored(Rgb(("rXYZ", "curv")), 3, "the profile's 'rXYZ' tag is of type 'curv', not 'XYZ', and it has no 'A2B0' tag");
        Ignored(Rgb(("bTRC", "XYZ ")), 3, "the profile's 'bTRC' tag is of type 'XYZ', not 'curv' or 'para', and it has no 'A2B0' tag");
        Ignored(
            new TestProfileBuilder("GRAY").Tags(("kTRC", "sf32")),
            1,
            "the profile's 'kTRC' tag is of type 'sf32', not 'curv' or 'para', and it has no 'A2B0' tag");
    }

    [Fact]
    public void TheFirstTagThatFailsIsNamed()
    {
        Ignored(Rgb(("rXYZ", "curv"), ("bTRC", null)), 3, "the profile's 'rXYZ' tag is of type 'curv', not 'XYZ', and it has no 'A2B0' tag");
        Ignored(Rgb(("gXYZ", null), ("rTRC", "XYZ ")), 3, "the profile has no 'gXYZ' tag, and no 'A2B0' tag, to draw its colours");
    }

    [Theory]
    [InlineData("GRAY", 1)]
    [InlineData("RGB ", 3)]
    [InlineData("CMYK", 4)]
    public void AnA2B0OfAnotherTypeIsNamed(string space, int components)
    {
        Ignored(
            new TestProfileBuilder(space).Tags(("A2B0", "curv")),
            components,
            "the profile's 'A2B0' tag is of type 'curv', not 'mft1', 'mft2' or 'mAB'");
        Ignored(
            new TestProfileBuilder(space).Tags(("A2B0", "mBA ")),
            components,
            "the profile's 'A2B0' tag is of type 'mBA', not 'mft1', 'mft2' or 'mAB'");
    }

    // A colour engine draws with A2B0 when the profile has one (P4.5 plan, ruling 3).
    [Fact]
    public void AnA2B0DecidesBesideTheCurves()
    {
        Ignored(Rgb(("A2B0", "curv")), 3, "the profile's 'A2B0' tag is of type 'curv', not 'mft1', 'mft2' or 'mAB'");
        Kept(Rgb(("A2B0", "mft2"), ("gXYZ", null), ("rTRC", "XYZ ")), 3);
        Ignored(
            new TestProfileBuilder("GRAY").Tags(("kTRC", "curv"), ("A2B0", "curv")),
            1,
            "the profile's 'A2B0' tag is of type 'curv', not 'mft1', 'mft2' or 'mAB'");
        Kept(new TestProfileBuilder("GRAY").Tags(("kTRC", "XYZ "), ("A2B0", "mft2")), 1);
    }

    [Fact]
    public void TagsThatShareTheirDataAreKept() =>
        Kept(Rgb().ShareData("gTRC", "rTRC").ShareData("bTRC", "rTRC"), 3);

    [Fact]
    public void ATagSharingDataOfAnotherTypeIsIgnored() =>
        Ignored(
            Rgb().ShareData("gTRC", "rXYZ"),
            3,
            "the profile's 'gTRC' tag is of type 'XYZ', not 'curv' or 'para', and it has no 'A2B0' tag");

    [Fact]
    public void ATagTooShortForItsTypeIsIgnored()
    {
        // A tag of size 0 at the last byte passes IC-02; its type would lie past the end.
        Ignored(new TestProfileBuilder("GRAY").Tag("A2B0", 164, 0), 1, "the profile's 'A2B0' tag is too short to hold its type");
        foreach (var size in new uint[] { 0, 1, 2, 3 })
        {
            Ignored(new TestProfileBuilder("GRAY").Tag("A2B0", 144, size), 1, "the profile's 'A2B0' tag is too short to hold its type");
        }

        Ignored(
            new TestProfileBuilder("GRAY").Tags(("kTRC", "curv")).Tag("kTRC", 144, 2),
            1,
            "the profile's 'kTRC' tag is too short to hold its type, and it has no 'A2B0' tag");
    }

    [Fact]
    public void TheFirstEntryOfATagCounts()
    {
        Kept(new TestProfileBuilder("GRAY").Tags(("kTRC", "curv"), ("kTRC", "XYZ ")), 1);
        Ignored(
            new TestProfileBuilder("GRAY").Tags(("kTRC", "XYZ "), ("kTRC", "curv")),
            1,
            "the profile's 'kTRC' tag is of type 'XYZ', not 'curv' or 'para', and it has no 'A2B0' tag");
    }

    [Fact]
    public void TypesAreMatchedExactly()
    {
        Ignored(
            new TestProfileBuilder("GRAY").Tags(("kTRC", "CURV")),
            1,
            "the profile's 'kTRC' tag is of type 'CURV', not 'curv' or 'para', and it has no 'A2B0' tag");
        Ignored(
            new TestProfileBuilder("CMYK").Tags(("A2B0", "mAB\0")),
            4,
            "the profile's 'A2B0' tag is of type 0x6D414200, not 'mft1', 'mft2' or 'mAB'");
    }

    [Fact]
    public void ATypeThatIsntTextIsShownInHex() =>
        Ignored(
            Rgb(("rXYZ", "\0\0\0\0")),
            3,
            "the profile's 'rXYZ' tag is of type 0x00000000, not 'XYZ', and it has no 'A2B0' tag");

    // A signature of spaces alone, or with a quote, would read as '' or break its quotes, so it is shown in hex too.
    [Fact]
    public void ATypeOfSpacesOrWithAQuoteIsShownInHex()
    {
        Ignored(Rgb(("rXYZ", "    ")), 3, "the profile's 'rXYZ' tag is of type 0x20202020, not 'XYZ', and it has no 'A2B0' tag");
        Ignored(Rgb(("rXYZ", "it's")), 3, "the profile's 'rXYZ' tag is of type 0x69742773, not 'XYZ', and it has no 'A2B0' tag");
        Ignored(
            new TestProfileBuilder("RGB ").Class("    "),
            3,
            "the profile is of class 0x20202020, and an image's must be scnr, mntr, prtr or spac");
    }

    [Fact]
    public void TheChecksOfIC02ComeFirst()
    {
        Ignored(new TestProfileBuilder("RGB ").Tags(("wtpt", "XYZ ")).Signature("abcd"), 3, "the profile is damaged: it has no 'acsp' signature");
        Ignored(new TestProfileBuilder("RGB ").Tags(("wtpt", "XYZ ")).TagCount(13), 3, "the profile is damaged: its tag table runs past its end");
    }

    [Fact]
    public void ARealProfileWithoutATagIsIgnored()
    {
        Ignored(
            TestProfiles.RenameTag(TestProfiles.DisplayP3V2, "bTRC", "bTRX"),
            3,
            "the profile has no 'bTRC' tag, and no 'A2B0' tag, to draw its colours");
        Ignored(TestProfiles.RenameTag(TestProfiles.Cmyk, "A2B0", "A2B1"), 4, "the profile has no 'A2B0' tag to draw its colours");
        Ignored(
            TestProfiles.RenameTag(TestProfiles.Grey, "kTRC", "kTRX"),
            1,
            "the profile has no 'kTRC' tag, and no 'A2B0' tag, to draw its colours");
    }

    [Fact]
    public void TheRgbHelperRefusesToTakeOutATagItLacks()
    {
        var error = Assert.Throws<ArgumentException>(() => Rgb(("kTRC", null)));

        Assert.Equal("changes", error.ParamName);
        Assert.StartsWith("The profile has no 'kTRC' tag to take out.", error.Message, StringComparison.Ordinal);
    }

    // An RGB profile with wtpt, then the matrix and curves it draws its colours with (spec IC-06), each change giving a
    // tag a type, added at the end when it isn't there, or taking it out when the type is null; a tag it lacks can't be
    // taken out.
    private static TestProfileBuilder Rgb(params (string Signature, string? Type)[] changes)
    {
        var tags = new List<(string Signature, string Type)>
        {
            ("wtpt", "XYZ "), ("rXYZ", "XYZ "), ("gXYZ", "XYZ "), ("bXYZ", "XYZ "), ("rTRC", "curv"), ("gTRC", "curv"), ("bTRC", "curv"),
        };
        foreach (var (signature, type) in changes)
        {
            var index = tags.FindIndex(tag => tag.Signature == signature);
            if (type is null && index < 0)
            {
                throw new ArgumentException($"The profile has no '{signature}' tag to take out.", nameof(changes));
            }

            if (type is null)
            {
                tags.RemoveAt(index);
            }
            else if (index >= 0)
            {
                tags[index] = (signature, type);
            }
            else
            {
                tags.Add((signature, type));
            }
        }

        return new TestProfileBuilder("RGB ").Tags([.. tags]);
    }

    private static void Kept(TestProfileBuilder builder, int components)
    {
        var profile = IccProfile.Check(builder.Build(), components, out var problem);

        Assert.Null(problem);
        Assert.NotNull(profile);
    }

    private static void Ignored(TestProfileBuilder builder, int components, string reason) =>
        Ignored(builder.Build(), components, reason);

    private static void Ignored(byte[] bytes, int components, string reason)
    {
        var profile = IccProfile.Check(bytes, components, out var problem);

        Assert.Null(profile);
        Assert.Equal(reason, problem);
    }
}
