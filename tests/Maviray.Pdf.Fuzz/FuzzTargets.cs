using System.Buffers.Binary;
using System.Text;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Cff;
using Maviray.Pdf.Fonts.Layout;
using Maviray.Pdf.Imaging;
using Maviray.Pdf.Text;

namespace Maviray.Pdf.Fuzz;

/// <summary>
/// The fuzz targets and their contract (spec IM-09): a file is accepted, or refused with
/// <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>, and anything else escapes as a finding.
/// For an image, accepted means that the call reads it, a colour profile it keeps passes the check again, and a one-page
/// document that draws it is written; a JPEG is also written in one that scales it down, which reports it only when it
/// doesn't decode or is over the limit (P4.8 plan, Task 5), and so is a WebP, GIF, BMP or TIFF, which is never reported,
/// each up to a number of pixels (P4.10 plan, ruling 10). A lossy WebP is written both ways again with exact pixels (P4.12
/// plan, Task 6), and so is a TIFF's page whose JPEGs are decoded. One whose JPEG goes in as it is, is checked like a JPEG
/// (P4.14 plan, Task 5). A TIFF's first four pages are each an image (P4.13 plan, Task 6). For a font, that its faces are
/// listed, and each of the first four loads, or is refused, as its listing says, the text engine shapes a fixed text with
/// it, every lookup works, and a subset of its glyphs builds, or, for a font with CFF outlines, its glyphs' programs and the
/// program a document embeds (P3.26 plan, ruling 11).
/// A target tells whether its file was accepted, so the tests can tell an accepted file from a refused one. The test
/// project compiles this file too, so its corpus replay applies the same contract.
/// </summary>
internal static class FuzzTargets
{
    private const string OverTheLimit = " bytes to decode and scale, more than the 268,435,456 the library allows.";

    // Kerned pairs, ligatures and three scripts, for the font target's layout (P3.2 plan, ruling 15).
    private const string ShapingText = "AVATAR Toffee Waffle office affluent fjord Ту ТА Τά";

    /// <summary>
    /// The most faces of one file the font target loads (P3.26 plan, ruling 11). A collection may list one face many
    /// times, and each face's exercise is a whole font's.
    /// </summary>
    internal const int MostFaces = 4;

    /// <summary>The most pages of a TIFF that are read and written (P4.13 plan, Task 6). A chain can have thousands.</summary>
    internal const int MostPages = 4;

    /// <summary>
    /// The most pixels of a WebP, GIF, BMP or TIFF that is written as it is (P4.10 plan, ruling 10). A few bytes can hold the
    /// 268 million that the library's limit allows, and writing them would take the fuzzer's time without reaching new code.
    /// </summary>
    internal const long MostPixels = 16_777_216;

    /// <summary>The most pixels of a WebP, GIF, BMP or TIFF that is also written scaled down (P4.10 plan, ruling 10).</summary>
    internal const long MostScaledPixels = 4_194_304;

    /// <summary>The targets, as the harness and the corpus folders name them.</summary>
    public static IReadOnlyList<string> Names { get; } = ["font", "jpeg", "png", "webp", "gif", "bmp", "tiff"];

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
            "webp" or "gif" or "bmp" => AddedImage(data.ToArray()),
            "tiff" => Tiff(data.ToArray()),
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
    /// Checks what <see cref="JpegDecoder"/> gave for a JPEG that was read (P4.6 plan, Task 6): its samples, or the reason
    /// why it doesn't decode.
    /// </summary>
    /// <exception cref="InvalidOperationException">It gave both, or neither: a finding.</exception>
    public static void CheckDecoded(JpegSamples? samples, string? problem)
    {
        if ((samples is null) == (problem is null))
        {
            throw new InvalidOperationException($"the decoder gave {(samples is null ? "neither samples nor a reason" : $"samples and a reason, '{problem}'")}");
        }
    }

    /// <summary>
    /// The settings of exact pixels that an image is written with: without it, and for a lossy WebP, the only kind that they
    /// change, with it too (P4.12 plan, Task 6).
    /// </summary>
    internal static bool[] ExactPixelsFor(RasterImage image) => image is LossyWebPImage or TiffLossyImage ? [false, true] : [false];

    /// <summary>
    /// A document that draws an image with Contain in a fixed box, so no legitimate size can make it a layout error.
    /// </summary>
    /// <param name="file">The image file.</param>
    /// <param name="exactPixels">Whether the document asks for exact pixels.</param>
    /// <param name="number">The page of a TIFF that <c>Tiff</c> draws, or null for <c>Image</c>.</param>
    internal static byte[] WriteAsItIs(byte[] file, bool exactPixels = false, int? number = null) => Document.Create(document =>
    {
        document.Settings(settings => settings.ExactPixels(exactPixels));
        document.Page(page => Draw(page.Content().Width(100).Height(100), file, number, ImageFit.Contain));
    }).ToBytes();

    /// <summary>
    /// A document that scales an image down (P4.8 plan, Task 5): stretched over 100 by 100 points, at the resolution that gives
    /// its larger side half of its pixels. So whatever its density it is drawn, and over 1 by 1 pixels it has some to spare.
    /// </summary>
    /// <param name="file">The image file.</param>
    /// <param name="image"><paramref name="file"/>, read.</param>
    /// <param name="exactPixels">Whether the document asks for exact pixels.</param>
    /// <param name="number">The page of a TIFF that <c>Tiff</c> draws, or null for <c>Image</c>.</param>
    /// <returns>The document, and the diagnostics it raised.</returns>
    internal static (byte[] Document, IReadOnlyList<Diagnostic> Diagnostics) WriteDownsampled(
        byte[] file, RasterImage image, bool exactPixels = false, int? number = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        var diagnostics = new List<Diagnostic>();
        var bytes = Document.Create(document =>
        {
            document.Settings(settings => settings
                .DownsampleImages(0.36 * Math.Max(image.PixelWidth, image.PixelHeight))
                .OnDiagnostic(diagnostics.Add)
                .ExactPixels(exactPixels));
            document.Page(page => Draw(page.Content().Width(100).Height(100), file, number, ImageFit.Stretch));
        }).ToBytes();
        return (bytes, diagnostics);
    }

    /// <summary>
    /// Checks the diagnostics of <see cref="WriteDownsampled"/> against <paramref name="problem"/>, the reason why
    /// <paramref name="image"/> doesn't decode, if any. A file over the limit is reported for that whether it decodes or not,
    /// as the limit counts more than the decoder holds, and one of 1 by 1 pixels has nothing to scale, so it isn't reported.
    /// A WebP, GIF, BMP or TIFF has decoded when it was read, and is scaled only when it is far under the limit, so it is never
    /// reported, but for a TIFF's page whose JPEG goes in as it is.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file isn't reported and should be, or is and shouldn't be, or is for
    /// another reason, or twice: a finding.</exception>
    internal static void CheckDownsampled(RasterImage image, IReadOnlyList<Diagnostic> diagnostics, string? problem)
    {
        ArgumentNullException.ThrowIfNull(image);
        var expected = image is { PixelWidth: 1, PixelHeight: 1 } ? null : problem;
        string[] reported = [.. diagnostics.Where(diagnostic => diagnostic.Kind == DiagnosticKind.ImageNotDownsampled).Select(diagnostic => diagnostic.Message)];
        var right = reported switch
        {
            [] => expected is null,
            [var message] => (expected is not null && message.EndsWith($": {expected}.", StringComparison.Ordinal))
                || (image is JpegImage or TiffJpegImage && message.EndsWith(OverTheLimit, StringComparison.Ordinal)),
            _ => false,
        };
        if (!right)
        {
            throw new InvalidOperationException($"the {image.Format} {(problem is null ? "decodes" : $"doesn't decode, '{problem}'")}, and was reported as [{string.Join(" | ", reported)}]");
        }
    }

    /// <summary>
    /// Every lookup of a font that loaded, then a subset of all its glyphs (F-02), or, for a font with CFF outlines, each
    /// glyph's program alone, from one budget (P3.24 plan, ruling 19; see <see cref="ExerciseEachProgram"/>), and then
    /// the program a document embeds, of every glyph in glyph order, read back (P3.25 plan, ruling 17; see
    /// <see cref="CheckEmbeddedProgram"/>). A glyph whose data is damaged may throw <see cref="InvalidDataException"/>,
    /// which is documented, per glyph and once for the subset or the embedded program; a CFF glyph that computes may
    /// throw <see cref="NotSupportedException"/> the same way. A broken promise of the mapping, the subset or a program
    /// throws <see cref="InvalidOperationException"/>, which is a finding: a glyph's program that builds is at most
    /// 65,535 bytes, calls and returns from no subroutine, and ends with its one <c>endchar</c>.
    /// </summary>
    /// <returns>
    /// Whether the font was accepted: <see langword="false"/> when a damaged glyph refused the subset, or a glyph refused
    /// the embedded program. A TrueType font whose licence forbids a subset has none to build.
    /// </returns>
    public static bool ExerciseFont(TrueTypeFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        ExerciseLayout(font);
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

        if (font.Outlines == FontOutlines.Cff)
        {
            _ = ExerciseEachProgram(font);
            return ExerciseEmbeddedProgram(font);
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

    /// <summary>
    /// Each glyph's program of a font with CFF outlines, built alone and checked (P3.24 plan, ruling 19). The glyphs
    /// spend one budget, the one a call for all of them has, so a font whose every glyph reads the most takes no longer
    /// than that call (the P3.24 review's minor 2). A damaged glyph, one that computes, and each glyph after the budget
    /// runs out refuse only themselves. A program that builds must keep the flattener's promise, or
    /// <see cref="InvalidOperationException"/> is thrown as a finding.
    /// </summary>
    /// <returns>How many glyphs' programs built.</returns>
    internal static int ExerciseEachProgram(TrueTypeFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        var cff = font.Cff ?? throw new ArgumentException("The font has TrueType outlines.", nameof(font));
        var budget = CharStringFlattener.BudgetFor(cff, font.GlyphCount);
        var built = 0;
        for (var glyph = 0; glyph < font.GlyphCount; glyph++)
        {
            byte[] program;
            try
            {
                program = CharStringFlattener.Flatten(cff, (ushort)glyph, font.GetAdvanceWidth((ushort)glyph), budget);
            }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException)
            {
                continue; // documented for a damaged glyph, one that computes and one past the budget; the next is read
            }

            if (Broken(program) is { } broken)
            {
                throw new InvalidOperationException($"glyph {glyph}'s program {broken}");
            }

            built++;
        }

        return built;
    }

    /// <summary>
    /// Shapes a fixed text with the font's layout (spec OT-02; P3.2 plan, ruling 15; P3.4 plan, ruling 11). Reading the
    /// layout never throws for a damaged table. Each of these is a finding, thrown as
    /// <see cref="InvalidOperationException"/>:
    /// <list type="bullet">
    /// <item><description>glyphs 0 to 63, given to each ligature lookup at each position, form a ligature outside the
    /// font, or one taking no glyph, more than remain, or more than 16;</description></item>
    /// <item><description>the fixed text, filled through the text engine shaped and plain, at infinite width and at 40
    /// points, has a line that isn't finitely wide;</description></item>
    /// <item><description>shaped, it doesn't copy out as it does plain, its ligatures through their texts.</description></item>
    /// </list>
    /// Each kerning lookup also goes over each pair of the text and of glyphs 0 to 63 its filter doesn't skip, the legacy
    /// table over each pair, and GDEF's classes over each glyph.
    /// </summary>
    /// <returns>How many ligatures the shaped text formed, how many pairs kerned, and the text's width shaped and
    /// plain.</returns>
    public static (int Ligatures, int KernedPairs, double ShapedWidth, double PlainWidth) ExerciseLayout(TrueTypeFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        var layout = font.Layout;
        ushort[] text = [.. ShapingText.Select(c => font.GetGlyphId(c))];
        ushort[] first = [.. Enumerable.Range(0, Math.Min(64, font.GlyphCount)).Select(g => (ushort)g)];
        var kernedPairs = 0;
        foreach (var glyphs in new[] { text, first })
        {
            if (layout.GlyphDefinitions is { } definitions)
            {
                foreach (var glyph in glyphs)
                {
                    _ = definitions.GlyphClass(glyph);
                    _ = definitions.MarkAttachmentClass(glyph);
                    _ = definitions.IsInMarkSet(0, glyph);
                }
            }

            // The text's ligatures form through the text engine, below; glyphs 0 to 63 reach sequences no text maps to.
            for (var l = 0; glyphs == first && l < layout.LigatureLookups.Count; l++)
            {
                var lookup = layout.LigatureLookups[l];
                for (var i = 0; i < glyphs.Length; i++)
                {
                    if (!lookup.TryMatch(glyphs.AsSpan(i), out var ligature, out var length))
                    {
                        continue;
                    }

                    if (ligature >= font.GlyphCount || length < 1 || length > Math.Min(16, glyphs.Length - i))
                    {
                        throw new InvalidOperationException(
                            $"ligature lookup {lookup.Index} formed glyph {ligature} over {length} glyphs at {i} of {glyphs.Length}, in a font of {font.GlyphCount} glyphs");
                    }
                }
            }

            foreach (var lookup in layout.KerningLookups)
            {
                var previous = -1;
                foreach (var glyph in glyphs)
                {
                    if (lookup.Filter.Ignores(glyph))
                    {
                        continue;
                    }

                    if (previous >= 0 && lookup.TryGetAdjustment((ushort)previous, glyph, out var firstAdvance, out var secondAdvance)
                        && (firstAdvance != 0 || secondAdvance != 0))
                    {
                        kernedPairs++;
                    }

                    previous = glyph;
                }
            }

            for (var i = 1; i < glyphs.Length && layout.LegacyKerning is { } legacy; i++)
            {
                if (legacy.Adjustment(glyphs[i - 1], glyphs[i]) != 0)
                {
                    kernedPairs++;
                }
            }
        }

        var shaped = Fill(font, shaped: true);
        var plain = Fill(font, shaped: false);
        if (shaped.CopyOut != plain.CopyOut)
        {
            throw new InvalidOperationException($"the shaped text copies out as \"{shaped.CopyOut}\", where plain it copies out as \"{plain.CopyOut}\"");
        }

        return (shaped.Ligatures, kernedPairs, shaped.Width, plain.Width);
    }

    // The fixed text through the text engine, kerned and ligated or neither: its natural width, after a fill at 40 points
    // too, with every line checked; how many ligatures it formed; and its natural fill's text as it copies out.
    private static (double Width, int Ligatures, string CopyOut) Fill(TrueTypeFont font, bool shaped)
    {
        var paragraph = PreparedParagraph.Prepare(new Paragraph([new TextSpan(ShapingText, new SpanStyle(font, 10, kerning: shaped, ligatures: shaped))]));
        var natural = paragraph.Fill(double.PositiveInfinity);
        foreach (var layout in new[] { natural, paragraph.Fill(40) })
        {
            foreach (var line in layout.Lines)
            {
                if (!double.IsFinite(line.Width))
                {
                    throw new InvalidOperationException($"a line of the fixed text is {line.Width} pt wide, shaped: {shaped}");
                }
            }
        }

        var ligatures = 0;
        var copyOut = new StringBuilder();
        foreach (var glyph in natural.Lines.SelectMany(line => line.Runs).SelectMany(run => run.Glyphs))
        {
            ligatures += glyph.Ligature == 0 ? 0 : 1;
            copyOut.Append(glyph.Ligature == 0 ? char.ConvertFromUtf32(glyph.CodePoint) : paragraph.LigatureText(glyph.Ligature));
        }

        return (natural.Width, ligatures, copyOut.ToString());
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

    /// <summary>
    /// Loads the first <see cref="MostFaces"/> of <paramref name="faces"/>, the listing of <paramref name="file"/>, and
    /// exercises each that loads, after checking it against its listing (see <see cref="CheckListing"/>). A face whose
    /// load throws a documented exception is refused, and one refused as unsupported is checked against its listing too
    /// (see <see cref="CheckLoadRefusal"/>).
    /// </summary>
    /// <returns>How many faces loaded, and whether each that loaded was accepted.</returns>
    internal static (int Loaded, bool Accepted) ExerciseFaces(byte[] file, IReadOnlyList<FontFaceInfo> faces)
    {
        var loaded = 0;
        var accepted = true;
        foreach (var face in faces.Take(MostFaces))
        {
            TrueTypeFont font;
            try
            {
                font = TrueTypeFont.Load(file, face.Index);
            }
            catch (InvalidDataException)
            {
                continue;
            }
            catch (NotSupportedException error)
            {
                CheckLoadRefusal(face, error);
                continue;
            }

            loaded++;
            CheckListing(face, font);
            accepted &= ExerciseFont(font);
        }

        return (loaded, accepted);
    }

    /// <summary>
    /// Checks that a face that loaded is what its listing says (spec FC-02): no reason to refuse it, no damage, and the
    /// font's family, PostScript name, registered weight and style.
    /// </summary>
    /// <exception cref="InvalidOperationException">The listing disagrees with the face, which is a finding.</exception>
    internal static void CheckListing(FontFaceInfo face, TrueTypeFont font)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(font);
        var weight = TrueTypeFont.RegisteredWeight(font.WeightClass);
        var problem = face.NotSupportedReason is { } reason ? $"gives a reason, \"{reason}\", and the face loads"
            : face.DamageReason is { } damage ? $"gives damage, \"{damage}\", and the face loads"
            : face.Family != font.FamilyName ? $"gives the family {face.Family ?? "null"}, and the face's is {font.FamilyName ?? "null"}"
            : face.PostScriptName != font.PostScriptName ? $"gives the PostScript name {face.PostScriptName ?? "null"}, and the face's is {font.PostScriptName ?? "null"}"
            : (int)face.Weight != weight ? $"gives the weight {(int)face.Weight}, and the face registers at {weight}"
            : face.Italic != font.IsItalic ? $"gives italic {face.Italic}, and the face's is {font.IsItalic}"
            : null;
        if (problem is not null)
        {
            throw new InvalidOperationException($"the listing of face {face.Index} {problem}");
        }
    }

    /// <summary>
    /// Checks that loading refuses a face as unsupported only as its listing says (spec FC-02): with the reason the
    /// listing gives, save the <c>CFF </c> table's own refusals, which the listing doesn't read (P3.26 plan, ruling 6).
    /// </summary>
    /// <exception cref="InvalidOperationException">The listing gives no reason, or another, which is a finding.</exception>
    internal static void CheckLoadRefusal(FontFaceInfo face, NotSupportedException refusal)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(refusal);
        if (refusal.Message == face.NotSupportedReason || refusal.Message.Contains("The 'CFF ' table has ", StringComparison.Ordinal))
        {
            return;
        }

        var listed = face.NotSupportedReason is { } reason ? $"gives the reason \"{reason}\"" : "gives no reason";
        throw new InvalidOperationException($"the listing of face {face.Index} {listed}, and loading refuses it: {refusal.Message}");
    }

    /// <summary>
    /// Checks a refusal by the listing (P3.26 plan, ruling 11): a single font it refuses must not load. A collection's
    /// refusal isn't checked, as the listing refuses one for any face's directory, and a face loads without reading the
    /// others.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file is a single font that loads, which is a finding.</exception>
    internal static void CheckRefusal(byte[] file, Exception refusal)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(refusal);
        if (file.Length >= 4 && FontCollection.IsCollection(file))
        {
            return;
        }

        try
        {
            TrueTypeFont.Load(file);
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            return;
        }

        throw new InvalidOperationException($"the listing refused the file ({refusal.Message}), and it loads");
    }

    // The file's faces are listed first, and a documented exception from the listing refuses the file; then the first
    // faces load (P3.26 plan, ruling 11). The file is accepted when one face loaded at least, and each that loaded was.
    private static bool Font(ReadOnlySpan<byte> data)
    {
        var file = data.ToArray();
        IReadOnlyList<FontFaceInfo> faces;
        try
        {
            faces = FontRegistry.ReadFaces(file);
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            CheckRefusal(file, error);
            return false;
        }

        var (loaded, accepted) = ExerciseFaces(file, faces);
        return loaded > 0 && accepted;
    }

    private static void Draw(IContainer container, byte[] file, int? number, ImageFit fit)
    {
        if (number is { } page)
        {
            container.Tiff(file, page, fit);
        }
        else
        {
            container.Image(file, fit);
        }
    }

    // The images package's formats, which the call reads once it is registered (P4 image formats spec, IF-01).
    private static bool AddedImage(byte[] file)
    {
        ImageFormats.Register();
        return Image(file);
    }

    // The pages are counted first, which refuses the file, and then each of the first is an image of its own: the first one as
    // Image draws it, and the others as Tiff does. The file is accepted when one of them is.
    private static bool Tiff(byte[] file)
    {
        var pages = 0;
        if (!Accepted(() => pages = TiffFile.PageCount(file), () => { }))
        {
            return false;
        }

        var accepted = AddedImage(file);
        for (var number = 2; number <= Math.Min(pages, MostPages); number++)
        {
            accepted |= Image(file, number);
        }

        return accepted;
    }

    // The call reads the file as RasterImage.Read does, or a page of a TIFF as TiffImage.Read does, so the read is that call,
    // and the call in the document reads it again.
    // A JPEG is then decoded, as downsampling decodes it, and drawn in a document that scales it down. A WebP, GIF, BMP or TIFF
    // is written both ways too, up to the sizes above, so that each run stays short, and a lossy WebP or a TIFF's decoded JPEGs
    // with exact pixels too.
    private static bool Image(byte[] file, int? number = null)
    {
        RasterImage? image = null;
        return Accepted(
            () => CheckProfile(image = number is { } page ? TiffImage.Read(file, page) : RasterImage.Read(file)),
            () =>
            {
                var added = image is WebPImage or GifImage or BmpImage or TiffImage;
                var pixels = (long)image!.PixelWidth * image.PixelHeight;
                if (added && pixels > MostPixels)
                {
                    return;
                }

                foreach (var exact in ExactPixelsFor(image))
                {
                    WriteAsItIs(file, exact, number);
                    if (image is JpegImage || (added && pixels <= MostScaledPixels))
                    {
                        CheckDownsampled(image, WriteDownsampled(file, image, exact, number).Diagnostics, ProblemOf(image));
                    }
                }
            });
    }

    /// <summary>Why <paramref name="image"/> can't be scaled down, which only an image whose JPEG was kept undecoded can have:
    /// its decoder's reason, or null.</summary>
    internal static string? ProblemOf(RasterImage image) => image switch
    {
        JpegImage jpeg => Decode(jpeg),
        TiffJpegImage page => Decode(page.Jpeg),
        _ => null,
    };

    // Whether it decodes or not, nothing may be thrown, and each row of the samples copies. It returns why it doesn't, if so.
    private static string? Decode(JpegImage image)
    {
        var samples = JpegDecoder.Decode(image, out var problem);
        CheckDecoded(samples, problem);
        var row = new byte[samples is null ? 0 : samples.Width * samples.Channels];
        for (var y = 0; y < samples?.Height; y++)
        {
            samples.CopyRow(y, row);
        }

        return problem;
    }

    // A colour profile the reader keeps is at most 16 MiB and passes IccProfile.Check again with its components (P4.2
    // plan, ruling 10). A reader that keeps a profile it didn't check is a finding.
    private static void CheckProfile(RasterImage image)
    {
        if (image.Profile is { } profile
            && (profile.Bytes.Length > IccProfile.MaxLength || IccProfile.Check(profile.Bytes.ToArray(), profile.Components, out _) is null))
        {
            throw new InvalidOperationException($"the image keeps a colour profile of {profile.Bytes.Length} bytes that IccProfile.Check doesn't keep");
        }
    }

    // How a built program breaks the flattener's promise, or null if it keeps it: at most 65,535 bytes, read token by
    // token, with no subroutine call or return, to one endchar at its end. A mask is (stems + 7) / 8 bytes long, and the
    // operands before it count as vstems (P3.24 plan, ruling 14).
    private static string? Broken(ReadOnlySpan<byte> program)
    {
        if (program.Length > ushort.MaxValue)
        {
            return $"is {program.Length} bytes, more than 65,535";
        }

        var (position, operands, stems) = (0, 0, 0);
        while (position < program.Length)
        {
            var b0 = program[position];
            if (b0 >= 32 || b0 == 28)
            {
                position += b0 switch { 28 => 3, <= 246 => 1, <= 254 => 2, _ => 5 };
                operands++;
                continue;
            }

            var at = position;
            position += b0 == 12 ? 2 : 1;
            switch (b0)
            {
                case 1 or 3 or 18 or 23:
                    stems += operands / 2;
                    break;
                case 19 or 20:
                    stems += operands / 2;
                    position += (stems + 7) / 8;
                    break;
                case 10 or 11 or 29:
                    return $"holds {(b0 == 10 ? "callsubr" : b0 == 11 ? "return" : "callgsubr")} at byte {at}";
                case 14:
                    return position == program.Length ? null : $"has endchar at byte {at} of {program.Length}";
            }

            operands = 0;
        }

        return "doesn't end with endchar";
    }

    /// <summary>
    /// Reads back a program <see cref="CffFontProgram.Build"/> wrote of <paramref name="glyphCount"/> glyphs (P3.25 plan,
    /// ruling 17): it must read as a CID-keyed CFF table of that many glyphs, with no global or local subroutines, and
    /// with 1 to <paramref name="sourceFontDicts"/> Font DICTs, as many as its source has at most. A read that throws, or
    /// a part that breaks this, throws <see cref="InvalidOperationException"/> as a finding.
    /// </summary>
    internal static void CheckEmbeddedProgram(byte[] program, int glyphCount, int sourceFontDicts)
    {
        CffTable table;
        try
        {
            table = CffTable.Read(program, glyphCount);
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            throw new InvalidOperationException($"the embedded program doesn't read back: {error.Message}", error);
        }

        var problem = !table.IsCidKeyed ? "isn't CID-keyed"
            : table.GlobalSubrs.Count != 0 ? $"has {table.GlobalSubrs.Count} global subroutines"
            : table.FontDicts.Any(fontDict => fontDict.LocalSubrs is not null) ? "has local subroutines"
            : table.FontDicts.Count > sourceFontDicts ? $"has {table.FontDicts.Count} Font DICTs, and its source {sourceFontDicts}"
            : null;
        if (problem is not null)
        {
            throw new InvalidOperationException($"the embedded program {problem}");
        }
    }

    // The program a document embeds, of every glyph, in place of the TrueType subset (P3.25 plan, ruling 17).
    private static bool ExerciseEmbeddedProgram(TrueTypeFont font)
    {
        byte[] program;
        try
        {
            program = CffFontProgram.Build(font, [.. Enumerable.Range(0, font.GlyphCount).Select(g => (ushort)g)], "Fuzz");
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException)
        {
            return false; // documented for a damaged glyph, and for one that computes
        }

        CheckEmbeddedProgram(program, font.GlyphCount, font.Cff!.FontDicts.Count);
        return true;
    }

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
