using Maviray.Pdf.Imaging;

namespace Maviray.Pdf.Fluent.Nodes;

/// <summary>
/// What a node needs to build its element: the text style it inherits, the registry its fonts come from, and the list
/// its images join for the PDF/A check, if there is one (P2.11 plan, ruling 5).
/// </summary>
internal sealed record BuildContext(TextStyle Inherited, FontRegistry Fonts, List<RasterImage>? Images = null);
