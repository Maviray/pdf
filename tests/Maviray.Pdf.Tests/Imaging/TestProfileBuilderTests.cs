using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class TestProfileBuilderTests
{
    [Theory]
    [InlineData("GRAY")]
    [InlineData("RGB ")]
    [InlineData("CMYK")]
    public void TheDefaultTagIsAnA2B0(string space)
    {
        var bytes = new TestProfileBuilder(space).Build();

        Assert.Equal(164, bytes.Length);
        Assert.Equal(164u, BinaryPrimitives.ReadUInt32BigEndian(bytes));
        Assert.Equal(1u, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(128)));
        AssertEntry(bytes, 132, "A2B0", 144, 20);
        Assert.Equal("mft2", Encoding.ASCII.GetString(bytes, 144, 4));
        Assert.All(bytes[148..164], b => Assert.Equal(0, b));
    }

    [Fact]
    public void TagsAreLaidOutInTheirOrder()
    {
        var bytes = new TestProfileBuilder("RGB ").Tags(("rXYZ", "XYZ "), ("rTRC", "curv"), ("kTRC", "para")).Build();

        // 132 bytes, then 12 for each entry and 20 for each tag's data.
        Assert.Equal(228, bytes.Length);
        Assert.Equal(228u, BinaryPrimitives.ReadUInt32BigEndian(bytes));
        Assert.Equal(3u, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(128)));
        AssertEntry(bytes, 132, "rXYZ", 168, 20);
        AssertEntry(bytes, 144, "rTRC", 188, 20);
        AssertEntry(bytes, 156, "kTRC", 208, 20);
        Assert.Equal("XYZ ", Encoding.ASCII.GetString(bytes, 168, 4));
        Assert.Equal("curv", Encoding.ASCII.GetString(bytes, 188, 4));
        Assert.Equal("para", Encoding.ASCII.GetString(bytes, 208, 4));
    }

    [Fact]
    public void ShareDataTakesTheOthersOffsetAndSize()
    {
        var builder = new TestProfileBuilder("RGB ").Tags(("rTRC", "curv"), ("gTRC", "para")).ShareData("gTRC", "rTRC");

        var bytes = builder.Build();

        Assert.Equal(196, bytes.Length);
        AssertEntry(bytes, 132, "rTRC", 156, 20);
        AssertEntry(bytes, 144, "gTRC", 156, 20);
        Assert.Throws<ArgumentException>(() => builder.ShareData("bTRC", "rTRC"));
    }

    [Fact]
    public void ShareDataNamesTheParameterWhoseTagIsMissing()
    {
        var builder = new TestProfileBuilder("RGB ").Tags(("rTRC", "curv"), ("gTRC", "para"));

        Assert.Equal("signature", Assert.Throws<ArgumentException>(() => builder.ShareData("bTRC", "rTRC")).ParamName);
        Assert.Equal("with", Assert.Throws<ArgumentException>(() => builder.ShareData("gTRC", "bTRC")).ParamName);
    }

    private static void AssertEntry(byte[] bytes, int entry, string signature, uint offset, uint size)
    {
        Assert.Equal(signature, Encoding.ASCII.GetString(bytes, entry, 4));
        Assert.Equal(offset, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(entry + 4)));
        Assert.Equal(size, BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(entry + 8)));
    }
}
