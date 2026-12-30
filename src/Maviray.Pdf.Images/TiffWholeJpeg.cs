using System.Buffers.Binary;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// Makes one JPEG of a JPEG page's data without decoding it (spec TF-05): of its one strip or tile, or of strips that can follow
/// one another in one scan, where restart markers divide them (T.81, Annex E).
/// </summary>
internal static class TiffWholeJpeg
{
    private const int BlockSide = 8;
    private const int MostOfAnInterval = 65_535;

    /// <summary>
    /// The page's data as one JPEG of its size, with the tables that it needs and without metadata, or null where the page has to
    /// be decoded (P4.14 plan, ruling 8).
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="segments">Its strips or tiles.</param>
    /// <exception cref="NotSupportedException">A strip is of a kind that the library doesn't read.</exception>
    /// <exception cref="InvalidDataException">A strip is damaged, as far as that shows without decoding it.</exception>
    public static JpegImage? Of(TiffPage page, ReadOnlyMemory<byte>[] segments)
    {
        if (!page.MayBeOneJpeg)
        {
            return null;
        }

        // MuPDF takes components with the ids R, G and B for these colours, whatever the PDF says.
        var first = TiffJpegData.Jpeg(page, segments[0], 0);
        if (page.Colours == TiffColours.YCbCr && first.HoldsRgb)
        {
            return null;
        }

        return segments.Length > 1 ? Joined(page, segments, first.Data) : first.PixelHeight == page.Height ? first : null;
    }

    // The strips' scans one after another behind the first one's header, or null.
    private static JpegImage? Joined(TiffPage page, ReadOnlyMemory<byte>[] segments, ReadOnlyMemory<byte> first)
    {
        if (Header.Read(first.Span) is not { } header || page.SegmentHeight % header.McuHeight != 0)
        {
            return null;
        }

        var interval = Ceiling(page.Width, header.McuWidth) * (page.SegmentHeight / header.McuHeight);
        if (interval > MostOfAnInterval)
        {
            return null;
        }

        var joined = new MemoryStream(segments.Sum(segment => segment.Length + 2) + header.Length);
        joined.Write(first.Span[..header.Scan]);
        joined.Write([0xFF, 0xDD, 0, 4, (byte)(interval >> 8), (byte)interval]);
        joined.Write(first.Span[header.Scan..^2]);
        for (var i = 1; i < segments.Length; i++)
        {
            var strip = TiffJpegData.Jpeg(page, segments[i], i);
            var data = strip.Data.Span;

            // The last strip can go on below the page, but not by a row of MCUs, which would be more than the frame has.
            if (Header.Read(data) != header || !IsSameButForTheHeight(first.Span, data, header)
                || Ceiling(strip.PixelHeight, header.McuHeight) != Ceiling(page.RowsOf(i), header.McuHeight))
            {
                return null;
            }

            joined.Write([0xFF, (byte)(0xD0 + ((i - 1) % 8))]);
            joined.Write(data[header.Length..^2]);
        }

        joined.Write([0xFF, 0xD9]);
        var file = joined.ToArray();
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(header.Height), (ushort)page.Height);
        return JpegImage.WithoutMetadata(file);
    }

    private static bool IsSameButForTheHeight(ReadOnlySpan<byte> one, ReadOnlySpan<byte> other, Header header)
    {
        var after = header.Height + sizeof(ushort);
        return one[..header.Height].SequenceEqual(other[..header.Height])
            && one[after..header.Length].SequenceEqual(other[after..header.Length]);
    }

    private static int Ceiling(int length, int part) => (length + part - 1) / part;

    /// <summary>What joining needs to know of a strip's JPEG before its scan's data.</summary>
    /// <param name="Height">Where its frame has its height.</param>
    /// <param name="Scan">Where its scan's header starts.</param>
    /// <param name="Length">Where its scan's data starts.</param>
    /// <param name="McuWidth">The width of an MCU in pixels.</param>
    /// <param name="McuHeight">The height of an MCU in pixels.</param>
    private readonly record struct Header(int Height, int Scan, int Length, int McuWidth, int McuHeight)
    {
        /// <summary>Reads it from data as <see cref="JpegImage.Data"/> has it, or gives null where the scan can't be joined: it
        /// isn't a baseline one, or not the only one, or it has a restart interval of its own.</summary>
        public static Header? Read(ReadOnlySpan<byte> jpeg)
        {
            var (height, across, down) = (0, 0, 0);
            for (var at = 2; ;)
            {
                var marker = jpeg[at + 1];
                if (marker == 0x01)
                {
                    at += 2;
                    continue;
                }

                var next = at + 2 + BinaryPrimitives.ReadUInt16BigEndian(jpeg[(at + 2)..]);
                switch (marker)
                {
                    case 0xC0:
                        height = at + 5;
                        (across, down) = McuOf(jpeg[(at + 10)..next]);
                        break;
                    case 0xC1 or 0xC2 or 0xDD:
                        return null;
                    case 0xDA:
                        return !HasMarker(jpeg[next..^2]) ? new Header(height, at, next, across, down) : null;
                }

                at = next;
            }
        }

        // One component alone has MCUs of one block, whatever its factors are (T.81, A.2.2).
        private static (int Width, int Height) McuOf(ReadOnlySpan<byte> components)
        {
            var (across, down) = (1, 1);
            for (var i = 0; i < components.Length && components.Length > 3; i += 3)
            {
                (across, down) = (Math.Max(across, components[i + 1] >> 4), Math.Max(down, components[i + 1] & 0xF));
            }

            return (BlockSide * across, BlockSide * down);
        }

        // In a scan's data, a byte of 0xFF has a 0 behind it, or else it starts a marker.
        private static bool HasMarker(ReadOnlySpan<byte> data)
        {
            for (int at; (at = data.IndexOf((byte)0xFF)) >= 0; data = data[(at + 2)..])
            {
                if (data[at + 1] != 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
