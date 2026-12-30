namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Writes the bits of a WebP's lossless data (P4.11 plan, Task 2), the lowest first, and its prefix codes, by RFC 9649,
/// sections 3 and 3.7.2.
/// </summary>
internal sealed class TestBitWriter
{
    // The order in which a normal code gives the lengths of its own code, from RFC 9649, section 3.7.2.1.2
    // (THIRD-PARTY-NOTICES.md).
    private static readonly int[] LengthOrder = [17, 18, 0, 1, 2, 3, 4, 5, 16, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];

    private readonly List<byte> _bytes = [];
    private ulong _held;
    private int _count;

    /// <summary>The number of bits written so far.</summary>
    public int Length => (8 * _bytes.Count) + _count;

    public TestBitWriter Put(uint value, int count)
    {
        if (count is < 0 or > 32 || value >> 1 >> Math.Max(0, count - 1) != 0 || (count == 0 && value != 0))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"It doesn't fit in {count} bits.");
        }

        _held |= (ulong)value << _count;
        for (_count += count; _count >= 8; _count -= 8)
        {
            _bytes.Add((byte)_held);
            _held >>= 8;
        }

        return this;
    }

    /// <summary>Codes as <see cref="Codes"/> gives them.</summary>
    public TestBitWriter Put(params (uint Bits, int Count)[] codes)
    {
        foreach (var (bits, count) in codes)
        {
            Put(bits, count);
        }

        return this;
    }

    /// <summary>A simple code: one symbol, which takes no bits, or two of one bit each.</summary>
    public TestBitWriter PutSimpleCode(params int[] symbols)
    {
        Put(1, 1).Put((uint)symbols.Length - 1, 1);
        _ = symbols[0] < 2 ? Put(0, 1).Put((uint)symbols[0], 1) : Put(1, 1).Put((uint)symbols[0], 8);
        return symbols.Length == 1 ? this : Put((uint)symbols[1], 8);
    }

    /// <summary>The code whose symbols have <paramref name="lengths"/>, as a simple one where that is possible.</summary>
    public TestBitWriter PutCode(byte[] lengths)
    {
        int[] used = [.. Enumerable.Range(0, lengths.Length).Where(symbol => lengths[symbol] > 0)];
        return used.Length <= 2 && (used.Length == 0 || used[^1] < 256) ? PutSimpleCode(used.Length == 0 ? [0] : used) : PutNormalCode(lengths);
    }

    /// <summary>The code whose symbols have <paramref name="lengths"/>, as a normal one, with runs for equal lengths.</summary>
    public TestBitWriter PutNormalCode(byte[] lengths) => PutNormalCode([.. Runs(lengths)]);

    /// <summary>
    /// A normal code, by the symbols that give its lengths: 0 to 15 are lengths, 16 repeats the last that wasn't 0 for 3 to 6,
    /// 17 gives 3 to 10 zeros and 18 gives 11 to 138, by their extra bits.
    /// </summary>
    /// <param name="symbols">The symbols, with the value of their extra bits.</param>
    /// <param name="own">The lengths of the code that they are written with, or null for a flat one.</param>
    /// <param name="limit">The most symbols to read, and the bits that number takes, or null for no limit.</param>
    public TestBitWriter PutNormalCode((int Symbol, uint Extra)[] symbols, byte[]? own = null, (int Bits, int Symbols)? limit = null)
    {
        own ??= Flat([.. symbols.Select(item => item.Symbol).Distinct().Order()], LengthOrder.Length);
        Put(0, 1).Put((uint)LengthOrder.Length - 4, 4);
        foreach (var symbol in LengthOrder)
        {
            Put(own[symbol], 3);
        }

        _ = limit is { } most
            ? Put(1, 1).Put((uint)(most.Bits - 2) / 2, 3).Put((uint)most.Symbols - 2, most.Bits)
            : Put(0, 1);
        var codes = Codes(own);
        foreach (var (symbol, extra) in symbols)
        {
            Put(codes[symbol]).Put(extra, symbol switch { 16 => 2, 17 => 3, 18 => 7, _ => 0 });
        }

        return this;
    }

    /// <summary>The bits written so far, with zeros up to a whole byte.</summary>
    public byte[] ToArray() => _count == 0 ? [.. _bytes] : [.. _bytes, (byte)_held];

    /// <summary>
    /// Each symbol's code as it is written, its first bit lowest: canonical, by length and then by symbol. The only symbol of
    /// a code takes no bits.
    /// </summary>
    public static (uint Bits, int Count)[] Codes(byte[] lengths)
    {
        var codes = new (uint Bits, int Count)[lengths.Length];
        if (lengths.Count(length => length > 0) == 1)
        {
            return codes;
        }

        var next = 0u;
        for (var length = 1; length <= 15; length++)
        {
            next <<= 1;
            for (var symbol = 0; symbol < lengths.Length; symbol++)
            {
                if (lengths[symbol] == length)
                {
                    var bits = 0u;
                    for (var bit = 0; bit < length; bit++)
                    {
                        bits |= ((next >> bit) & 1) << (length - 1 - bit);
                    }

                    codes[symbol] = (bits, length);
                    next++;
                }
            }
        }

        return codes;
    }

    /// <summary>The lengths of a code whose symbols have them within one of each other.</summary>
    public static byte[] Flat(int[] symbols, int alphabet)
    {
        var lengths = new byte[alphabet];
        var most = symbols.Length == 1 ? 1 : int.Log2(symbols.Length - 1) + 1;
        var shorter = symbols.Length == 1 ? 0 : (1 << most) - symbols.Length;
        for (var i = 0; i < symbols.Length; i++)
        {
            lengths[symbols[i]] = (byte)(i < shorter ? most - 1 : most);
        }

        return lengths;
    }

    /// <summary>The lengths of a code of 1, 2, 3 bits and so on: to 15 at most, or 7 with a flat code after it.</summary>
    public static byte[] Skewed(int[] symbols, int alphabet)
    {
        if (symbols.Length < 3)
        {
            return Flat(symbols, alphabet);
        }

        var lengths = new byte[alphabet];
        var steps = symbols.Length <= 16 ? symbols.Length - 1 : 7;
        for (var i = 0; i < steps; i++)
        {
            lengths[symbols[i]] = (byte)(i + 1);
        }

        int[] rest = [.. Enumerable.Range(0, symbols.Length - steps)];
        var below = rest.Length == 1 ? [0] : Flat(rest, rest.Length);
        foreach (var i in rest)
        {
            lengths[symbols[steps + i]] = (byte)(steps + below[i]);
        }

        return lengths;
    }

    private static IEnumerable<(int Symbol, uint Extra)> Runs(byte[] lengths)
    {
        byte last = 8;
        for (var at = 0; at < lengths.Length;)
        {
            var length = lengths[at];
            var run = 1;
            while (at + run < lengths.Length && lengths[at + run] == length)
            {
                run++;
            }

            if (length == 0 && run >= 11)
            {
                run = Math.Min(run, 138);
                yield return (18, (uint)run - 11);
            }
            else if (length == 0 && run >= 3)
            {
                run = Math.Min(run, 10);
                yield return (17, (uint)run - 3);
            }
            else if (length == last && run >= 3)
            {
                run = Math.Min(run, 6);
                yield return (16, (uint)run - 3);
            }
            else
            {
                run = 1;
                yield return (length, 0);
            }

            last = length > 0 ? length : last;
            at += run;
        }
    }
}
