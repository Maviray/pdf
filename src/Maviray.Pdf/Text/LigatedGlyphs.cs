namespace Maviray.Pdf.Text;

/// <summary>
/// What a paragraph's ligatures leave besides its glyphs, which they rewrite in place (spec KL-02; P3.4 plan, ruling 3;
/// P3.5 plan, Task 6a).
/// </summary>
/// <param name="Continuing">Each ligature's code points after its first cluster, which continue it and draw nothing,
/// as [first, end), in order.</param>
/// <param name="Texts">Each ligature's text: <c>Texts[n - 1]</c> is the text of <see cref="PreparedGlyph.Ligature"/>
/// <c>n</c>.</param>
internal sealed record LigatedGlyphs((int First, int End)[] Continuing, string[] Texts);
