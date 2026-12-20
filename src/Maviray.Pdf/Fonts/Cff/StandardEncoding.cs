namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// The standard encoding of CFF's Appendix B: the SID of each code's glyph, for an accented glyph's components (spec
/// CF-02; P3.24 plan, ruling 15).
/// </summary>
internal static class StandardEncoding
{
    private static readonly byte[] Sids = Build();

    /// <summary>The SID of <paramref name="code"/>'s glyph, or 0 (<c>.notdef</c>) when the encoding doesn't map it.</summary>
    public static ushort Sid(int code) => code is >= 0 and <= 255 ? Sids[code] : (ushort)0;

    // Each run of codes maps to a run of SIDs; the codes between runs are .notdef.
    private static byte[] Build()
    {
        var sids = new byte[256];
        void Run(int firstCode, int lastCode, int firstSid)
        {
            for (var code = firstCode; code <= lastCode; code++)
            {
                sids[code] = (byte)(firstSid + code - firstCode);
            }
        }

        Run(32, 126, 1); // space to asciitilde
        Run(161, 175, 96); // exclamdown to fl
        Run(177, 180, 111); // endash to periodcentered
        Run(182, 189, 115); // paragraph to perthousand
        Run(191, 191, 123); // questiondown
        Run(193, 200, 124); // grave to dieresis
        Run(202, 203, 132); // ring, cedilla
        Run(205, 208, 134); // hungarumlaut to emdash
        Run(225, 225, 138); // AE
        Run(227, 227, 139); // ordfeminine
        Run(232, 235, 140); // Lslash to ordmasculine
        Run(241, 241, 144); // ae
        Run(245, 245, 145); // dotlessi
        Run(248, 251, 146); // lslash to germandbls
        return sids;
    }
}
