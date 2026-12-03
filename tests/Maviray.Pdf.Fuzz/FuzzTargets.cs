using System.Buffers.Binary;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Fuzz;

/// <summary>
/// The fuzz targets and their contract (spec IM-09): a file is accepted, or refused with
/// <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>, and anything else escapes as a finding.
/// For an image, accepted means that the call reads it and a one-page document that draws it is written. For a font,
/// that it loads, every lookup works, and a subset of its glyphs builds. The test project compiles this file too, so
/// its corpus replay applies the same contract.
/// </summary>
internal static class FuzzTargets
{
    /// <summary>The targets, as the harness and the corpus folders name them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["font", "jpeg", "png"];

    /// <summary>Applies <paramref name="target"/>'s contract to <paramref name="data"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="target"/> isn't one of <see cref="Names"/>.</exception>
    public static void Run(string target, ReadOnlySpan<byte> data)
    {
        ArgumentNullException.ThrowIfNull(target);
        switch (target)
        {
            case "font":
                Font(data);
                break;
            case "jpeg":
                Image(data.ToArray());
                break;
            case "png":
                // The CRCs are put right first, so the fuzzer's changes reach the data.
                Image(WithRightCrcs(data));
                break;
            default:
                throw new ArgumentException($"'{target}' isn't a fuzz target; they are {string.Join(", ", Names)}.", nameof(target));
        }
    }

    /// <summary>
    /// Every lookup of a font that loaded, then a subset of all its glyphs (F-02). A glyph whose data is damaged may throw
    /// <see cref="InvalidDataException"/>, which is documented, per glyph and once for the subset. A broken promise of
    /// the mapping or the subset throws <see cref="InvalidOperationException"/>, which is a finding.
    /// </summary>
    public static void ExerciseFont(TrueTypeFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        for (var codePoint = 0; codePoint <= 0x2FF; codePoint++)
        {
            _ = font.GetGlyphId(codePoint);
        }

        _ = font.GetGlyphId(0x1F600);
        var previous = -1;
        foreach (var (codePoint, glyph) in font.CharacterMappings().Take(100_000))
        {
            if (codePoint <= previous || glyph == 0 || glyph >= font.GlyphCount || font.GetGlyphId(codePoint) != glyph)
            {
                throw new InvalidOperationException(
                    $"mapping U+{codePoint:X4} → {glyph} breaks the contract: after U+{previous:X4}, lookup gives {font.GetGlyphId(codePoint)}, {font.GlyphCount} glyphs");
            }

            previous = codePoint;
        }

        for (var glyph = 0; glyph < font.GlyphCount; glyph++)
        {
            _ = font.GetAdvanceWidth((ushort)glyph);
            try
            {
                _ = font.GetGlyphHeader((ushort)glyph);
                _ = CompositeGlyph.ReadComponents(font.GetGlyphData((ushort)glyph), font.GlyphCount);
            }
            catch (InvalidDataException)
            {
                // documented for a damaged glyph; the next glyph is still read
            }
        }

        if (font.Embedding == FontEmbedding.Subset)
        {
            ExerciseSubset(font);
        }
    }

    /// <summary>Puts every chunk's CRC right, as far as the chunks' lengths let the walk go.</summary>
    public static byte[] WithRightCrcs(ReadOnlySpan<byte> png)
    {
        var file = png.ToArray();
        var position = 8;
        while (file.Length - position >= 12)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(position));
            if (length > file.Length - position - 12)
            {
                break;
            }

            BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(position + 8 + (int)length), Crc32.Compute(file.AsSpan(position + 4, 4 + (int)length)));
            position += 12 + (int)length;
        }

        return file;
    }

    private static void Font(ReadOnlySpan<byte> data)
    {
        TrueTypeFont font;
        try
        {
            font = TrueTypeFont.Load(data.ToArray());
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            return;
        }

        ExerciseFont(font);
    }

    // Drawn with Contain in a fixed box, so no legitimate size can make it a layout error.
    private static void Image(byte[] file)
    {
        try
        {
            _ = Document.Create(document => document.Page(page => page.Content().Width(100).Height(100).Image(file, ImageFit.Contain))).ToBytes();
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
        }
    }

    private static void ExerciseSubset(TrueTypeFont font)
    {
        FontSubset subset;
        try
        {
            subset = FontSubsetter.Build(font, [.. Enumerable.Range(0, font.GlyphCount).Select(g => (ushort)g)]);
        }
        catch (InvalidDataException)
        {
            return; // documented for a damaged glyph the subset reaches
        }

        var bytes = subset.Data.ToArray();
        var directory = TableDirectory.Read(bytes);
        var glyphs = BinaryPrimitives.ReadUInt16BigEndian(directory.GetTable(bytes, "maxp")[4..]);
        if (glyphs != font.GlyphCount)
        {
            throw new InvalidOperationException($"a subset of all {font.GlyphCount} glyphs holds {glyphs}");
        }
    }
}
