using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Maviray.Pdf.Tests.Writer;

/// <summary>
/// Reads back a file the writer wrote with object streams (spec OS-01, OS-02): the <c>startxref</c> offset, the
/// cross-reference stream's dictionary and entries, and each object stream. It asserts the layout while it parses: the
/// cross-reference stream is the last object, followed by <c>startxref</c> and <c>%%EOF</c> with no trailer, and every
/// stream's data is followed by <c>endstream</c>. Compressed data is inflated.
/// </summary>
internal sealed class ObjectStreamFile
{
    private static readonly Regex WidthsPattern = new(@"/W \[(\d+) (\d+) (\d+)\]", RegexOptions.CultureInvariant);
    private static readonly Regex LengthPattern = new(@"/Length (\d+)", RegexOptions.CultureInvariant);
    private static readonly Regex CountPattern = new(@"/N (\d+)", RegexOptions.CultureInvariant);
    private static readonly Regex FirstPattern = new(@"/First (\d+)", RegexOptions.CultureInvariant);
    private static readonly Regex ObjectHeader = new(@"^(\d+) 0 obj\n$", RegexOptions.CultureInvariant);

    private ObjectStreamFile(string text, long startXref, string dictionary, int[] widths, IReadOnlyList<CrossReferenceStreamEntry> entries, byte[] rawEntries)
    {
        Text = text;
        StartXref = startXref;
        Dictionary = dictionary;
        Widths = widths;
        Entries = entries;
        RawEntries = rawEntries;
    }

    /// <summary>The whole file as Latin-1 text: one character per byte.</summary>
    public string Text { get; }

    public long StartXref { get; }

    /// <summary>The cross-reference stream's dictionary, from <c>&lt;&lt;</c> to <c>&gt;&gt;</c>.</summary>
    public string Dictionary { get; }

    /// <summary>The three numbers of <c>/W</c>.</summary>
    public int[] Widths { get; }

    /// <summary>The entries, indexed by object number.</summary>
    public IReadOnlyList<CrossReferenceStreamEntry> Entries { get; }

    /// <summary>The cross-reference stream's data, inflated when it is compressed.</summary>
    public byte[] RawEntries { get; }

    public static ObjectStreamFile Parse(byte[] file)
    {
        var text = Encoding.Latin1.GetString(file);

        var keyword = text.LastIndexOf("startxref\n", StringComparison.Ordinal);
        Assert.True(keyword >= 0, "The file has no startxref.");
        var numberStart = keyword + "startxref\n".Length;
        var numberEnd = text.IndexOf('\n', numberStart);
        var startXref = long.Parse(text[numberStart..numberEnd], CultureInfo.InvariantCulture);
        Assert.Equal("%%EOF\n", text[(numberEnd + 1)..]);

        var (_, dictionary, data, end) = ReadStream(text, checked((int)startXref));
        Assert.Equal(keyword, end);
        Assert.Contains("/Type /XRef", dictionary, StringComparison.Ordinal);

        var widthsMatch = WidthsPattern.Match(dictionary);
        Assert.True(widthsMatch.Success, $"The cross-reference stream has no /W of three numbers: {dictionary}");
        int[] widths = [.. Enumerable.Range(1, 3).Select(group => int.Parse(widthsMatch.Groups[group].Value, CultureInfo.InvariantCulture))];
        var entrySize = widths.Sum();
        Assert.Equal(0, data.Length % entrySize);

        var entries = new List<CrossReferenceStreamEntry>();
        for (var position = 0; position < data.Length; position += entrySize)
        {
            var type = (int)Field(data, position, widths[0]);
            var second = Field(data, position + widths[0], widths[1]);
            var third = (int)Field(data, position + widths[0] + widths[1], widths[2]);
            entries.Add(new CrossReferenceStreamEntry(type, second, third));
        }

        return new ObjectStreamFile(text, startXref, dictionary, widths, entries, data);
    }

    /// <summary>
    /// Object stream <paramref name="number"/>: its dictionary, its data, inflated when it is compressed, and the pairs of
    /// its header, each an object number and its offset from <c>/First</c>.
    /// </summary>
    public (string Dictionary, byte[] Data, IReadOnlyList<(int Number, int Offset)> Pairs) ObjectStream(int number)
    {
        var entry = Entries[number];
        Assert.True(entry.Type == 1, $"Object {number} isn't at the top level: {entry}");
        var (header, dictionary, data, _) = ReadStream(Text, checked((int)entry.Field2));
        Assert.Equal(number, header);
        Assert.Contains("/Type /ObjStm", dictionary, StringComparison.Ordinal);

        var count = int.Parse(CountPattern.Match(dictionary).Groups[1].Value, CultureInfo.InvariantCulture);
        var first = int.Parse(FirstPattern.Match(dictionary).Groups[1].Value, CultureInfo.InvariantCulture);
        var pairsText = Encoding.Latin1.GetString(data, 0, first);
        Assert.EndsWith("\n", pairsText, StringComparison.Ordinal);
        var numbers = pairsText[..^1].Split(' ');
        Assert.Equal(count * 2, numbers.Length);
        var pairs = new List<(int Number, int Offset)>();
        for (var i = 0; i < numbers.Length; i += 2)
        {
            pairs.Add((int.Parse(numbers[i], CultureInfo.InvariantCulture), int.Parse(numbers[i + 1], CultureInfo.InvariantCulture)));
        }

        return (dictionary, data, pairs);
    }

    /// <summary>
    /// The text of object <paramref name="number"/>: at the top level, from its offset to the end of <c>endobj</c>; in an
    /// object stream, its bytes there, with the LF that follows it.
    /// </summary>
    public string ObjectText(int number)
    {
        var entry = Entries[number];
        if (entry.Type == 1)
        {
            var start = checked((int)entry.Field2);
            var end = Text.IndexOf("\nendobj\n", start, StringComparison.Ordinal);
            return Text[start..(end + "\nendobj\n".Length)];
        }

        Assert.True(entry.Type == 2, $"Object {number} is free: {entry}");
        var (dictionary, data, pairs) = ObjectStream(checked((int)entry.Field2));
        var first = int.Parse(FirstPattern.Match(dictionary).Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.Equal(number, pairs[entry.Field3].Number);
        var from = first + pairs[entry.Field3].Offset;
        var to = entry.Field3 + 1 < pairs.Count ? first + pairs[entry.Field3 + 1].Offset : data.Length;
        return Encoding.Latin1.GetString(data, from, to - from);
    }

    // A stream object at offset: its number, its dictionary, its data, inflated when it has /Filter /FlateDecode, and the
    // index just after its endobj.
    private static (int Number, string Dictionary, byte[] Data, int End) ReadStream(string text, int offset)
    {
        var dictionaryStart = text.IndexOf(" 0 obj\n", offset, StringComparison.Ordinal) + " 0 obj\n".Length;
        var header = ObjectHeader.Match(text[offset..dictionaryStart]);
        Assert.True(header.Success, $"No object starts at offset {offset}.");

        var dictionaryEnd = text.IndexOf(">>\nstream\n", dictionaryStart, StringComparison.Ordinal) + ">>".Length;
        var dictionary = text[dictionaryStart..dictionaryEnd];
        var length = int.Parse(LengthPattern.Match(dictionary).Groups[1].Value, CultureInfo.InvariantCulture);
        var dataStart = dictionaryEnd + "\nstream\n".Length;
        Assert.Equal("\nendstream\nendobj\n", text.Substring(dataStart + length, "\nendstream\nendobj\n".Length));

        var raw = Encoding.Latin1.GetBytes(text.Substring(dataStart, length));
        var data = dictionary.Contains("/Filter /FlateDecode", StringComparison.Ordinal) ? Inflate(raw) : raw;
        var number = int.Parse(header.Groups[1].Value, CultureInfo.InvariantCulture);
        return (number, dictionary, data, dataStart + length + "\nendstream\nendobj\n".Length);
    }

    private static long Field(byte[] data, int start, int width)
    {
        long value = 0;
        for (var i = 0; i < width; i++)
        {
            value = (value << 8) | data[start + i];
        }

        return value;
    }

    private static byte[] Inflate(byte[] compressed)
    {
        using var inflater = new ZLibStream(new MemoryStream(compressed), CompressionMode.Decompress);
        var result = new MemoryStream();
        inflater.CopyTo(result);
        return result.ToArray();
    }
}
