using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>Huffman codes made from an image's counts (spec JE-02; T.81, K.2; P4.7 plan, ruling 9).</summary>
public sealed class JpegHuffmanCodesTests
{
    [Fact]
    public void OneSymbolHasACodeOfOneBit()
    {
        var codes = JpegHuffmanCodes.Create(Counts((0, 7)));

        Assert.Equal([1, .. new byte[15]], codes.Counts);
        Assert.Equal([0], codes.Symbols);
        Assert.Equal((0, 1), codes[0]);
    }

    // Figure K.1 by hand, with the reserved symbol R counted once: 0 and R make 2; of the three groups of 2, that one and
    // 2 are taken first, not 1; they make 4, with 1 6, with F0 10, and with 5 all 20.
    [Fact]
    public void TiesTakeTheLargestSymbol()
    {
        var codes = JpegHuffmanCodes.Create(Counts((5, 10), (0xF0, 4), (1, 2), (2, 2), (0, 1)));

        Assert.Equal([1, 1, 1, 1, 1, .. new byte[11]], codes.Counts);
        Assert.Equal([5, 0xF0, 1, 2, 0], codes.Symbols);
        Assert.Equal((0b0, 1), codes[5]);
        Assert.Equal((0b10, 2), codes[0xF0]);
        Assert.Equal((0b110, 3), codes[1]);
        Assert.Equal((0b1110, 4), codes[2]);
        Assert.Equal((0b11110, 5), codes[0]);
    }

    // No tree of fewer than 4,181 symbols is deeper than 16, so none of these is adjusted. The reserved symbol is counted
    // once and has the longest code.
    [Fact]
    public void TheCodesAreAsShortAsHuffmansAre()
    {
        var random = new Random(233);
        for (var set = 0; set < 200; set++)
        {
            var symbols = random.Next(1, 257);
            var most = random.Next(1, (2_400 / symbols) + 1);
            var counts = new int[256];
            for (var i = 0; i < symbols; i++)
            {
                counts[random.Next(256)] = random.Next(1, most + 1);
            }

            var codes = JpegHuffmanCodes.Create(counts);

            var bits = Enumerable.Range(0, 256).Sum(symbol => counts[symbol] * codes[symbol].Length);
            Assert.Equal(ShortestBits([.. counts.Where(count => count > 0), 1]), bits + Enumerable.Range(0, 256).Max(symbol => codes[symbol].Length));
            AssertIsAWholeTable(counts, codes);
        }
    }

    // Each count is the sum of the two before it, the longest codes that a total allows: 18, 34 and 38 bits. T.81's Figure
    // K.3 starts at 32.
    [Theory]
    [InlineData(18)]
    [InlineData(34)]
    [InlineData(38)]
    public void NoCodePassesSixteenBits(int symbols)
    {
        var counts = new int[256];
        (counts[0], counts[1]) = (1, 2);
        for (var i = 2; i < symbols; i++)
        {
            counts[i] = counts[i - 1] + counts[i - 2];
        }

        var codes = JpegHuffmanCodes.Create(counts);

        AssertIsAWholeTable(counts, codes);
        Assert.Equal(16, codes[0].Length);
        for (var i = 1; i < symbols; i++)
        {
            Assert.True(codes[i].Length <= codes[i - 1].Length, $"symbol {i}, counted more often than {i - 1}, has a longer code");
        }
    }

    // The library's decoder takes the table, which has no code of all ones, and finds each symbol by its code.
    private static void AssertIsAWholeTable(int[] counts, JpegHuffmanCodes codes)
    {
        Assert.Equal(Enumerable.Range(0, 256).Where(symbol => counts[symbol] > 0), codes.Symbols.Select(symbol => (int)symbol).Order());
        var table = JpegHuffmanTable.Create(codes.Counts, codes.Symbols);
        Assert.NotNull(table);
        foreach (var symbol in codes.Symbols)
        {
            var (code, length) = codes[symbol];
            Assert.InRange(length, 1, 16);
            Assert.Equal(symbol, table.Find(code << (16 - length), out var found));
            Assert.Equal(length, found);
        }
    }

    // The bits of a Huffman tree: each time two are joined, one bit more for each symbol under them.
    private static int ShortestBits(int[] counts)
    {
        var queue = new PriorityQueue<int, int>(counts.Select(count => (count, count)));
        var bits = 0;
        while (queue.Count > 1)
        {
            var joined = queue.Dequeue() + queue.Dequeue();
            bits += joined;
            queue.Enqueue(joined, joined);
        }

        return bits;
    }

    private static int[] Counts(params (int Symbol, int Count)[] counted)
    {
        var counts = new int[256];
        foreach (var (symbol, count) in counted)
        {
            counts[symbol] = count;
        }

        return counts;
    }
}
