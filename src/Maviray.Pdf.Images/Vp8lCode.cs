namespace Maviray.Pdf.Imaging;

/// <summary>
/// One of the prefix codes of a WebP's lossless data (RFC 9649, section 3.7.2.1). A code of up to 8 bits is looked up; the
/// rest of a longer one is read a bit at a time. All of it is in one small array, because a file can have 327,680 of them.
/// </summary>
internal sealed class Vp8lCode
{
    private const int Longest = 15;
    private const int LookupBits = 8;

    // In the table: the symbol, and in the lowest four bits its length. This one stands for a longer code.
    private const ushort Longer = ushort.MaxValue;

    // The order in which a normal code gives the lengths of its own code, from RFC 9649, section 3.7.2.1.2
    // (THIRD-PARTY-NOTICES.md).
    private static readonly byte[] LengthOrder = [17, 18, 0, 1, 2, 3, 4, 5, 16, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];

    // The table; and with longer codes, for each of their lengths, its first code and where its symbols start, and the symbols.
    private readonly ushort[] _entries;
    private readonly int _mask;

    private Vp8lCode(ReadOnlySpan<byte> lengths)
    {
        Span<int> counts = stackalloc int[Longest + 1];
        var (used, last, longest) = (0, 0, 0);
        for (var symbol = 0; symbol < lengths.Length; symbol++)
        {
            if (lengths[symbol] is var length and > 0)
            {
                counts[length]++;
                used++;
                last = symbol;
                longest = Math.Max(longest, length);
            }
        }

        if (used == 1)
        {
            // It takes no bits, whatever its length.
            OnlySymbol = last;
            _entries = [(ushort)(last << 4)];
            return;
        }

        // Each length's first code, and how many codes of the longest length are left without a symbol.
        Span<int> next = stackalloc int[Longest + 1];
        var free = 1;
        for (var length = 1; length <= Longest; length++)
        {
            next[length] = (next[length - 1] + counts[length - 1]) << 1;
            free = (free << 1) - counts[length];
            if (free < 0)
            {
                break;
            }
        }

        if (free != 0)
        {
            throw WebPFile.Damaged("one of its prefix codes isn't complete");
        }

        var table = 1 << Math.Min(longest, LookupBits);
        _mask = table - 1;
        Span<int> places = stackalloc int[Longest + 2];
        var end = table;
        if (longest > LookupBits)
        {
            end += 2 * (Longest - LookupBits);
            for (var length = LookupBits + 1; length <= Longest; length++)
            {
                places[length] = end;
                end += counts[length];
            }
        }

        _entries = new ushort[end];
        if (longest > LookupBits)
        {
            _entries.AsSpan(0, table).Fill(Longer);
            for (var length = LookupBits + 1; length <= Longest; length++)
            {
                var about = AboutLength(length);
                (_entries[about], _entries[about + 1]) = ((ushort)next[length], (ushort)places[length]);
            }
        }

        for (var symbol = 0; symbol < lengths.Length; symbol++)
        {
            int length = lengths[symbol];
            if (length > LookupBits)
            {
                _entries[places[length]++] = (ushort)symbol;
            }
            else if (length > 0)
            {
                for (var at = Reversed(next[length]++, length); at < table; at += 1 << length)
                {
                    _entries[at] = (ushort)((symbol << 4) | length);
                }
            }
        }
    }

    /// <summary>The symbol of a code that has one, which takes no bits, or null.</summary>
    public int? OnlySymbol { get; }

    /// <summary>About how many bytes of memory the code takes.</summary>
    public int Size => 64 + (sizeof(ushort) * _entries.Length);

    /// <summary>Reads a code for <paramref name="count"/> symbols.</summary>
    /// <exception cref="InvalidDataException">The code is damaged.</exception>
    public static Vp8lCode ReadCode(Vp8lBitReader bits, int count)
    {
        Span<byte> lengths = stackalloc byte[Vp8lCodeGroup.MostSymbols];
        lengths = lengths[..count];
        if (bits.Read(1) != 0)
        {
            ReadSimple(bits, lengths);
        }
        else
        {
            ReadLengths(bits, lengths);
        }

        return new Vp8lCode(lengths);
    }

    /// <summary>Reads the next symbol.</summary>
    /// <exception cref="InvalidDataException">The data ends before it.</exception>
    public int ReadSymbol(Vp8lBitReader bits)
    {
        var entry = _entries[bits.Peek(LookupBits) & _mask];
        if (entry == Longer)
        {
            return ReadLonger(bits);
        }

        bits.Take(entry & 15);
        return entry >> 4;
    }

    // One symbol of 1 or 8 bits, and maybe one more. The same twice is one.
    private static void ReadSimple(Vp8lBitReader bits, Span<byte> lengths)
    {
        var two = bits.Read(1) != 0;
        Use(bits.Read(bits.Read(1) != 0 ? 8 : 1), lengths);
        if (two)
        {
            Use(bits.Read(8), lengths);
        }

        static void Use(int symbol, Span<byte> lengths)
        {
            if (symbol >= lengths.Length)
            {
                throw WebPFile.Damaged($"one of its prefix codes has symbol {symbol} of {lengths.Length}");
            }

            lengths[symbol] = 1;
        }
    }

    // The lengths of a normal code, which are coded themselves.
    private static void ReadLengths(Vp8lBitReader bits, Span<byte> lengths)
    {
        Span<byte> own = stackalloc byte[LengthOrder.Length];
        var given = 4 + bits.Read(4);
        foreach (var symbol in LengthOrder.AsSpan(0, given))
        {
            own[symbol] = (byte)bits.Read(3);
        }

        // The limit is on the symbols read, not on the lengths that they give.
        var code = new Vp8lCode(own);
        var left = bits.Read(1) == 0 ? lengths.Length : 2 + bits.Read(2 + (2 * bits.Read(3)));
        CheckRoom(left, 0, lengths.Length);
        byte last = 8;
        for (var at = 0; at < lengths.Length && left > 0; left--)
        {
            var symbol = code.ReadSymbol(bits);
            if (symbol < 16)
            {
                lengths[at++] = (byte)symbol;
                last = symbol > 0 ? (byte)symbol : last;
                continue;
            }

            var run = symbol switch
            {
                16 => 3 + bits.Read(2),
                17 => 3 + bits.Read(3),
                _ => 11 + bits.Read(7),
            };
            CheckRoom(run, at, lengths.Length);
            lengths.Slice(at, run).Fill(symbol == 16 ? last : (byte)0);
            at += run;
        }
    }

    private static void CheckRoom(int run, int at, int count)
    {
        if (run > count - at)
        {
            throw WebPFile.Damaged($"one of its prefix codes has more lengths than its {count} symbols");
        }
    }

    // A code's first bit is its highest, and the lowest that is read.
    private static int Reversed(int code, int length)
    {
        var reversed = 0;
        for (var bit = 0; bit < length; bit++)
        {
            reversed |= ((code >> bit) & 1) << (length - 1 - bit);
        }

        return reversed;
    }

    // Where the table says of a length over 8 its first code, and after it where its symbols start.
    private int AboutLength(int length) => _mask + 1 + (2 * (length - LookupBits - 1));

    private int ReadLonger(Vp8lBitReader bits)
    {
        // The codes of a length follow the shorter ones, so the first length whose codes reach this far is the one.
        var held = (int)bits.Peek(Longest);
        var code = Reversed(held & _mask, LookupBits);
        for (var length = LookupBits + 1; length <= Longest; length++)
        {
            code = (code << 1) | ((held >> (length - 1)) & 1);
            var about = AboutLength(length);
            var place = _entries[about + 1] + code - _entries[about];
            if (place < (length < Longest ? _entries[about + 3] : _entries.Length))
            {
                bits.Take(length);
                return _entries[place];
            }
        }

        throw new InvalidOperationException("A complete code has no such bits.");
    }
}
