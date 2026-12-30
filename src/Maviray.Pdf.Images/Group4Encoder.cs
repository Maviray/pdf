using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;

namespace Maviray.Pdf.Imaging;

/// <summary>Writes the Group 4 data of an image of 1 bit a pixel (ITU-T T.6, spec TF-04), with its end of block.</summary>
internal static class Group4Encoder
{
    private const int WordBits = 64;

    // T.4's end of a line, two of which are T.6's end of a block.
    private static readonly (int Bits, int Length) LineEnd = (1, 12);

    /// <param name="rows">The rows, each packed to whole bytes with its first pixel as the highest bit. 0 is black. The bits
    /// after a row's last pixel don't count.</param>
    /// <param name="width">The pixels of a row, at least 1.</param>
    /// <param name="height">The number of rows.</param>
    public static byte[] Encode(ReadOnlySpan<byte> rows, int width, int height)
    {
        var bits = new Bits();
        var rowBytes = (width + 7) / 8;
        var (above, changes) = (new int[width + FaxChanges.Beyond], new int[width + FaxChanges.Beyond]);
        above.AsSpan(0, FaxChanges.Beyond).Fill(width);
        for (var y = 0; y < height; y++)
        {
            FindChanges(rows.Slice(y * rowBytes, rowBytes), width, changes);
            Add(bits, changes, above, width);
            (above, changes) = (changes, above);
        }

        bits.Add(LineEnd);
        bits.Add(LineEnd);
        return bits.ToArray();
    }

    // T.6, 2.2: from the place reached, a0 there, on.
    private static void Add(Bits bits, ReadOnlySpan<int> changes, ReadOnlySpan<int> above, int width)
    {
        var (at, next, over) = (-1, 0, 0);
        while (at < width)
        {
            var isBlack = next % 2 != 0;
            over = FaxChanges.Next(above, over, at, isBlack);
            var right = changes[next] - above[over];
            if (above[over + 1] < changes[next])
            {
                bits.Add(FaxCodes.Mode(FaxMode.Pass));
                at = above[over + 1];
            }
            else if (right is >= (int)FaxMode.Left3 and <= (int)FaxMode.Right3)
            {
                bits.Add(FaxCodes.Mode((FaxMode)right));
                at = changes[next++];
            }
            else
            {
                bits.Add(FaxCodes.Mode(FaxMode.Horizontal));
                Add(bits, isBlack, changes[next] - Math.Max(at, 0));
                Add(bits, !isBlack, changes[next + 1] - changes[next]);
                at = changes[next + 1];
                next += 2;
            }
        }
    }

    private static void Add(Bits bits, bool isBlack, int run)
    {
        for (; run > FaxCodes.LongestRun; run -= FaxCodes.LongestRun)
        {
            bits.Add(FaxCodes.Run(isBlack, FaxCodes.LongestRun));
        }

        if (run >= FaxCodes.Step)
        {
            bits.Add(FaxCodes.Run(isBlack, run / FaxCodes.Step * FaxCodes.Step));
        }

        bits.Add(FaxCodes.Run(isBlack, run % FaxCodes.Step));
    }

    // Lists the places where the colour changes, for 64 pixels at once: a pixel that isn't like the one before it leaves a 1.
    private static void FindChanges(ReadOnlySpan<byte> row, int width, Span<int> changes)
    {
        var (count, before) = (0, 1UL);
        Span<byte> last = stackalloc byte[sizeof(ulong)];
        for (var start = 0; start < width; start += WordBits)
        {
            scoped var bytes = row[(start / 8)..];
            if (bytes.Length < last.Length)
            {
                bytes.CopyTo(last);
                bytes = last;
            }

            var pixels = BinaryPrimitives.ReadUInt64BigEndian(bytes);
            for (var differ = pixels ^ ((pixels >> 1) | (before << (WordBits - 1))); differ != 0;)
            {
                var place = BitOperations.LeadingZeroCount(differ);
                if (start + place >= width)
                {
                    break;
                }

                changes[count++] = start + place;
                differ ^= 1UL << (WordBits - 1 - place);
            }

            before = pixels & 1;
        }

        changes.Slice(count, FaxChanges.Beyond).Fill(width);
    }

    // Puts codes one after another, from the highest bit of each byte on.
    private sealed class Bits
    {
        private readonly ArrayBufferWriter<byte> _bytes = new();
        private ulong _pending;
        private int _count;

        public void Add((int Bits, int Length) code)
        {
            _pending = (_pending << code.Length) | (uint)code.Bits;
            _count += code.Length;
            if (_count >= 32)
            {
                _count -= 32;
                BinaryPrimitives.WriteUInt32BigEndian(_bytes.GetSpan(sizeof(uint)), (uint)(_pending >> _count));
                _bytes.Advance(sizeof(uint));
            }
        }

        public byte[] ToArray()
        {
            Span<byte> last = stackalloc byte[sizeof(uint)];
            BinaryPrimitives.WriteUInt32BigEndian(last, (uint)(_pending << (32 - _count)));
            return [.. _bytes.WrittenSpan, .. last[..((_count + 7) / 8)]];
        }
    }
}
