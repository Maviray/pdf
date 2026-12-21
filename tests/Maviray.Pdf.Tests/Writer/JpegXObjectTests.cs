using System.Text;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Tests.Imaging;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

// A JPEG's XObject (spec IM-05): the frame's size and colour space, and the image's data with DCTDecode.
public sealed class JpegXObjectTests
{
    [Theory]
    [InlineData("grey", "/ColorSpace /DeviceGray /BitsPerComponent 8")]
    [InlineData("rgb", "/ColorSpace /DeviceRGB /BitsPerComponent 8")]
    [InlineData("cmyk", "/ColorSpace /DeviceCMYK /BitsPerComponent 8 /Decode [1 0 1 0 1 0 1 0]")]
    [InlineData("rgb by its ids", "/ColorSpace /DeviceRGB /BitsPerComponent 8 /DecodeParms <</ColorTransform 0>>")]
    public void TheDictionaryIsTheFramesAndTheDataTheImages(string kind, string colour)
    {
        var builder = new TestJpegBuilder().Jfif().Exif(6).Tables();
        if (kind == "rgb by its ids")
        {
            builder = new TestJpegBuilder().Tables().Frame(48, 32, ids: [(byte)'R', (byte)'G', (byte)'B']);
        }
        else
        {
            builder.Frame(48, 32, kind switch { "grey" => 1, "cmyk" => 4, _ => 3 });
        }

        var image = JpegImage.Read(builder.Scan(1, 2, 0xFF, 0x00, 3).End().Build());
        var destination = new MemoryStream();
        using (var file = new PdfFileWriter(destination, new PdfWriterOptions()))
        {
            var reference = file.Reserve();
            image.Write(file, reference, null);
            file.Close(reference);
        }

        var data = Encoding.Latin1.GetString(image.Data.Span);
        var expected =
            $"<</Type /XObject /Subtype /Image /Width 48 /Height 32 {colour} /Length {image.Data.Length} /Filter /DCTDecode>>\nstream\n{data}\nendstream";
        Assert.Contains(expected, Encoding.Latin1.GetString(destination.ToArray()), StringComparison.Ordinal);
    }
}
