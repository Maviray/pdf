using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

public sealed class Crc32Tests
{
    [Fact]
    public void ItGivesTheCheckValues()
    {
        Assert.Equal(0xCBF43926u, Crc32.Compute("123456789"u8));
        Assert.Equal(0u, Crc32.Compute([]));
    }

    [Fact]
    public void ItAgreesWithTheBitwiseLoop()
    {
        var data = new byte[4096];
        new Random(84).NextBytes(data);
        for (var length = 0; length < data.Length; length += 97)
        {
            Assert.Equal(TestPngBuilder.Crc(data.AsSpan(0, length)), Crc32.Compute(data.AsSpan(0, length)));
        }
    }
}
