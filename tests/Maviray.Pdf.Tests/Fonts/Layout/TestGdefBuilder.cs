using System.Buffers.Binary;

namespace Maviray.Pdf.Tests.Fonts.Layout;

/// <summary>
/// Builds a GDEF table: its glyph classes and mark attachment classes, as format-2 class definitions, and its mark glyph
/// sets, each a format-1 coverage. Version 1.2 by default, so the mark sets are read; a few settings make it damaged.
/// </summary>
internal sealed class TestGdefBuilder
{
    private readonly List<(ushort Glyph, ushort Class)> _glyphClasses = [];
    private readonly List<(ushort Glyph, ushort Class)> _attachmentClasses = [];
    private readonly List<ushort[]> _markSets = [];
    private ushort _major = 1;
    private ushort _minor = 2;
    private ushort _markSetsFormat = 1;
    private uint? _firstMarkSetOffset;
    private uint _variationStoreOffset;
    private (int Count, ushort[] Glyphs)? _sharedMarkSets;

    public TestGdefBuilder GlyphClasses(params (ushort Glyph, ushort Class)[] classes)
    {
        _glyphClasses.AddRange(classes);
        return this;
    }

    public TestGdefBuilder MarkAttachmentClasses(params (ushort Glyph, ushort Class)[] classes)
    {
        _attachmentClasses.AddRange(classes);
        return this;
    }

    /// <summary>Adds one mark glyph set, the next index.</summary>
    public TestGdefBuilder MarkSet(params ushort[] glyphs)
    {
        _markSets.Add(glyphs);
        return this;
    }

    /// <summary>Adds <paramref name="count"/> mark glyph sets, all pointing to one coverage of <paramref name="glyphs"/>.</summary>
    public TestGdefBuilder MarkSetsSharingOneCoverage(int count, params ushort[] glyphs)
    {
        _sharedMarkSets = (count, glyphs);
        return this;
    }

    public TestGdefBuilder Version(ushort major, ushort minor)
    {
        (_major, _minor) = (major, minor);
        return this;
    }

    public TestGdefBuilder MarkSetsFormat(ushort format)
    {
        _markSetsFormat = format;
        return this;
    }

    /// <summary>Writes this offset for the first mark set's coverage, in place of the true one.</summary>
    public TestGdefBuilder FirstMarkSetOffset(uint offset)
    {
        _firstMarkSetOffset = offset;
        return this;
    }

    /// <summary>The item variation store's offset in a version 1.3 header, which the reader doesn't follow.</summary>
    public TestGdefBuilder VariationStoreOffset(uint offset)
    {
        _variationStoreOffset = offset;
        return this;
    }

    public byte[] Build()
    {
        var headerLength = _minor >= 3 ? 18 : _minor >= 2 ? 14 : 12;
        var body = new List<byte>();
        var glyphClassOffset = Append(body, headerLength, _glyphClasses);
        var attachmentOffset = Append(body, headerLength, _attachmentClasses);
        var markSetsOffset = 0;
        if (_minor >= 2 && _sharedMarkSets is { } shared)
        {
            markSetsOffset = headerLength + body.Count;
            var sets = new byte[4 + (4 * shared.Count)];
            BinaryPrimitives.WriteUInt16BigEndian(sets, 1);
            BinaryPrimitives.WriteUInt16BigEndian(sets.AsSpan(2), (ushort)shared.Count);
            for (var i = 0; i < shared.Count; i++)
            {
                BinaryPrimitives.WriteUInt32BigEndian(sets.AsSpan(4 + (4 * i)), (uint)sets.Length);
            }

            body.AddRange(sets);
            body.AddRange(TestLayoutBytes.Coverage([.. shared.Glyphs.Order()]));
        }
        else if (_minor >= 2 && _markSets.Count > 0)
        {
            markSetsOffset = headerLength + body.Count;
            var coverages = _markSets.Select(set => TestLayoutBytes.Coverage([.. set.Order()])).ToList();
            var sets = new byte[4 + (4 * coverages.Count)];
            BinaryPrimitives.WriteUInt16BigEndian(sets, _markSetsFormat);
            BinaryPrimitives.WriteUInt16BigEndian(sets.AsSpan(2), (ushort)coverages.Count);
            var position = sets.Length;
            for (var i = 0; i < coverages.Count; i++)
            {
                var offset = i == 0 && _firstMarkSetOffset is { } chosen ? chosen : (uint)position;
                BinaryPrimitives.WriteUInt32BigEndian(sets.AsSpan(4 + (4 * i)), offset);
                position += coverages[i].Length;
            }

            body.AddRange(sets);
            coverages.ForEach(body.AddRange);
        }

        var header = new byte[headerLength];
        BinaryPrimitives.WriteUInt16BigEndian(header, _major);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(2), _minor);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(4), (ushort)glyphClassOffset);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(10), (ushort)attachmentOffset);
        if (headerLength >= 14)
        {
            BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(12), (ushort)markSetsOffset);
        }

        if (headerLength >= 18)
        {
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(14), _variationStoreOffset);
        }

        return [.. header, .. body];
    }

    // A class definition of single-glyph ranges, or offset 0 when there are no classes.
    private static int Append(List<byte> body, int headerLength, List<(ushort Glyph, ushort Class)> classes)
    {
        if (classes.Count == 0)
        {
            return 0;
        }

        var offset = headerLength + body.Count;
        body.AddRange(TestLayoutBytes.ClassRanges([.. classes.OrderBy(c => c.Glyph).Select(c => (c.Glyph, c.Glyph, c.Class))]));
        return offset;
    }
}
