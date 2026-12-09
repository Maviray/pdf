namespace Maviray.Pdf.Tests.Text.Hyphenation;

/// <summary>
/// A handmade pattern file for the hyphenation tests (P3.11 plan, ruling 4): Liang's patterns for <c>hyphenation</c>,
/// <c>f1f</c> and the exception <c>ta-ble</c>, with minimums of 2 and 3. They give <c>hy-phen-ation</c>,
/// <c>na-tion</c>, <c>of-fice</c> and <c>ta-ble</c>.
/// </summary>
internal static class TestHyphenationPatterns
{
    public const string Tex = """
        % hyphenmins:
        %     typesetting:
        %         left: 2
        %         right: 3
        \patterns{
        hy3ph he2n hena4 hen5at 1na n2at 1tio 2io o2n
        f1f
        }
        \hyphenation{
        ta-ble
        }
        """;

    /// <summary>The patterns, as <c>en</c>.</summary>
    public static HyphenationPatterns English { get; } = HyphenationPatterns.FromTex("en", Tex);

    /// <summary>A header that gives the minimums <paramref name="left"/> and <paramref name="right"/>.</summary>
    public static string Header(int left, int right) =>
        $"% hyphenmins:\n%     typesetting:\n%         left: {left}\n%         right: {right}\n";
}
