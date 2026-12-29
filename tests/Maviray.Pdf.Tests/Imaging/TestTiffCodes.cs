using System.IO.Compression;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Compresses bytes as TIFF 6.0 describes it (P4.13 plan, Task 1): PackBits by section 9, and LZW by section 13. Deflate is
/// .NET's own.
/// </summary>
internal static class TestTiffCodes
{
    private const int Clear = 256;
    private const int End = 257;

    /// <summary>Runs of three bytes and more, and the others as they are, each row on its own.</summary>
    public static byte[] PackBits(ReadOnlySpan<byte> bytes, int rowLength)
    {
        var packed = new List<byte>();
        for (var start = 0; start < bytes.Length; start += rowLength)
        {
            var row = bytes.Slice(start, rowLength);
            for (var at = 0; at < row.Length;)
            {
                var run = Run(row[at..]);
                if (run >= 3)
                {
                    packed.AddRange([(byte)(257 - run), row[at]]);
                    at += run;
                    continue;
                }

                var length = 1;
                while (length < 128 && at + length < row.Length && Run(row[(at + length)..]) < 3)
                {
                    length++;
                }

                packed.Add((byte)(length - 1));
                packed.AddRange(row.Slice(at, length));
                at += length;
            }
        }

        return [.. packed];

        static int Run(ReadOnlySpan<byte> bytes)
        {
            var length = 1;
            while (length < 128 && length < bytes.Length && bytes[length] == bytes[0])
            {
                length++;
            }

            return length;
        }
    }

    /// <summary>zlib data, which is TIFF's Deflate.</summary>
    public static byte[] Deflate(ReadOnlySpan<byte> bytes)
    {
        using var stream = new MemoryStream();
        using (var deflater = new ZLibStream(stream, CompressionLevel.Optimal, leaveOpen: true))
        {
            deflater.Write(bytes);
        }

        return stream.ToArray();
    }

    /// <summary>LZW codes, each width used one code early.</summary>
    /// <param name="bytes">The bytes to compress.</param>
    /// <param name="clearsFirst">Whether the codes start with a clear code, as section 13 asks for.</param>
    /// <param name="ends">Whether they end with an end code, as it asks for too.</param>
    /// <param name="last">The table's last entry before a clear code: 4094 as it asks for, or fewer.</param>
    public static byte[] Lzw(ReadOnlySpan<byte> bytes, bool clearsFirst = true, bool ends = true, int last = 4_094)
    {
        var writer = new TestTiffBitWriter();
        var table = new Dictionary<(int Prefix, byte Next), int>();
        var next = End + 1;
        if (clearsFirst)
        {
            writer.Put(Clear, 9);
        }

        var code = -1;
        foreach (var value in bytes)
        {
            if (code < 0)
            {
                code = value;
            }
            else if (table.TryGetValue((code, value), out var longer))
            {
                code = longer;
            }
            else
            {
                writer.Put(code, Width(next));
                table.Add((code, value), next++);
                if (next > last)
                {
                    writer.Put(Clear, Width(next));
                    table.Clear();
                    next = End + 1;
                }

                code = value;
            }
        }

        if (code >= 0)
        {
            writer.Put(code, Width(next++));
        }

        if (ends)
        {
            writer.Put(End, Width(next));
        }

        return writer.ToArray();

        // Of the code that is written once the table has every entry before this one.
        static int Width(int next) => next < 512 ? 9 : next < 1_024 ? 10 : next < 2_048 ? 11 : 12;
    }
}
