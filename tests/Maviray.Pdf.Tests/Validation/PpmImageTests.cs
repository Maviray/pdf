namespace Maviray.Pdf.Tests.Validation;

public sealed class PpmImageTests
{
    [Fact]
    public void ParsesABinaryP6Image()
    {
        byte[] bytes = [.. "P6\n2 1\n255\n"u8, 0xFF, 0x00, 0x00, 0x00, 0x00, 0xFF];

        var image = PpmImage.Parse(bytes);

        Assert.Equal(2, image.Width);
        Assert.Equal(1, image.Height);
        Assert.Equal(((byte)255, (byte)0, (byte)0), image.GetPixel(0, 0));
        Assert.Equal(((byte)0, (byte)0, (byte)255), image.GetPixel(1, 0));
    }

    [Fact]
    public void WritesItselfBack()
    {
        var image = PpmImage.Parse([.. "P6 2 1 255 "u8, 1, 2, 3, 4, 5, 6]);

        Assert.Equal("P6\n2 1\n255\n"u8.ToArray().Concat(new byte[] { 1, 2, 3, 4, 5, 6 }), image.ToBytes());
        Assert.True(PpmImage.Parse(image.ToBytes()).IsSameAs(image));
    }

    [Fact]
    public void ComparesSizesAndPixels()
    {
        static PpmImage Image(string size, params byte[] pixels) =>
            PpmImage.Parse([.. System.Text.Encoding.ASCII.GetBytes($"P6\n{size}\n255\n"), .. pixels]);

        var image = Image("2 1", 1, 2, 3, 4, 5, 6);

        Assert.True(image.IsSameAs(image));
        Assert.True(image.IsSameAs(Image("2 1", 1, 2, 3, 4, 5, 6)));
        Assert.True(image.IsSameAs(Image("2  1", 1, 2, 3, 4, 5, 6, 7))); // another header, and a byte behind the pixels
        Assert.False(image.IsSameAs(Image("1 2", 1, 2, 3, 4, 5, 6)));
        Assert.False(image.IsSameAs(Image("1 1", 1, 2, 3)));
        Assert.False(Image("1 1", 1, 2, 3).IsSameAs(image));
        Assert.False(image.IsSameAs(Image("2 1", 0, 2, 3, 4, 5, 6)));
        Assert.False(image.IsSameAs(Image("2 1", 1, 2, 3, 4, 5, 7)));
    }

    [Fact]
    public void RefusesOtherFormats()
    {
        Assert.Throws<FormatException>(() => PpmImage.Parse("P3\n1 1\n255\n0 0 0\n"u8.ToArray()));
    }
}
