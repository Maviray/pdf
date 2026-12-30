using System.Buffers.Binary;
using System.Numerics;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A TIFF's fax data (spec TF-04): a row is the lengths of its runs, white and black in turn (ITU-T T.4), or the places where
/// its colour changes, told by those of the row above (T.6). White is 0. An end that the data states before the last row leaves
/// the rest white, as TIFF 6.0, section 11, has it. Data that only stops is damaged, as is a row that isn't as long as the strip
/// is wide.
/// </summary>
/// <param name="page">The page, one that <see cref="TiffPage.IsFax"/>.</param>
internal sealed class TiffFaxData(TiffPage page) : TiffData(page.SegmentName)
{
    // T.4's end of a line: at least so many zeros, and a 1. No other code has as many. T.6's end of a block is two of them.
    private const int LineEndZeros = 11;
    private const int EndOfBlock = 0x00_1001;
    private const int EndOfBlockBits = 24;

    // T.4, 4.1.4 and 4.2.4: so many line ends in a row are the end of a page.
    private const int LineEndsOfAPage = 6;

    // What starts a part that isn't compressed, among the codes of runs and among those of modes.
    private const int Uncompressed = 0b1111;
    private const int UncompressedRunBits = 12;
    private const int UncompressedModeBits = 10;

    private readonly int _width = page.SegmentWidth;

    private ReadOnlyMemory<byte> _data;

    // The next bit, from the start of the data.
    private long _next;

    // The FaxChanges of the row above and of this one.
    private int[] _above = new int[16];
    private int[] _changes = new int[16];
    private int _count;

    // The number of the row in its strip, from 1.
    private int _row;
    private bool _hasEnded;

    /// <summary>
    /// Whether the rows read have what every viewer gets right: no row is missing, nor a code, and no code is there for nothing.
    /// </summary>
    public bool IsPlain { get; private set; }

    /// <summary>The bytes that the rows read take.</summary>
    public int Used => (int)((_next + 7) / 8);

    private long Left => (8L * _data.Length) - _next;

    public override void Read(Span<byte> bytes)
    {
        bytes.Clear();
        for (; !bytes.IsEmpty; bytes = bytes[page.SegmentRowBytes..])
        {
            _row++;
            if (StartRow() is not { } byTheRowAbove)
            {
                continue;
            }

            if (byTheRowAbove)
            {
                ReadChanges();
            }
            else
            {
                ReadRuns();
            }

            EndRow();
            for (var i = 0; i < _count; i += 2)
            {
                Blacken(bytes, _changes[i], _changes[i + 1]);
            }
        }
    }

    protected override void Start(ReadOnlyMemory<byte> data)
    {
        (_data, _next, _row, _hasEnded, IsPlain, _count) = (data, 0, 0, false, true, 0);
        EndRow();
    }

    // Goes to the first code of the next row, and says whether it is coded by the one above it. Null if there is none, as the
    // data has stated its end.
    private bool? StartRow()
    {
        if (page.Compression == TiffPage.Huffman)
        {
            _next = (_next + 7) / 8 * 8;
        }

        var byTheRowAbove = page.Compression == TiffPage.Group4;
        if (byTheRowAbove)
        {
            _hasEnded |= Peek(EndOfBlockBits) == EndOfBlock;
        }
        else if (page.Compression == TiffPage.Group3 && !_hasEnded)
        {
            if (IsAtLineEnd(out var after))
            {
                _next = after;
                if (page.IsTwoDimensional)
                {
                    byTheRowAbove = Peek(1) == 0;
                    Skip(1);
                }

                _hasEnded = IsAtLineEnd(out after) && IsEnd(after);
            }
            else if (page.IsTwoDimensional)
            {
                throw WrongCode();
            }
        }

        if (_hasEnded)
        {
            IsPlain = false;
            return null;
        }

        (_above, _changes, _count) = (_changes, _above, 0);
        return byTheRowAbove;
    }

    private void ReadRuns()
    {
        var at = 0;
        for (var black = false; at < _width; black = !black)
        {
            at = Change(at, ReadRun(black, _width - at));
        }
    }

    // T.6, 2.2: from the place reached, a0 there, on.
    private void ReadChanges()
    {
        var (at, next) = (-1, 0);
        while (at < _width)
        {
            var black = _count % 2 != 0;
            next = FaxChanges.Next(_above, next, at, black);
            var from = Math.Max(at, 0);
            var mode = FaxCodes.FindMode(Peek(FaxCodes.ModeBits), out var length);
            Skip(length);
            switch (mode)
            {
                case FaxMode.None:
                    throw NoCode(FaxCodes.ModeBits, UncompressedModeBits);
                case FaxMode.Pass:
                    at = _above[next + 1];
                    IsPlain &= at < _width;
                    break;
                case FaxMode.Horizontal:
                    at = Change(from, ReadRun(black, _width - from));
                    at = Change(at, ReadRun(!black, _width - at));
                    break;
                default:
                    var run = (long)_above[next] + (int)mode - from;
                    at = run >= 0 && run <= _width - from ? Change(from, (int)run) : throw WrongCode();
                    break;
            }
        }
    }

    // The length of a run: any number of codes for a multiple of 64, and one for the rest. One fax server leaves the last out
    // at the end of a row. Where the others don't reach it, the next run has no code.
    private int ReadRun(bool black, int most)
    {
        for (var run = 0; ;)
        {
            var part = FaxCodes.FindRun(black, Peek(FaxCodes.RunBits), out var length);
            if (part < 0 && run > 0 && IsAtLineEnd(out _))
            {
                IsPlain = false;
                return run;
            }

            if (part < 0)
            {
                throw NoCode(FaxCodes.RunBits, UncompressedRunBits);
            }

            Skip(length);
            if (part > most - run)
            {
                throw WrongCode();
            }

            run += part;
            if (part < FaxCodes.Step)
            {
                return run;
            }
        }
    }

    // Ends a run that starts at a place, and gives the place after it. One of 0 pixels takes back the change before it.
    private int Change(int from, int run)
    {
        var to = from + run;
        if (to == _width)
        {
            return to;
        }

        if (run == 0 && (from > 0 || _count > 0))
        {
            IsPlain = false;
        }

        if (_count > 0 && _changes[_count - 1] == to)
        {
            _count--;
            return to;
        }

        if (_count + FaxChanges.Beyond == _changes.Length)
        {
            Array.Resize(ref _changes, 2 * _changes.Length);
        }

        _changes[_count++] = to;
        return to;
    }

    private void EndRow() => _changes.AsSpan(_count, FaxChanges.Beyond).Fill(_width);

    // Whether the data ends with the two line ends in a row before a place: by six of them, or by fewer where only zeros follow. A
    // row after fewer is the page's still, and the one between them is lost.
    private bool IsEnd(long after)
    {
        for (var count = 2; count < LineEndsOfAPage; count++)
        {
            _next = after + (page.IsTwoDimensional ? 1 : 0);
            if (AfterZeros() is null)
            {
                return true;
            }

            if (!IsAtLineEnd(out after))
            {
                throw WrongCode();
            }
        }

        return true;
    }

    // Whether a line end is next, with any zeros that fill up a byte before it, and what follows it.
    private bool IsAtLineEnd(out long after)
    {
        after = _next;
        if (Peek(LineEndZeros) != 0)
        {
            return false;
        }

        after = AfterZeros() ?? throw EndsEarly();
        return true;
    }

    // The place after the next bit that isn't 0, or null where there is none.
    private long? AfterZeros()
    {
        var data = _data.Span;
        var at = (int)(_next / 8);
        var value = at < data.Length ? data[at] & (0xFF >> (int)(_next % 8)) : 0;
        while (value == 0)
        {
            if (++at >= data.Length)
            {
                return null;
            }

            value = data[at];
        }

        return (8L * at) + BitOperations.LeadingZeroCount((uint)value) - 24 + 1;
    }

    // The next bits, at most 24, with zeros after the last.
    private int Peek(int count)
    {
        var rest = _data.Span[(int)Math.Min(_next / 8, _data.Length)..];
        uint bits;
        if (rest.Length >= sizeof(uint))
        {
            bits = BinaryPrimitives.ReadUInt32BigEndian(rest);
        }
        else
        {
            Span<byte> last = stackalloc byte[sizeof(uint)];
            last.Clear();
            rest.CopyTo(last);
            bits = BinaryPrimitives.ReadUInt32BigEndian(last);
        }

        return (int)(bits << (int)(_next % 8) >> (32 - count));
    }

    private void Skip(int count)
    {
        if (count > Left)
        {
            throw EndsEarly();
        }

        _next += count;
    }

    // The error where no code is next: the data may only have ended inside one.
    private Exception NoCode(int longest, int uncompressed) =>
        Left >= uncompressed && Peek(uncompressed) == Uncompressed
            ? new NotSupportedException("The TIFF has fax data in the uncompressed mode, which the library doesn't read.")
            : Left < longest ? EndsEarly() : WrongCode();

    private InvalidDataException WrongCode() => Damaged($"has a wrong code in row {_row}");

    private static void Blacken(Span<byte> row, int from, int to)
    {
        var (first, last) = (from / 8, to / 8);
        var (start, end) = (0xFF >> (from % 8), ~(0xFF >> (to % 8)));
        if (first == last)
        {
            row[first] |= (byte)(start & end);
            return;
        }

        row[first] |= (byte)start;
        row[(first + 1)..last].Fill(0xFF);
        if (to % 8 != 0)
        {
            row[last] |= (byte)end;
        }
    }
}
