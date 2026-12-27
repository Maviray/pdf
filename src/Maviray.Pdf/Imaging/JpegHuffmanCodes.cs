namespace Maviray.Pdf.Imaging;

/// <summary>
/// Huffman codes made for an image's own symbols, from how often it has each: the shorter, the more often (T.81, K.2).
/// None is over 16 bits, or all ones, which T.81 keeps free (C.2).
/// </summary>
internal sealed class JpegHuffmanCodes
{
    private const int LongestCode = 16;

    // A symbol of its own beside the 256 that a byte holds, counted once. It gets the last of the longest codes, the one of
    // all ones, which is then left out.
    private const int Reserved = 256;

    private readonly (int Code, int Length)[] _codes = new (int Code, int Length)[Reserved];

    private JpegHuffmanCodes(byte[] counts, byte[] symbols)
    {
        (Counts, Symbols) = (counts, symbols);
        var (code, next) = (0, 0);
        for (var length = 1; length <= LongestCode; length++)
        {
            for (var i = 0; i < counts[length - 1]; i++)
            {
                _codes[symbols[next++]] = (code++, length);
            }

            code <<= 1;
        }
    }

    /// <summary>The number of codes of 1 to 16 bits, as <c>DHT</c> holds them.</summary>
    public byte[] Counts { get; }

    /// <summary>The symbols in the order of their codes, as <c>DHT</c> holds them.</summary>
    public byte[] Symbols { get; }

    /// <summary>The code of <paramref name="symbol"/>, of length 0 when it wasn't counted.</summary>
    public (int Code, int Length) this[int symbol] => _codes[symbol];

    /// <summary>
    /// The codes for <paramref name="counts"/>, how often each of the 256 symbols occurs, at least one of them once.
    /// </summary>
    public static JpegHuffmanCodes Create(ReadOnlySpan<int> counts)
    {
        var lengths = Lengths(counts);
        var ofLength = new int[lengths.Max() + 1];
        foreach (var length in lengths.Where(length => length > 0))
        {
            ofLength[length]++;
        }

        Shorten(ofLength);
        ofLength[Array.FindLastIndex(ofLength, count => count > 0)]--;

        // OrderBy keeps symbols whose codes are equally long in their own order.
        var symbols = Enumerable.Range(0, Reserved).Where(symbol => lengths[symbol] > 0).OrderBy(symbol => lengths[symbol]);
        return new JpegHuffmanCodes(
            [.. Enumerable.Range(1, LongestCode).Select(length => (byte)ofLength.ElementAtOrDefault(length))],
            [.. symbols.Select(symbol => (byte)symbol)]);
    }

    // T.81, Figure K.1: the two groups of symbols counted least are joined until one is left, and each time every code in
    // them grows by a bit. A group's count is at its first symbol, and following leads to its others.
    private static int[] Lengths(ReadOnlySpan<int> counts)
    {
        var groups = new long[Reserved + 1];
        for (var symbol = 0; symbol < Reserved; symbol++)
        {
            groups[symbol] = counts[symbol];
        }

        groups[Reserved] = 1;
        var lengths = new int[groups.Length];
        var following = new int[groups.Length];
        Array.Fill(following, -1);
        while (true)
        {
            var least = Least(groups, except: -1);
            var second = Least(groups, except: least);
            if (second < 0)
            {
                return lengths;
            }

            groups[least] += groups[second];
            groups[second] = 0;
            following[Lengthen(lengths, following, least)] = second;
            Lengthen(lengths, following, second);
        }
    }

    // The group counted least, and of equal ones the last, as K.2 says; or -1 when there is none.
    private static int Least(long[] groups, int except)
    {
        var least = -1;
        for (var i = 0; i < groups.Length; i++)
        {
            if (groups[i] > 0 && i != except && (least < 0 || groups[i] <= groups[least]))
            {
                least = i;
            }
        }

        return least;
    }

    // Returns the group's last symbol.
    private static int Lengthen(int[] lengths, int[] following, int symbol)
    {
        lengths[symbol]++;
        while (following[symbol] >= 0)
        {
            symbol = following[symbol];
            lengths[symbol]++;
        }

        return symbol;
    }

    // T.81, Figure K.3: of two codes over 16 bits that differ in their last bit, one takes the place of what they share, a bit
    // shorter; the other and a code from further up become that code's two continuations. The figure starts at 32 bits, but
    // counts of 1, 2, 3, 5 and so on give longer codes, so this starts at the longest there is.
    private static void Shorten(int[] ofLength)
    {
        for (var length = ofLength.Length - 1; length > LongestCode; length--)
        {
            while (ofLength[length] > 0)
            {
                var shorter = length - 2;
                while (ofLength[shorter] == 0)
                {
                    shorter--;
                }

                ofLength[length] -= 2;
                ofLength[length - 1]++;
                ofLength[shorter + 1] += 2;
                ofLength[shorter]--;
            }
        }
    }
}
