using System.Globalization;
using System.Numerics;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// An entropy-coded image of a WebP's lossless data (RFC 9649, section 3.6): the picture itself, or a small one that holds a
/// transform's settings, a palette or the picture's groups of codes. It is read a row at a time, and only the pixels that a
/// copy can reach are kept.
/// </summary>
internal sealed class Vp8lPixels
{
    /// <summary>The largest colour cache holds 2 to this power pixels.</summary>
    internal const int MostCacheBits = 11;

    // The farthest that a copy reaches back is 1,048,456 pixels, so a power of two just over it is enough.
    private const int MostKept = 1 << 20;

    // The pixels that distance codes 1 to 120 name, by how far they are to the left and up: the nearest first; of two as near,
    // the one less to the side, and of those the one to the left (RFC 9649, section 3.6.2.2.1).
    private static readonly (int Left, int Up)[] Near =
    [
        .. from up in Enumerable.Range(0, 8)
           from left in Enumerable.Range(-7, 16)
           where up > 0 || left > 0
           orderby (left * left) + (up * up), Math.Abs(left), left < 0
           select (left, up),
    ];

    private readonly Vp8lBitReader _bits;
    private readonly int _width;
    private readonly int _count;
    private readonly uint[]? _cache;
    private readonly int _cacheShift;
    private readonly Vp8lCodeGroup[] _groups;

    // The group of each block of the picture, whose sides are 2 to the power of _blockBits, or null with a single group.
    private readonly ushort[]? _groupOf;
    private readonly int _blockBits;
    private readonly int _blocksAcross;

    // The last pixels read, each at its number's lowest bits.
    private readonly uint[] _kept;
    private readonly int _mask;

    private int _position;
    private int _cached;
    private int _copyLength;
    private int _copyDistance;

    /// <summary>Reads what comes before the pixels: the colour cache's size, the blocks' groups and the codes.</summary>
    /// <param name="bits">The data.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="isMain">Whether it is the picture itself, which alone can have more than one group of codes.</param>
    /// <exception cref="NotSupportedException">The codes take more than 256 MiB.</exception>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public Vp8lPixels(Vp8lBitReader bits, int width, int height, bool isMain)
    {
        (_bits, _width, _count) = (bits, width, width * height);
        if (bits.Read(1) != 0)
        {
            var cacheBits = bits.Read(4);
            if (cacheBits is < 1 or > MostCacheBits)
            {
                throw WebPFile.Damaged($"its colour cache has {cacheBits} bits, not 1 to {MostCacheBits}");
            }

            _cache = new uint[1 << cacheBits];
            _cacheShift = 32 - cacheBits;
        }

        var groups = 1;
        if (isMain && bits.Read(1) != 0)
        {
            _blockBits = 2 + bits.Read(3);
            _blocksAcross = Vp8lTransform.Blocks(width, _blockBits);
            _groupOf = ReadAll(bits, _blocksAcross, Vp8lTransform.Blocks(height, _blockBits), pixel => (ushort)(pixel >> 8));
            groups += _groupOf.Max();
        }

        // A picture has at most 65,536 groups. Those of a file made for it could take over 500 MiB.
        _groups = new Vp8lCodeGroup[groups];
        var size = 0L;
        for (var group = 0; group < groups; group++)
        {
            _groups[group] = new Vp8lCodeGroup(bits, _cache?.Length ?? 0);
            size += _groups[group].Size;
            if (size > DecodedImage.DecodedLimit)
            {
                throw new NotSupportedException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"The WebP's prefix codes take more than the {DecodedImage.DecodedLimit:N0} bytes the library decodes."));
            }
        }

        _kept = new uint[BitOperations.RoundUpToPowerOf2((uint)Math.Min(_count, MostKept))];
        _mask = _kept.Length - 1;
    }

    /// <summary>Reads a small image whole, each of its pixels as <paramref name="of"/> gives it.</summary>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public static T[] ReadAll<T>(Vp8lBitReader bits, int width, int height, Func<uint, T> of)
    {
        var image = new Vp8lPixels(bits, width, height, false);
        var all = new T[width * height];
        var row = new uint[width];
        for (var start = 0; start < all.Length; start += width)
        {
            image.ReadRow(row);
            for (var x = 0; x < width; x++)
            {
                all[start + x] = of(row[x]);
            }
        }

        return all;
    }

    /// <summary>Reads the next row from the top.</summary>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public void ReadRow(Span<uint> row)
    {
        var (start, end) = (_position, _position + _width);
        var blocks = _groupOf is null ? [] : _groupOf.AsSpan((start / _width >> _blockBits) * _blocksAcross, _blocksAcross);
        var (group, groupEnd) = (_groups[0], blocks.IsEmpty ? end : start);
        while (_position < end)
        {
            if (_copyLength > 0)
            {
                Copy(Math.Min(_copyLength, end - _position));
                continue;
            }

            if (_position >= groupEnd)
            {
                var block = (_position - start) >> _blockBits;
                group = _groups[blocks[block]];
                groupEnd = Math.Min(end, start + ((block + 1) << _blockBits));
            }

            if (group.OnlyPixel is { } only)
            {
                Fill(only, groupEnd - _position);
                continue;
            }

            var symbol = group.Green.ReadSymbol(_bits);
            if (symbol < Vp8lCodeGroup.Values)
            {
                var red = group.Red.ReadSymbol(_bits);
                var blue = group.Blue.ReadSymbol(_bits);
                Keep(Vp8lCodeGroup.Pixel(group.Alpha.ReadSymbol(_bits), red, symbol, blue));
            }
            else if (symbol < Vp8lCodeGroup.ValuesAndLengths)
            {
                StartCopy(ReadNumber(symbol - Vp8lCodeGroup.Values), ReadNumber(group.Distance.ReadSymbol(_bits)));
            }
            else
            {
                CacheNew();
                Keep(_cache![symbol - Vp8lCodeGroup.ValuesAndLengths]);
            }
        }

        CacheNew();
        var from = start & _mask;
        var first = Math.Min(_width, _kept.Length - from);
        _kept.AsSpan(from, first).CopyTo(row);
        _kept.AsSpan(0, _width - first).CopyTo(row[first..]);
    }

    // A length, or a distance code: a prefix, and the extra bits that it calls for (RFC 9649, section 3.6.2.2).
    private int ReadNumber(int prefix)
    {
        if (prefix < 4)
        {
            return prefix + 1;
        }

        var extra = (prefix - 2) >> 1;
        return ((2 + (prefix & 1)) << extra) + _bits.Read(extra) + 1;
    }

    private void StartCopy(int length, int distanceCode)
    {
        // A near pixel to the right can be one that doesn't exist yet in a narrow picture. It counts as the one before.
        var distance = distanceCode > Near.Length
            ? distanceCode - Near.Length
            : Math.Max(1, Near[distanceCode - 1].Left + (Near[distanceCode - 1].Up * _width));
        if (distance > _position || length > _count - _position)
        {
            throw WebPFile.Damaged($"it copies {length} pixels from {distance} back at pixel {_position} of {_count}");
        }

        (_copyLength, _copyDistance) = (length, distance);
    }

    // What is left of a copy at a row's end goes on in the next row.
    private void Copy(int count)
    {
        _copyLength -= count;
        if (_copyDistance == 1)
        {
            Fill(_kept[(_position - 1) & _mask], count);
            return;
        }

        while (count > 0)
        {
            // A copy can reach into its own pixels, which are then copied in turn.
            var (from, to) = ((_position - _copyDistance) & _mask, _position & _mask);
            var part = Math.Min(Math.Min(count, _copyDistance), _kept.Length - Math.Max(from, to));
            _kept.AsSpan(from, part).CopyTo(_kept.AsSpan(to));
            _position += part;
            count -= part;
        }
    }

    private void Fill(uint pixel, int count)
    {
        while (count > 0)
        {
            var to = _position & _mask;
            var part = Math.Min(count, _kept.Length - to);
            _kept.AsSpan(to, part).Fill(pixel);
            _position += part;
            count -= part;
        }
    }

    private void Keep(uint pixel) => _kept[_position++ & _mask] = pixel;

    // Puts the pixels since the last time into the colour cache, where each has one place.
    private void CacheNew()
    {
        if (_cache is null)
        {
            return;
        }

        for (; _cached < _position; _cached++)
        {
            var pixel = _kept[_cached & _mask];
            _cache[(0x1E35A7BD * pixel) >> _cacheShift] = pixel;
        }
    }
}
