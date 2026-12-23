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

    private static void Ignored(TestProfileBuilder builder, int components, string reason)
    {
        var profile = IccProfile.Check(builder.Build(), components, out var problem);

        Assert.Null(profile);
        Assert.Equal(reason, problem);
    }
}
