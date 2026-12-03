using System.Buffers.Binary;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Fuzz;

/// <summary>
/// The fuzz targets and their contract (spec IM-09): a file is accepted, or refused with
/// <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>, and anything else escapes as a finding.
/// For an image, accepted means that the call reads it and a one-page document that draws it is written. For a font,
/// that it loads, every lookup works, and a subset of its glyphs builds. A target tells whether its file was accepted,
/// so the tests can tell an accepted file from a refused one. The test project compiles this file too, so its corpus
/// replay applies the same contract.
/// </summary>
internal static class FuzzTargets
{
    /// <summary>The targets, as the harness and the corpus folders name them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["font", "jpeg", "png"];

    /// <summary>Applies <paramref name="target"/>'s contract to <paramref name="data"/>.</summary>
    /// <returns>Whether the file was accepted; <see langword="false"/> means refused with a documented exception.</returns>
    /// <exception cref="ArgumentException"><paramref name="target"/> isn't one of <see cref="Names"/>.</exception>
    public static bool Run(string target, ReadOnlySpan<byte> data)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target switch
        {
            "font" => Font(data),
            "jpeg" => Image(data.ToArray()),

            // The CRCs are put right first, so the fuzzer's changes reach the data.
            "png" => Image(WithRightCrcs(data)),
            _ => throw new ArgumentException($"'{target}' isn't a fuzz target; they are {string.Join(", ", Names)}.", nameof(target)),
        };
    }

    /// <summary>
    /// The contract's two steps for an image: a documented exception from <paramref name="read"/> refuses the file, and
    /// a file that was read must then be written, so whatever <paramref name="write"/> throws escapes as a finding.
    /// </summary>
    /// <returns>Whether the file was read and written; <see langword="false"/> means the read refused it.</returns>
    public static bool Accepted(Action read, Action write)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(write);
        try
        {
            read();
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            return false;
        }

        write();
        return true;
    }

    /// <summary>
    /// Every lookup of a font that loaded, then a subset of all its glyphs (F-02). A glyph whose data is damaged may throw
    /// <see cref="InvalidDataException"/>, which is documented, per glyph and once for the subset. A broken promise of
    /// the mapping or the subset throws <see cref="InvalidOperationException"/>, which is a finding.
    /// </summary>
    /// <returns>
    /// Whether the font was accepted: <see langword="false"/> when a damaged glyph refused the subset. A font whose
    /// licence forbids a subset has none to build.
    /// </returns>
    public static bool ExerciseFont(TrueTypeFont font)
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

        return font.Embedding != FontEmbedding.Subset || ExerciseSubset(font);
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

    private static bool Font(ReadOnlySpan<byte> data)
    {
        TrueTypeFont font;
        try
        {
            font = TrueTypeFont.Load(data.ToArray());
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            return false;
        }

        return ExerciseFont(font);
    }

    // The call reads the file as RasterImage.Read does, so the read is that call, and the call in the document reads it
    // again. Drawn with Contain in a fixed box, so no legitimate size can make it a layout error.
    private static bool Image(byte[] file) => Accepted(
        () => RasterImage.Read(file),
        () => Document.Create(document => document.Page(page => page.Content().Width(100).Height(100).Image(file, ImageFit.Contain))).ToBytes());

    private static bool ExerciseSubset(TrueTypeFont font)
    {
        FontSubset subset;
        try
        {
            subset = FontSubsetter.Build(font, [.. Enumerable.Range(0, font.GlyphCount).Select(g => (ushort)g)]);
        }
        catch (InvalidDataException)
        {
            return false; // documented for a damaged glyph the subset reaches
        }

        var bytes = subset.Data.ToArray();
        var directory = TableDirectory.Read(bytes);
        var glyphs = BinaryPrimitives.ReadUInt16BigEndian(directory.GetTable(bytes, "maxp")[4..]);
        if (glyphs != font.GlyphCount)
        {
            throw new InvalidOperationException($"a subset of all {font.GlyphCount} glyphs holds {glyphs}");
        }

        return true;
    }
}
