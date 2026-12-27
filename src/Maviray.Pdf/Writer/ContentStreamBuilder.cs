namespace Maviray.Pdf.Writer;

/// <summary>
/// Writes a page's content stream (spec D-09): operators in PDF user space, in points, with the origin at the bottom
/// left. Colours are in DeviceRGB or DeviceCMYK (CM-02). It tracks the fill colour, stroke colour, line width, and font
/// and size, so a setting that is already current writes nothing, and it refuses any operator order the PDF specification
/// doesn't allow.
/// </summary>
internal sealed class ContentStreamBuilder : IDisposable
{
    /// <summary>
    /// The most CIDs one string holds. PDF/A holds a string to 32,767 bytes, and a CID is two of them (spec E-04).
    /// </summary>
    internal const int MaxStringGlyphs = 16_383;

    private readonly MemoryStream _buffer = new();
    private readonly PdfOutput _output;
    private readonly FontResources? _fonts;
    private readonly ImageResources? _images;
    private readonly List<PdfFont> _fontsUsed = [];
    private readonly List<(PdfName Name, PdfReference Reference)> _imagesUsed = [];
    private readonly List<(PdfName Name, double FillOpacity, double StrokeOpacity)> _extGStatesUsed = [];
    private readonly Stack<GraphicsState> _saved = new();

    // Every tracked value starts unknown (null), so the first setting on a page is always written. The font belongs to
    // the graphics state: it survives ET and is saved and restored by q and Q.
    private GraphicsState _state;
    private bool _pathOpen;
    private bool _inText;
    private bool _finished;

    /// <summary>A builder for graphics only: setting a font throws.</summary>
    public ContentStreamBuilder()
        : this(null)
    {
    }

    /// <summary>
    /// A builder whose fonts get their resource names from <paramref name="fonts"/>, and its images theirs from
    /// <paramref name="images"/>.
    /// </summary>
    public ContentStreamBuilder(FontResources? fonts, ImageResources? images = null)
    {
        _fonts = fonts;
        _images = images;
        _output = new PdfOutput(_buffer, bufferSize: 4096);
    }

    /// <summary>True until the first operator is written.</summary>
    public bool IsEmpty => _output.Position == 0;

    /// <summary>The fonts this content stream set, each once, for the page's <c>/Resources</c>.</summary>
    public IReadOnlyCollection<PdfFont> FontsUsed => _fontsUsed;

    /// <summary>
    /// Whether it drew an image with a soft mask (spec IM-07), or set an opacity below 1 (VG-03), so its page needs a
    /// transparency group.
    /// </summary>
    public bool NeedsTransparencyGroup { get; private set; }

    /// <summary>
    /// The opacity states this content stream set, each once, in order of first use, for the page's <c>/ExtGState</c>
    /// resources (VG-03). Each is written with both <c>/ca</c> and <c>/CA</c>, so one that restores full opacity works too.
    /// </summary>
    public IReadOnlyCollection<(PdfName Name, double FillOpacity, double StrokeOpacity)> ExtGStatesUsed => _extGStatesUsed;

    /// <summary>The images this content stream drew, each once, for the page's <c>/Resources</c>.</summary>
    public IReadOnlyCollection<(PdfName Name, PdfReference Reference)> ImagesUsed => _imagesUsed;

    /// <summary>
    /// The deepest the graphics states may nest, or null for no limit: PDF/A's 28 on a PDF/A page (P3.19 review, minor 3).
    /// </summary>
    public int? NestingLimit { get; init; }

    /// <summary>Writes <c>q</c>: saves the graphics state, including the tracked values.</summary>
    /// <exception cref="InvalidOperationException">A path or a text object is open, or the states would nest deeper than
    /// <see cref="NestingLimit"/>.</exception>
    public ContentStreamBuilder SaveState()
    {
        ThrowIfPathOpenOrInText("SaveState (q)");
        if (_saved.Count >= NestingLimit)
        {
            throw new InvalidOperationException(
                $"PDF/A allows graphics states (q) nested at most {NestingLimit} deep, and this page nests them deeper. "
                + "Nest fewer transforms, rounded corners or clips.");
        }

        _saved.Push(_state);
        return Operator("q"u8);
    }

    /// <summary>Writes <c>Q</c>: restores the graphics state saved by the matching <see cref="SaveState"/>.</summary>
    public ContentStreamBuilder RestoreState()
    {
        ThrowIfPathOpenOrInText("RestoreState (Q)");
        if (_saved.Count == 0)
        {
            throw new InvalidOperationException("RestoreState (Q) has no matching SaveState (q).");
        }

        _state = _saved.Pop();
        return Operator("Q"u8);
    }

    /// <summary>Writes <c>cm</c>: concatenates the matrix [a b c d e f] with the current transformation.</summary>
    public ContentStreamBuilder Transform(double a, double b, double c, double d, double e, double f)
    {
        ThrowIfPathOpenOrInText("Transform (cm)");
        CheckMatrix(a, b, c, d, e, f);
        Operands(a, b, c, d);
        Operands(e, f);
        return Operator("cm"u8);
    }

    /// <summary>
    /// Writes <c>Do</c> for <paramref name="image"/>, which the document writes at its first use (spec IM-07), or when it
    /// closes if it scales images down. The image fills the unit square of the current transformation, so a
    /// <see cref="Transform"/> places it first.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="area">The points that its stored width and height cover on the page, which say how many of its pixels the
    /// draw needs (P4 image downsampling spec, DS-01). Without them it needs them all.</param>
    /// <exception cref="InvalidOperationException">This builder has no image resources, or a path or text object is open.</exception>
    public ContentStreamBuilder DrawImage(Imaging.RasterImage image, (double Width, double Height)? area = null)
    {
        ArgumentNullException.ThrowIfNull(image);
        ThrowIfPathOpenOrInText("DrawImage (Do)");
        if (_images is null)
        {
            throw new InvalidOperationException("This content stream has no image resources, so it can't draw an image.");
        }

        var used = _images.Use(image, area);
        NeedsTransparencyGroup |= image.HasSoftMask;
        if (!_imagesUsed.Contains(used))
        {
            _imagesUsed.Add(used);
        }

        used.Name.WriteTo(_output);
        _output.WriteByte((byte)' ');
        return Operator("Do"u8);
    }

    /// <summary>
    /// Writes <c>Do</c> for the image of a shadow of <paramref name="color"/> through <paramref name="mask"/>, which the
    /// document writes at its first use (spec DC-02; P3.19 plan, ruling 12). It fills the unit square of the current
    /// transformation, as an image does, and its page needs a transparency group, as for any soft mask.
    /// </summary>
    /// <exception cref="InvalidOperationException">This builder has no image resources, or a path or text object is open.</exception>
    public ContentStreamBuilder DrawShadow(Drawing.ShadowMask mask, DeviceColor color)
    {
        ArgumentNullException.ThrowIfNull(mask);
        ThrowIfPathOpenOrInText("DrawShadow (Do)");
        if (_images is null)
        {
            throw new InvalidOperationException("This content stream has no image resources, so it can't draw a shadow.");
        }

        var used = _images.UseShadow(mask, color);
        NeedsTransparencyGroup = true;
        if (!_imagesUsed.Contains(used))
        {
            _imagesUsed.Add(used);
        }

        used.Name.WriteTo(_output);
        _output.WriteByte((byte)' ');
        return Operator("Do"u8);
    }

    /// <summary>Writes <c>w</c>, unless <paramref name="width"/> is already the line width.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The width is negative, or not a number a PDF can hold. Zero is
    /// allowed: it draws the thinnest line the device can.</exception>
    public ContentStreamBuilder SetLineWidth(double width)
    {
        ThrowIfPathOpen();
        Check(width, nameof(width));
        if (width < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "A line width can't be negative.");
        }

        if (_state.LineWidth == width)
        {
            return this;
        }

        _state = _state with { LineWidth = width };
        Operands(width);
        return Operator("w"u8);
    }

    /// <summary>
    /// Writes <c>rg</c> for an RGB colour, or <c>k</c> for a CMYK one, with each value divided by 100 (spec CM-02), unless
    /// <paramref name="color"/> is already the fill colour. An RGB colour is never the same as a CMYK one. Allowed inside
    /// text.
    /// </summary>
    public ContentStreamBuilder SetFillColor(DeviceColor color)
    {
        ThrowIfPathOpen();
        if (_state.Fill == color)
        {
            return this;
        }

        _state = _state with { Fill = color };
        return WriteColor(color, "rg"u8, "k"u8);
    }

    /// <summary>
    /// Writes <c>RG</c> for an RGB colour, or <c>K</c> for a CMYK one, with each value divided by 100 (spec CM-02), unless
    /// <paramref name="color"/> is already the stroke colour. An RGB colour is never the same as a CMYK one. Allowed inside
    /// text.
    /// </summary>
    public ContentStreamBuilder SetStrokeColor(DeviceColor color)
    {
        ThrowIfPathOpen();
        if (_state.Stroke == color)
        {
            return this;
        }

        _state = _state with { Stroke = color };
        return WriteColor(color, "RG"u8, "K"u8);
    }

    /// <summary>Writes <c>m</c>: starts a subpath of the current path, which stays open until it is painted or clipped.</summary>
    public ContentStreamBuilder MoveTo(double x, double y)
    {
        ThrowIfInText("MoveTo (m)");
        Check(x, nameof(x));
        Check(y, nameof(y));
        Operands(x, y);
        _pathOpen = true;
        return Operator("m"u8);
    }

    /// <summary>Writes <c>l</c>: a straight line from the current point.</summary>
    /// <exception cref="InvalidOperationException">No path is open.</exception>
    public ContentStreamBuilder LineTo(double x, double y)
    {
        ThrowIfNoPath("LineTo (l)");
        Check(x, nameof(x));
        Check(y, nameof(y));
        Operands(x, y);
        return Operator("l"u8);
    }

    /// <summary>Writes <c>c</c>: a cubic Bézier curve from the current point, with handles (x1, y1) and (x2, y2).</summary>
    /// <exception cref="InvalidOperationException">No path is open.</exception>
    public ContentStreamBuilder CurveTo(double x1, double y1, double x2, double y2, double x3, double y3)
    {
        ThrowIfNoPath("CurveTo (c)");
        CheckMatrix(x1, y1, x2, y2, x3, y3);
        Operands(x1, y1, x2, y2);
        Operands(x3, y3);
        return Operator("c"u8);
    }

    /// <summary>Writes <c>h</c>: closes the current subpath. The path stays open.</summary>
    /// <exception cref="InvalidOperationException">No path is open.</exception>
    public ContentStreamBuilder ClosePath()
    {
        ThrowIfNoPath("ClosePath (h)");
        return Operator("h"u8);
    }

    /// <summary>Writes <c>W n</c>: intersects the clip with the current path, by the nonzero rule, and ends the path.</summary>
    /// <exception cref="InvalidOperationException">No path is open.</exception>
    public ContentStreamBuilder ClipAndEndPath()
    {
        ThrowIfNoPath("ClipAndEndPath (W n)");
        _pathOpen = false;
        return Operator("W n"u8);
    }

    /// <summary>Writes <c>d</c>: the dash pattern, from phase 0. An empty pattern draws solid lines.</summary>
    public ContentStreamBuilder SetDash(ReadOnlySpan<double> pattern)
    {
        ThrowIfPathOpen();
        foreach (var length in pattern)
        {
            Check(length, nameof(pattern));
        }

        _output.WriteByte((byte)'[');
        for (var i = 0; i < pattern.Length; i++)
        {
            if (i > 0)
            {
                _output.WriteByte((byte)' ');
            }

            _output.WriteNumber(pattern[i]);
        }

        _output.Write("] 0 "u8);
        return Operator("d"u8);
    }

    /// <summary>Writes <c>J</c>: the line cap.</summary>
    public ContentStreamBuilder SetLineCap(LineCap cap)
    {
        ThrowIfPathOpen();
        Operands((int)cap);
        return Operator("J"u8);
    }

    /// <summary>Writes <c>j</c>: the line join.</summary>
    public ContentStreamBuilder SetLineJoin(LineJoin join)
    {
        ThrowIfPathOpen();
        Operands((int)join);
        return Operator("j"u8);
    }

    /// <summary>
    /// Writes <c>/GSn gs</c> for the opacity pair, unless it is already current: full opacity is current at the start.
    /// Each distinct pair gets the next name, <c>GS1</c> first, in order of first use (VG-03).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">An opacity isn't from 0 to 1.</exception>
    public ContentStreamBuilder SetOpacity(double fill, double stroke)
    {
        ThrowIfPathOpen();
        if (!(fill >= 0 && fill <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(fill), fill, "An opacity runs from 0 to 1.");
        }

        if (!(stroke >= 0 && stroke <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(stroke), stroke, "An opacity runs from 0 to 1.");
        }

        if ((_state.Opacity ?? (1, 1)) == (fill, stroke))
        {
            return this;
        }

        _state = _state with { Opacity = (fill, stroke) };
        var index = _extGStatesUsed.FindIndex(used => used.FillOpacity == fill && used.StrokeOpacity == stroke);
        if (index < 0)
        {
            index = _extGStatesUsed.Count;
            _extGStatesUsed.Add((new PdfName($"GS{index + 1}"), fill, stroke));
        }

        NeedsTransparencyGroup |= fill < 1 || stroke < 1;
        _extGStatesUsed[index].Name.WriteTo(_output);
        _output.WriteByte((byte)' ');
        return Operator("gs"u8);
    }

    /// <summary>Writes <c>re</c>: adds a rectangle to the current path, which stays open until it is painted.</summary>
    public ContentStreamBuilder Rectangle(double x, double y, double width, double height)
    {
        ThrowIfInText("Rectangle (re)");
        Check(x, nameof(x));
        Check(y, nameof(y));
        Check(width, nameof(width));
        Check(height, nameof(height));
        Operands(x, y, width, height);
        _pathOpen = true;
        return Operator("re"u8);
    }

    /// <summary>Writes <c>f</c>: fills the current path.</summary>
    public ContentStreamBuilder Fill() => Paint("f"u8);

    /// <summary>Writes <c>S</c>: strokes the current path.</summary>
    public ContentStreamBuilder Stroke() => Paint("S"u8);

    /// <summary>Writes <c>B</c>: fills, then strokes, the current path.</summary>
    public ContentStreamBuilder FillAndStroke() => Paint("B"u8);

    /// <summary>Writes <c>BT</c>: begins a text object.</summary>
    public ContentStreamBuilder BeginText()
    {
        ThrowIfPathOpenOrInText("BeginText (BT)");
        _inText = true;
        return Operator("BT"u8);
    }

    /// <summary>Writes <c>ET</c>: ends the text object.</summary>
    public ContentStreamBuilder EndText()
    {
        ThrowIfNotInText("EndText (ET)");
        _inText = false;
        return Operator("ET"u8);
    }

    /// <summary>Writes <c>Tf</c>, unless <paramref name="font"/> at <paramref name="size"/> is already current.</summary>
    /// <exception cref="InvalidOperationException">This builder has no font resources, or no text object is open.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> isn't a number a PDF can hold. Nothing is
    /// written, reserved or tracked then.</exception>
    /// <exception cref="ArgumentException"><paramref name="font"/> was embedded in another document (NFR-04).</exception>
    public ContentStreamBuilder SetFont(PdfFont font, double size)
    {
        ArgumentNullException.ThrowIfNull(font);
        ThrowIfNotInText("SetFont (Tf)");
        Check(size, nameof(size));
        if (_fonts is null)
        {
            throw new InvalidOperationException("This content stream has no font resources, so it can't set a font.");
        }

        if (font is EmbeddedFont embedded && !ReferenceEquals(embedded.Resources, _fonts))
        {
            throw new ArgumentException(
                "The font was embedded in another document. Embed the TrueType font in this document with EmbedFont.", nameof(font));
        }

        if (ReferenceEquals(_state.Font, font) && _state.FontSize == size)
        {
            return this;
        }

        var name = _fonts.NameOf(font);
        if (!_fontsUsed.Contains(font))
        {
            _fontsUsed.Add(font);
        }

        _state = _state with { Font = font, FontSize = size };
        name.WriteTo(_output);
        _output.WriteByte((byte)' ');
        Operands(size);
        return Operator("Tf"u8);
    }

    /// <summary>Writes <c>Tm</c>: sets the text matrix, and the start of the next line, to [a b c d e f].</summary>
    public ContentStreamBuilder SetTextMatrix(double a, double b, double c, double d, double e, double f)
    {
        ThrowIfNotInText("SetTextMatrix (Tm)");
        CheckMatrix(a, b, c, d, e, f);
        Operands(a, b, c, d);
        Operands(e, f);
        return Operator("Tm"u8);
    }

    /// <summary>Writes <c>Tj</c>: shows <paramref name="text"/> in the current standard font, encoded with WinAnsi.</summary>
    /// <exception cref="ArgumentException">A character has no WinAnsi code. Nothing is written then.</exception>
    /// <exception cref="InvalidOperationException">No text object is open, no font is set, or the font is an embedded
    /// one, which <see cref="ShowGlyphs(ReadOnlySpan{ushort})"/> draws.</exception>
    public ContentStreamBuilder ShowText(string text)
    {
        ThrowIfNotInText("ShowText (Tj)");
        if (_state.Font is null)
        {
            throw new InvalidOperationException("ShowText (Tj) needs a font. Call SetFont first.");
        }

        if (_state.Font is not StandardFont)
        {
            throw new InvalidOperationException("ShowText (Tj) draws a standard font. Draw an embedded font with ShowGlyphs.");
        }

        // Encoded before anything is written, so an unencodable character leaves the stream unchanged.
        var bytes = WinAnsiEncoding.Encode(text);
        PdfString.WriteLiteral(_output, bytes);
        _output.WriteByte((byte)' ');
        return Operator("Tj"u8);
    }

    /// <summary>
    /// Writes <c>Tj</c>: shows <paramref name="cids"/> in the current embedded font, as one hex string of four uppercase
    /// digits per CID (spec F-10). More than <see cref="MaxStringGlyphs"/> are several strings, each with its own
    /// <c>Tj</c>, which draws the same.
    /// </summary>
    /// <exception cref="InvalidOperationException">No text object is open, no font is set, or the font is a standard
    /// one, which <see cref="ShowText"/> draws.</exception>
    /// <exception cref="ArgumentException">A CID is 0 or one the font hasn't assigned. Nothing is written then.</exception>
    public ContentStreamBuilder ShowGlyphs(ReadOnlySpan<ushort> cids)
    {
        CheckGlyphs("ShowGlyphs (Tj)", cids);

        do
        {
            var count = Math.Min(cids.Length, MaxStringGlyphs);
            _output.WriteByte((byte)'<');
            foreach (var cid in cids[..count])
            {
                WriteCid(cid);
            }

            _output.WriteByte((byte)'>');
            _output.WriteByte((byte)' ');
            _ = Operator("Tj"u8);
            cids = cids[count..];
        }
        while (cids.Length > 0);

        return this;
    }

    /// <summary>
    /// Writes <c>TJ</c>: shows <paramref name="cids"/> in the current embedded font, with an extra advance in points
    /// after each one (spec T-13). Each run of CIDs with no extra advance between them is one hex string, or several of
    /// at most <see cref="MaxStringGlyphs"/>, and an extra advance d is written after its CID as -d * 1000 / the font
    /// size; an advance of 0 writes nothing. This is how letter spacing is drawn, because <c>Tw</c> doesn't apply to
    /// two-byte codes.
    /// </summary>
    /// <exception cref="InvalidOperationException">No text object is open, no font is set, the font is a standard one,
    /// or an advance isn't 0 at font size 0.</exception>
    /// <exception cref="ArgumentException">A CID is 0 or one the font hasn't assigned, or the two spans differ in
    /// length. Nothing is written then.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An advance isn't finite, or its number isn't one a PDF can hold.
    /// Nothing is written then.</exception>
    public ContentStreamBuilder ShowGlyphs(ReadOnlySpan<ushort> cids, ReadOnlySpan<double> extraAdvances)
    {
        CheckGlyphs("ShowGlyphs (TJ)", cids);
        if (extraAdvances.Length != cids.Length)
        {
            throw new ArgumentException(
                $"There are {cids.Length} CIDs and {extraAdvances.Length} extra advances. Give one advance per CID.", nameof(extraAdvances));
        }

        var size = _state.FontSize ?? 0;
        foreach (var advance in extraAdvances)
        {
            if (!double.IsFinite(advance))
            {
                throw new ArgumentOutOfRangeException(nameof(extraAdvances), advance, "An extra advance must be a finite number of points.");
            }

            if (advance != 0)
            {
                if (size == 0)
                {
                    throw new InvalidOperationException("ShowGlyphs (TJ) can't write an extra advance at font size 0.");
                }

                Check(-advance * 1000 / size, nameof(extraAdvances));
            }
        }

        _output.WriteByte((byte)'[');
        var inString = 0;
        for (var i = 0; i < cids.Length; i++)
        {
            if (inString == 0)
            {
                _output.WriteByte((byte)'<');
            }

            WriteCid(cids[i]);
            inString++;
            var isLast = i == cids.Length - 1;
            if (extraAdvances[i] == 0 && inString < MaxStringGlyphs && !isLast)
            {
                continue;
            }

            _output.WriteByte((byte)'>');
            inString = 0;
            if (extraAdvances[i] != 0)
            {
                _output.WriteByte((byte)' ');
                _output.WriteNumber(-extraAdvances[i] * 1000 / size);
            }

            if (!isLast)
            {
                _output.WriteByte((byte)' ');
            }
        }

        _output.WriteByte((byte)']');
        _output.WriteByte((byte)' ');
        return Operator("TJ"u8);
    }

    /// <summary>Returns the content stream's bytes. The builder can't be used afterwards.</summary>
    /// <exception cref="InvalidOperationException">A path or a text object is still open, or a <c>q</c> has no matching
    /// <c>Q</c>.</exception>
    public byte[] Finish()
    {
        ThrowIfFinished();
        if (_pathOpen)
        {
            throw new InvalidOperationException("A path is still open. Paint it with Fill, Stroke or FillAndStroke first.");
        }

        if (_inText)
        {
            throw new InvalidOperationException("A text object is still open. End it with EndText first.");
        }

        if (_saved.Count > 0)
        {
            throw new InvalidOperationException($"{_saved.Count} SaveState (q) without a matching RestoreState (Q).");
        }

        _output.Flush();
        _finished = true;
        return _buffer.ToArray();
    }

    public void Dispose()
    {
        _output.Dispose();
        _buffer.Dispose();
    }

    private ContentStreamBuilder Paint(ReadOnlySpan<byte> paintOperator)
    {
        ThrowIfInText("Painting a path");
        if (!_pathOpen)
        {
            throw new InvalidOperationException("There is no path to paint. Build one with MoveTo or Rectangle first.");
        }

        _pathOpen = false;
        return Operator(paintOperator);
    }

    // The checks both forms of ShowGlyphs make before writing anything.
    private void CheckGlyphs(string operatorName, ReadOnlySpan<ushort> cids)
    {
        ThrowIfNotInText(operatorName);
        if (_state.Font is not EmbeddedFont font)
        {
            throw new InvalidOperationException(_state.Font is null
                ? $"{operatorName} needs a font. Call SetFont first."
                : $"{operatorName} draws an embedded font. Draw a standard font with ShowText.");
        }

        foreach (var cid in cids)
        {
            if (!font.IsAssigned(cid))
            {
                throw new ArgumentException($"CID {cid} isn't one the font has assigned. Get CIDs from EmbeddedFont.Encode.", nameof(cids));
            }
        }
    }

    private void WriteCid(ushort cid)
    {
        _output.WriteHex((byte)(cid >> 8));
        _output.WriteHex((byte)cid);
    }

    // Operands are checked before any of them is written, so a call that throws leaves the stream and the tracked state
    // as they were. Writing checks them again, but by then a bad value would have left half an operator behind.
    private static void Check(double value, string paramName) => PdfNumberFormat.ThrowIfOutOfRange(value, paramName);

    private static void CheckMatrix(double a, double b, double c, double d, double e, double f)
    {
        Check(a, nameof(a));
        Check(b, nameof(b));
        Check(c, nameof(c));
        Check(d, nameof(d));
        Check(e, nameof(e));
        Check(f, nameof(f));
    }

    private ContentStreamBuilder WriteColor(DeviceColor color, ReadOnlySpan<byte> rgb, ReadOnlySpan<byte> cmyk)
    {
        if (color.Cmyk is { } ink)
        {
            Operands(ink.Cyan / 100, ink.Magenta / 100, ink.Yellow / 100, ink.Black / 100);
            return Operator(cmyk);
        }

        Operands(color.Rgb.Red, color.Rgb.Green, color.Rgb.Blue);
        return Operator(rgb);
    }

    private void Operands(params ReadOnlySpan<double> values)
    {
        foreach (var value in values)
        {
            _output.WriteNumber(value);
            _output.WriteByte((byte)' ');
        }
    }

    private ContentStreamBuilder Operator(ReadOnlySpan<byte> name)
    {
        _output.Write(name);
        _output.WriteByte((byte)'\n');
        return this;
    }

    // Between building a path and painting it, PDF allows only more path construction.
    private void ThrowIfPathOpen()
    {
        ThrowIfFinished();
        if (_pathOpen)
        {
            throw new InvalidOperationException(
                "A path is open. Paint it with Fill, Stroke or FillAndStroke before changing the graphics state.");
        }
    }

    // Inside BT…ET, PDF allows no path operators and none of q, Q and cm.
    private void ThrowIfInText(string operation)
    {
        ThrowIfFinished();
        if (_inText)
        {
            throw new InvalidOperationException($"{operation} isn't allowed inside a text object. Call EndText first.");
        }
    }

    private void ThrowIfNoPath(string operation)
    {
        ThrowIfInText(operation);
        if (!_pathOpen)
        {
            throw new InvalidOperationException($"{operation} needs an open path. Start one with MoveTo or Rectangle.");
        }
    }

    private void ThrowIfPathOpenOrInText(string operation)
    {
        ThrowIfPathOpen();
        ThrowIfInText(operation);
    }

    private void ThrowIfNotInText(string operation)
    {
        ThrowIfFinished();
        if (!_inText)
        {
            throw new InvalidOperationException($"{operation} is only allowed inside a text object. Call BeginText first.");
        }
    }

    private void ThrowIfFinished()
    {
        if (_finished)
        {
            throw new InvalidOperationException("The content stream is finished.");
        }
    }

    // The values the builder tracks; null means not known yet.
    // Opacity is null at the start, which is full opacity for fill and stroke.
    private record struct GraphicsState(DeviceColor? Fill, DeviceColor? Stroke, double? LineWidth, PdfFont? Font, double? FontSize, (double Fill, double Stroke)? Opacity);
}
