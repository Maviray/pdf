using System.Text;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

// A PNG's XObject (spec IM-06): passed through with the PNG predictor, or decoded into colour samples and a soft mask.
// The files are uncompressed, so decoded data reads as it is.
public sealed class PngXObjectTests
{
    public static TheoryData<int, int> PassingThrough => new()
    {
        { 0, 1 }, { 0, 2 }, { 0, 4 }, { 0, 8 }, { 0, 16 }, { 2, 8 }, { 2, 16 }, { 3, 1 }, { 3, 2 }, { 3, 4 }, { 3, 8 },
    };

    [Theory]
    [MemberData(nameof(PassingThrough))]
    public void APngPdfCanReadPassesThrough(int type, int depth)
    {
        var builder = Pixels(new TestPngBuilder(10, 7, type, depth), depth, 2);
        if (type == 3)
        {
            builder.Palette((255, 0, 0), (0, 255, 0));
        }

        var image = PngImage.Read(builder.Build());
        var (text, _) = Written(image);

        var space = type switch { 0 => "/DeviceGray", 2 => "/DeviceRGB", _ => "[/Indexed /DeviceRGB 1 <FF000000FF00>]" };
        var colours = type == 2 ? 3 : 1;
        var data = Encoding.Latin1.GetString(image.ImageData.Span);
        Assert.Contains(
            $"<</Type /XObject /Subtype /Image /Width 10 /Height 7 /ColorSpace {space} /BitsPerComponent {depth} " +
            $"/DecodeParms <</Predictor 15 /Colors {colours} /BitsPerComponent {depth} /Columns 10>> /Length {image.ImageData.Length} /Filter /FlateDecode>>\nstream\n{data}\nendstream",
            text,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("grey with alpha", 4, 8, false)]
    [InlineData("grey with alpha", 4, 16, false)]
    [InlineData("rgb with alpha", 6, 8, false)]
    [InlineData("rgb with alpha", 6, 16, false)]
    [InlineData("grey with alpha", 4, 8, true)]
    [InlineData("grey with alpha", 4, 16, true)]
    [InlineData("rgb with alpha", 6, 8, true)]
    [InlineData("rgb with alpha", 6, 16, true)]
    [InlineData("grey with tRNS", 0, 8, false)]
    [InlineData("rgb with tRNS", 2, 8, false)]
    [InlineData("palette with tRNS", 3, 4, false)]
    [InlineData("grey, interlaced", 0, 1, true)]
    [InlineData("rgb, interlaced", 2, 16, true)]
    [InlineData("palette, interlaced", 3, 2, true)]
    public void DecodingSplitsColourAndMask(string kind, int type, int depth, bool interlaced)
    {
        var builder = Pixels(new TestPngBuilder(10, 7, type, depth, interlaced), depth, type == 3 ? 3 : 2);
        if (type == 3)
        {
            builder.Palette((255, 0, 0), (0, 255, 0), (0, 0, 255));
        }

        switch (kind)
        {
            case "grey with tRNS":
                builder.Transparency(builder.Samples![3]);
                break;
            case "rgb with tRNS":
                builder.Transparency(builder.Samples![3], builder.Samples[4], builder.Samples[5]);
                break;
            case "palette with tRNS":
                builder.Transparency(0, 128);
                break;
        }

        var image = PngImage.Read(builder.Build());
        var (text, objects) = Written(image);

        var space = type switch { 0 or 4 => "/DeviceGray", 2 or 6 => "/DeviceRGB", _ => "[/Indexed /DeviceRGB 2 <FF000000FF000000FF>]" };
        var (colour, mask, maskBits) = Expected(builder, image);
        var hasMask = mask is not null;
        Assert.Contains(
            $"<</Type /XObject /Subtype /Image /Width 10 /Height 7 /ColorSpace {space} /BitsPerComponent {depth}{(hasMask ? " /SMask 2 0 R" : "")} " +
            $"/Length {colour.Length}>>\nstream\n{Encoding.Latin1.GetString(colour)}\nendstream",
            objects[1],
            StringComparison.Ordinal);
        Assert.Equal(hasMask ? 2 : 1, objects.Count);
        if (hasMask)
        {
            Assert.Contains(
                $"<</Type /XObject /Subtype /Image /Width 10 /Height 7 /ColorSpace /DeviceGray /BitsPerComponent {maskBits} " +
                $"/Length {mask!.Length}>>\nstream\n{Encoding.Latin1.GetString(mask)}\nendstream",
                objects[2],
                StringComparison.Ordinal);
        }

        Assert.DoesNotContain("/DecodeParms", text, StringComparison.Ordinal);
    }

    [Fact]
    public void EachFilterDecodes()
    {
        var builder = Pixels(new TestPngBuilder(10, 10, 2, 8, interlaced: true), 8, 2).Filters(0, 1, 2, 3, 4);

        var image = PngImage.Read(builder.Build());

        Assert.Equal(Expected(builder, image).Colour, PngDecoder.Decode(image).Colour);
    }

    [Fact]
    public void AKeyIsComparedAtItsBitDepth()
    {
        var image = PngImage.Read(new TestPngBuilder(2, 1, 0, 16).Pixels([0x1234, 0x12FF]).Transparency(0x1234).Build());

        var (_, mask, bits) = PngDecoder.Decode(image);

        Assert.Equal(new byte[] { 0, 255 }, mask);
        Assert.Equal(8, bits);
    }

    [Fact]
    public void AShortPaletteTransparencyLeavesTheRestOpaque()
    {
        var image = PngImage.Read(new TestPngBuilder(4, 1, 3, 8).Palette((1, 1, 1), (2, 2, 2), (3, 3, 3), (4, 4, 4)).Transparency(0, 128).Pixels([0, 1, 2, 3]).Build());

        Assert.Equal(new byte[] { 0, 128, 255, 255 }, PngDecoder.Decode(image).Mask);
    }

    [Fact]
    public void ASubByteRowIsPaddedWithZeros()
    {
        var image = PngImage.Read(new TestPngBuilder(5, 2, 0, 1, interlaced: true).Pixels([1, 1, 1, 1, 1, 1, 1, 1, 1, 1]).Build());

        Assert.Equal(new byte[] { 0xF8, 0xF8 }, PngDecoder.Decode(image).Colour);
    }

    [Theory]
    [InlineData(1, 1, 2, 8)]
    [InlineData(3, 2, 2, 8)]
    [InlineData(9, 9, 2, 8)]
    [InlineData(1, 1, 0, 1)]
    [InlineData(3, 2, 0, 1)]
    [InlineData(9, 9, 0, 1)]
    public void TinyInterlacedImagesDecode(int width, int height, int type, int depth)
    {
        var builder = Pixels(new TestPngBuilder(width, height, type, depth, interlaced: true), depth, 2);

        var image = PngImage.Read(builder.Build());

        Assert.Equal(Expected(builder, image).Colour, PngDecoder.Decode(image).Colour);
    }

    /// <summary>Seeded samples up to the bit depth's largest, or below <paramref name="paletteEntries"/> for a palette.</summary>
    private static TestPngBuilder Pixels(TestPngBuilder builder, int depth, int paletteEntries)
    {
        var random = new Random(84);
        var top = builder.ColourType == 3 ? paletteEntries : 1 << depth;
        return builder.Pixels([.. Enumerable.Range(0, builder.Width * builder.Height * builder.Channels).Select(_ => (ushort)random.Next(top))]);
    }

    /// <summary>What decoding gives, computed from the builder's samples: the colour channels packed at the bit depth in
    /// rows padded with 0, and the mask from the alpha channel or from tRNS (IM-06).</summary>
    private static (byte[] Colour, byte[]? Mask, int MaskBits) Expected(TestPngBuilder builder, PngImage image)
    {
        var header = image.Header;
        var colourChannels = header.HasAlpha ? builder.Channels - 1 : builder.Channels;
        var pixels = builder.Samples!.Chunk(builder.Channels).ToArray();
        var transparency = image.Transparency.ToArray();
        var alphas = pixels.Select(AlphaOf).ToArray();
        var samples = DecodedPixels.WithHiddenColours(pixels, alphas, header.Width, colourChannels).SelectMany(pixel => pixel).ToArray();
        var rowBytes = ((header.Width * colourChannels * header.BitDepth) + 7) / 8;
        var colour = new byte[rowBytes * header.Height];
        byte[]? mask = header.HasAlpha ? new byte[header.Width * header.Height * header.BitDepth / 8] : image.Transparency.IsEmpty ? null : new byte[header.Width * header.Height];
        for (var y = 0; y < header.Height; y++)
        {
            for (var x = 0; x < header.Width; x++)
            {
                var pixel = ((y * header.Width) + x) * builder.Channels;
                for (var channel = 0; channel < colourChannels; channel++)
                {
                    var value = samples[pixel + channel];
                    var index = (x * colourChannels) + channel;
                    if (header.BitDepth == 16)
                    {
                        colour[(y * rowBytes) + (index * 2)] = (byte)(value >> 8);
                        colour[(y * rowBytes) + (index * 2) + 1] = (byte)value;
                    }
                    else if (header.BitDepth == 8)
                    {
                        colour[(y * rowBytes) + index] = (byte)value;
                    }
                    else
                    {
                        var bit = index * header.BitDepth;
                        colour[(y * rowBytes) + (bit / 8)] |= (byte)(value << (8 - header.BitDepth - (bit % 8)));
                    }
                }

                if (header.HasAlpha)
                {
                    var alpha = alphas[(y * header.Width) + x];
                    if (header.BitDepth == 16)
                    {
                        mask![(((y * header.Width) + x) * 2)] = (byte)(alpha >> 8);
                        mask[(((y * header.Width) + x) * 2) + 1] = (byte)alpha;
                    }
                    else
                    {
                        mask![(y * header.Width) + x] = (byte)alpha;
                    }
                }
                else if (mask is not null)
                {
                    mask[(y * header.Width) + x] = (byte)alphas[(y * header.Width) + x];
                }
            }
        }

        return (colour, mask, header.HasAlpha ? header.BitDepth : 8);

        ushort AlphaOf(ushort[] pixel) => header.ColourType switch
        {
            4 or 6 => pixel[^1],
            _ when transparency.Length == 0 => 255,
            3 => pixel[0] < transparency.Length ? transparency[pixel[0]] : (ushort)255,
            _ => Enumerable.Range(0, pixel.Length).All(c => pixel[c] == ((transparency[c * 2] << 8) | transparency[(c * 2) + 1]))
                ? (ushort)0
                : (ushort)255,
        };
    }

    /// <summary>The image written alone into an uncompressed file: its text, and each object's text by number.</summary>
    private static (string Text, Dictionary<int, string> Objects) Written(PngImage image)
    {
        var destination = new MemoryStream();
        using (var file = new PdfFileWriter(destination, new PdfWriterOptions { CompressionLevel = System.IO.Compression.CompressionLevel.NoCompression }))
        {
            var reference = file.Reserve();
            image.Write(file, reference, null);
            file.Close(reference);
        }

        var bytes = destination.ToArray();
        var structure = PdfFileStructure.Parse(bytes);
        var objects = Enumerable.Range(1, structure.Offsets.Count - 1).ToDictionary(number => number, structure.ObjectText);
        return (Encoding.Latin1.GetString(bytes), objects);
    }
}
