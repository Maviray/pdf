using System.Text;
using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Writer;

public sealed class ObjectStreamBufferTests
{
    // With AnObjectStreamIsWrittenWhenItFills, this shows the writer holds at most one object stream's objects (spec,
    // P4.1's row: memory held to one object stream).
    [Fact]
    public void AClearedBufferHoldsOnlyWhatIsAddedAfterIt()
    {
        using var buffer = new ObjectStreamBuffer();
        for (var number = 1; number <= 100; number++)
        {
            buffer.Add(number, new PdfDictionary().Set(new PdfName("K"), new PdfInteger(number)));
        }

        _ = buffer.ToStream();
        buffer.Clear();

        var index = buffer.Add(7, new PdfDictionary());
        var stream = buffer.ToStream();

        Assert.Equal(0, index);
        Assert.Equal(1, buffer.Count);
        Assert.Equal("<</Type /ObjStm /N 1 /First 4>>", Text(stream.Dictionary));
        Assert.Equal("7 0\n<<>>\n", Encoding.Latin1.GetString(stream.Data.Span));
    }

    private static string Text(PdfObject value)
    {
        var destination = new MemoryStream();
        using (var output = new PdfOutput(destination))
        {
            value.WriteTo(output);
            output.Flush();
        }

        return Encoding.Latin1.GetString(destination.ToArray());
    }
}
