using System.Buffers.Binary;
using System.Text;
using Maviray.Pdf.Tests.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

// The committed sRGB profile (E-03). Setting MAVIRAY_PDF_WRITE_ICC_PROFILE=true rewrites it; the library must then be
// built again, because it holds the file as a resource.
public sealed class SrgbProfileTests
{
    private const string WriteVariable = "MAVIRAY_PDF_WRITE_ICC_PROFILE";
    private const string RepositoryPath = "src/Maviray.Pdf/Writer/sRGB.icc";

    private static readonly string FilePath = RepositoryFiles.PathOf(RepositoryPath);

    [Fact]
    public void TheCommittedProfileIsTheCalculatedOne()
    {
        var calculated = SrgbProfileCalculator.Calculate();
        if (Environment.GetEnvironmentVariable(WriteVariable) == "true")
        {
            File.WriteAllBytes(FilePath, calculated);
        }

        Assert.True(File.Exists(FilePath), $"{RepositoryPath} is missing. Run the tests with {WriteVariable}=true to write it.");
        Assert.Equal(calculated, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void TheResourceIsTheCommittedFile() => Assert.Equal(File.ReadAllBytes(FilePath), SrgbProfile.Data.ToArray());

    [Fact]
    public void ItIsAnRgbDisplayProfile()
    {
        var profile = SrgbProfile.Data.ToArray();

        Assert.Equal(2524, profile.Length);
        Assert.Equal(2524, BinaryPrimitives.ReadInt32BigEndian(profile));
        Assert.Equal([0x02, 0x10, 0x00, 0x00], profile[8..12]);
        Assert.Equal("mntrRGB XYZ ", Encoding.ASCII.GetString(profile, 12, 12));
        Assert.Equal("acsp", Encoding.ASCII.GetString(profile, 36, 4));
        Assert.Contains("No copyright, use freely", Encoding.ASCII.GetString(profile), StringComparison.Ordinal);
    }

    // The sRGB transfer function, calculated outside this project: black, both sides of the change from the straight
    // line to the power curve, the middle and white.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 5)]
    [InlineData(41, 203)]
    [InlineData(42, 208)]
    [InlineData(512, 14057)]
    [InlineData(1023, 65535)]
    public void TheCurveIsSrgb(int point, int expected)
    {
        var profile = SrgbProfile.Data.ToArray();
        foreach (var channel in new[] { "rTRC", "gTRC", "bTRC" })
        {
            var entry = Encoding.ASCII.GetString(profile).IndexOf(channel, StringComparison.Ordinal);
            var offset = BinaryPrimitives.ReadInt32BigEndian(profile.AsSpan(entry + 4));

            Assert.Equal("curv", Encoding.ASCII.GetString(profile, offset, 4));
            Assert.Equal(1024, BinaryPrimitives.ReadInt32BigEndian(profile.AsSpan(offset + 8)));
            Assert.Equal(expected, BinaryPrimitives.ReadUInt16BigEndian(profile.AsSpan(offset + 12 + (2 * point))));
        }
    }
}
