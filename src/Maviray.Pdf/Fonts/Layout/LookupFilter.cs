namespace Maviray.Pdf.Fonts.Layout;

/// <summary>
/// Which glyphs a lookup's flags ignore, with GDEF's classes (spec OT-01; P3.2 plan, ruling 10). Bases, ligatures and
/// marks are ignored by their flags; under <c>UseMarkFilteringSet</c> a mark outside the set is ignored, which wins over
/// the attachment type; under an attachment type, a mark of another class is. <c>RightToLeft</c> has no effect here, and
/// without GDEF nothing is ignored.
/// </summary>
internal readonly struct LookupFilter
{
    private const ushort IgnoreBaseGlyphs = 0x0002;
    private const ushort IgnoreLigatures = 0x0004;
    private const ushort IgnoreMarks = 0x0008;
    private const ushort UseMarkFilteringSet = 0x0010;

    private readonly ushort _markFilteringSet;
    private readonly GlyphDefinitionTable? _definitions;

    public LookupFilter(ushort flags, ushort markFilteringSet, GlyphDefinitionTable? definitions)
    {
        Flags = flags;
        _markFilteringSet = markFilteringSet;
        _definitions = definitions;
    }

    /// <summary>The lookup's flags, as its table gives them.</summary>
    public ushort Flags { get; }

    /// <summary>Whether the lookup skips <paramref name="glyph"/> when it matches.</summary>
    public bool Ignores(ushort glyph)
    {
        if (_definitions is null)
        {
            return false;
        }

        switch (_definitions.GlyphClass(glyph))
        {
            case 1:
                return (Flags & IgnoreBaseGlyphs) != 0;
            case 2:
                return (Flags & IgnoreLigatures) != 0;
            case 3:
                if ((Flags & IgnoreMarks) != 0)
                {
                    return true;
                }

                if ((Flags & UseMarkFilteringSet) != 0)
                {
                    return !_definitions.IsInMarkSet(_markFilteringSet, glyph);
                }

                var attachmentType = Flags >> 8;
                return attachmentType != 0 && _definitions.MarkAttachmentClass(glyph) != attachmentType;
            default:
                return false;
        }
    }
}
