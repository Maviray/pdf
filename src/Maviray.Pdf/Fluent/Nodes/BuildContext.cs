using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// What a node needs to build its element: the text style it inherits, the registry its fonts come from, the images it
/// places, for the PDF/A check, if there is one (P2.11 plan, ruling 5), and what its page set asks of the engine, if
/// anything records it (P2.15 plan, ruling 1). The document's section names are claimed in <see cref="Sections"/>, and
/// a page component's content claims them for its <see cref="Owner"/> (P3.6 plan, ruling 4), each once in a composition,
/// which <see cref="Composed"/> keeps (P3.6 review, minor 1). Text hyphenates by the patterns of <see cref="Hyphenation"/>,
/// in its style's language, else the document's <see cref="Language"/> (HY-01; P3.11 plan, ruling 9).
/// </summary>
internal sealed record BuildContext(TextStyle Inherited, FontRegistry Fonts, PlacedImages? Images = null, LayoutNeeds? Needs = null, SectionNames? Sections = null, object? Owner = null, ISet<string>? Composed = null, HyphenationRegistry? Hyphenation = null, string? Language = null);
