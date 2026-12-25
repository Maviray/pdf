namespace Maviray.Pdf.Imaging;

/// <summary>A Huffman table of a JPEG (T.81, Annex C): the codes of each length, in order, and their symbols.</summary>
internal sealed class JpegHuffmanTable
{
    private const int LongestCode = 16;

    // Codes up to this long, most of a photo's, are found by their first bits at once.
    private const int LookupBits = 9;

    private readonly ushort[] _lookup = new ushort[1 << LookupBits];
    private readonly int[] _firstCodes = new int[LongestCode + 1];
    private readonly int[] _firstSymbols = new int[LongestCode + 1];
    private readonly byte[] _symbols;
    private readonly byte[] _counts;

    private JpegHuffmanTable(byte[] counts, byte[] symbols)
    {
        _counts = counts;
        _symbols = symbols;
    }

    /// <summary>
    /// The table with <paramref name="counts"/>, the number of codes of 1 to 16 bits, and <paramref name="symbols"/>, as
    /// many as they add up to. Null when the codes don't fit their lengths, or one would be all ones, which T.81 keeps
    /// free (C.2).
    /// </summary>
    public static JpegHuffmanTable? Create(ReadOnlySpan<byte> counts, ReadOnlySpan<byte> symbols)
    {
        var table = new JpegHuffmanTable(counts.ToArray(), symbols.ToArray());
        var (code, symbol) = (0, 0);
        for (var length = 1; length <= LongestCode; length++)
        {
            var count = counts[length - 1];
            table._firstCodes[length] = code;
            table._firstSymbols[length] = symbol;
            if (code + count > (1 << length) - 1)
            {
                return null;
            }

            for (var i = 0; i < count && length <= LookupBits; i++)
            {
                var entry = (ushort)((length << 8) | symbols[symbol + i]);
                table._lookup.AsSpan((code + i) << (LookupBits - length), 1 << (LookupBits - length)).Fill(entry);
            }

            symbol += count;
            code = (code + count) << 1;
        }

        return table;
    }

    /// <summary>
    /// The symbol of the code that <paramref name="bits"/>, the next 16, start with, and the code's
    /// <paramref name="length"/>; or -1 when they start with none.
    /// </summary>
    public int Find(int bits, out int length)
    {
        var entry = _lookup[bits >> (LongestCode - LookupBits)];
        if (entry != 0)
        {
            length = entry >> 8;
            return entry & 0xFF;
        }

        for (length = LookupBits + 1; length <= LongestCode; length++)
        {
            var place = (bits >> (LongestCode - length)) - _firstCodes[length];
            if (place >= 0 && place < _counts[length - 1])
            {
                return _symbols[_firstSymbols[length] + place];
            }
        }

        length = 0;
        return -1;
    }
}
