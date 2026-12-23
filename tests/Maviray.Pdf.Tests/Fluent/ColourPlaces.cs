namespace Maviray.Pdf.Tests.Fluent;

// The twelve places a document draws a colour (spec CM-02; P4.3 plan, Tasks 2 and 3): each straight in a page's content,
// so that its element's path is "Page 1 > Content > <element>", or the page's own colour.
internal static class ColourPlaces
{
    public static readonly string[] Names =
    [
        "text", "spanbg", "underline", "strike", "background", "border", "hline", "vline", "canvasfill", "canvasstroke", "shadow", "page",
    ];

    public static void Compose(PageBuilder page, string place, Color color)
    {
        if (place == "page")
        {
            page.Background(color);
            page.Content().Text("Ink");
        }
        else
        {
            Draw(page.Content(), place, color);
        }
    }

    // The canvas's rectangle is filled at an opacity of 0.5, and the shadow has a blur of 0, so it is a fill.
    public static void Draw(IContainer container, string place, Color color)
    {
        switch (place)
        {
            case "text":
                container.Text("Ink").FontColor(color);
                break;
            case "spanbg":
                container.Text("Ink").BackgroundColor(color);
                break;
            case "underline":
                container.Text("Ink").Underline(TextLineStyle.Solid, color);
                break;
            case "strike":
                container.Text("Ink").Strikethrough(TextLineStyle.Wavy, color);
                break;
            case "background":
                container.Background(color).Height(20);
                break;
            case "border":
                container.Border(2, color).Height(20);
                break;
            case "hline":
                container.HorizontalLine(2, color);
                break;
            case "vline":
                container.VerticalLine(2, color);
                break;
            case "canvasfill":
                container.Canvas(50, 20, canvas => canvas.Rectangle(0, 0, 50, 20).Fill(color, 0.5));
                break;
            case "canvasstroke":
                container.Canvas(50, 20, canvas => canvas.Line(0, 10, 50, 10).Stroke(color, 2));
                break;
            case "shadow":
                container.Shadow(color, 0, 5, 5).Background(Color.White).Height(20);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(place), place, "There is no such place.");
        }
    }
}
