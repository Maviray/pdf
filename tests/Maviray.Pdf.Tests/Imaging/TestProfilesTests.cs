using System.Security.Cryptography;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class TestProfilesTests
{
    // The files of Compact ICC Profiles at commit bdd84663061bc4ae95ca70decff54f581e27f702 (P4.2 plan, ruling 1), and
    // the project's licence beside them. A replaced file fails here before any profile test can pass for the wrong
    // reason.
    [Theory]
    [InlineData("DisplayP3-v2-micro.icc", 456, "cdb9ed06df5cc3be0c24f097407a490daee8ffce764fa8ff1dd66c8b5a591eb7")]
    [InlineData("DisplayP3-v4.icc", 480, "cb51de38e482ee974c0c76b9689e16aad04bad16e226fed2f30c842d15ff3a3d")]
    [InlineData("sGrey-v4.icc", 360, "00c0f94e09127520a17dc0e1d9264b5702081d96dbdb1549ee88e3631ce42a9d")]
    [InlineData("CGATS001Compat-v2-micro.icc", 8_464, "73e1ba37d2bad5bab2a964f40a9eed96209666efc067c3322626214bbef234a0")]
    [InlineData("LICENSE", 6_552, "469d87b5fa48f8aaf69e25f4fcac3a309c97dbb7d561b917638abdb640e004d9")]
    public void EachProfileIsTheOneThePlanNames(string fileName, int length, string sha256)
    {
        var bytes = TestProfiles.Bytes(fileName);

        Assert.Equal(length, bytes.Length);
        Assert.Equal(sha256, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    [Fact]
    public void RenameTagChangesOneSignature()
    {
        var file = TestProfiles.DisplayP3V2;

        var renamed = TestProfiles.RenameTag(file, "bTRC", "bTRX");

        // bTRC's entry is the ninth, at 228.
        Assert.Equal(file.Length, renamed.Length);
        Assert.Equal("bTRX"u8.ToArray(), renamed[228..232]);
        Assert.Equal(file[..228], renamed[..228]);
        Assert.Equal(file[232..], renamed[232..]);
        Assert.Throws<ArgumentException>(() => TestProfiles.RenameTag(file, "A2B0", "A2B1"));
    }
}
