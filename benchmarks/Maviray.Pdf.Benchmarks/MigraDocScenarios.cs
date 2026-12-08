namespace Maviray.Pdf.Benchmarks;

using System.Globalization;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

/// <summary>
/// The benchmark scenarios, built with PDFsharp/MigraDoc as nearly as the library builds them (P3 kerning, ligatures and
/// benchmarks spec, BM-01; P3.1 plan, ruling 7): A4 pages with margins of 20 mm, Noto Sans at 10 pt. Where MigraDoc has no
/// equal of what the library does, the scenario says so, for the reports. The usings sit inside the namespace, so MigraDoc's
/// <c>Document</c>, <c>Unit</c> and <c>Color</c> are meant here, not the library's.
/// </summary>
public static class MigraDocScenarios
{
    // The width between the margins: 210 mm less 2 × 20 mm.
    private static readonly double ContentWidth = Unit.FromMillimeter(170).Point;

    private static readonly Lazy<IReadOnlyList<string>> ImagePaths = new(WriteImages);

    static MigraDocScenarios() => GlobalFontSettings.FontResolver ??= new NotoFontResolver();

    /// <summary>The scenario's document, built and written.</summary>
    public static byte[] Run(Scenario scenario) => scenario switch
    {
        Scenario.Invoice => Invoice(),
        Scenario.Report => Report(),
        Scenario.Table => Table(),
        Scenario.Catalogue => Catalogue(),
        _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Not a scenario."),
    };

    /// <summary>A one-page invoice: a header, two addresses, 12 items in a table, three totals and a footer.</summary>
    public static byte[] Invoice() => Render(section =>
    {
        var title = section.Headers.Primary.AddParagraph("Rechnung RE-2026-0042");
        title.Format.Font.Size = 16;
        title.Format.Font.Bold = true;

        var addresses = section.AddTable();
        addresses.AddColumn(Unit.FromPoint(ContentWidth / 2));
        addresses.AddColumn(Unit.FromPoint(ContentWidth / 2));
        var row = addresses.AddRow();
        foreach (var (cell, lines) in new[] { (0, "Maviray GmbH|Musterstraße 1|50667 Köln"), (1, "Yıldız Lojistik GmbH|Königsallee 12|40212 Düsseldorf") })
        {
            foreach (var line in lines.Split('|'))
            {
                row.Cells[cell].AddParagraph(line);
            }
        }

        section.AddParagraph().Format.SpaceAfter = Unit.FromPoint(12);
        var table = Columns(section, (30, false), (ContentWidth - 215, false), (45, true), (70, true), (70, true));
        Header(table, "Pos.", "Beschreibung", "Menge", "Einzelpreis", "Betrag");
        for (var item = 1; item <= 12; item++)
        {
            Row(table, item.ToString(CultureInfo.InvariantCulture), string.Create(CultureInfo.InvariantCulture, $"Wartung und Pflege, Los {item:000}"), "4", "380,00 €", "1.520,00 €");
        }

        foreach (var (text, bold) in new[] { ("Nettobetrag 18.240,00 €", false), ("Umsatzsteuer 19 % 3.465,60 €", false), ("Gesamtbetrag 21.705,60 €", true) })
        {
            var total = section.AddParagraph(text);
            total.Format.Alignment = ParagraphAlignment.Right;
            total.Format.Font.Bold = bold;
        }

        PageFooter(section);
    });

    /// <summary>
    /// The text report: the library's paragraphs, justified, under a header and over a footer with the page's number and
    /// count. MigraDoc has no tally, so its footer has no running total of words, and its page count is its own.
    /// </summary>
    public static byte[] Report() => Render(section =>
    {
        section.Headers.Primary.AddParagraph("Jahresbericht 2026").Format.Font.Bold = true;
        for (var n = 0; n < LibraryScenarios.ReportParagraphs; n++)
        {
            var paragraph = section.AddParagraph(ScenarioText.Paragraph(n));
            paragraph.Format.Alignment = ParagraphAlignment.Justify;
            paragraph.Format.SpaceAfter = Unit.FromPoint(6);
        }

        PageFooter(section);
    });

    /// <summary>A table of 5,000 rows across pages, with five columns, its header repeated on every page.</summary>
    public static byte[] Table() => Render(section =>
    {
        var table = Columns(section, (45, false), (ContentWidth - 245, false), (50, true), (70, true), (80, true));
        Header(table, "Nr.", "Artikel", "Menge", "Preis", "Summe");
        for (var n = 1; n <= LibraryScenarios.TableRows; n++)
        {
            var quantity = (n % 50) + 1;
            var price = 1.25m + (n % 97);
            Row(
                table,
                n.ToString(CultureInfo.InvariantCulture),
                string.Create(CultureInfo.InvariantCulture, $"Kabelbinder, Sorte {n % 37:00}"),
                quantity.ToString(CultureInfo.InvariantCulture),
                string.Create(CultureInfo.InvariantCulture, $"{price:0.00} €"),
                string.Create(CultureInfo.InvariantCulture, $"{price * quantity:0.00} €"));
        }

        PageFooter(section);
    });

    /// <summary>
    /// The catalogue: 50 pages, each a 2 × 2 table of images with a caption under each, the 20 images in turn. MigraDoc
    /// reads images from files, so the PNGs are written under the build output once.
    /// </summary>
    public static byte[] Catalogue() => Render(section =>
    {
        var paths = ImagePaths.Value;
        var width = (ContentWidth - 12) / 2;
        for (var p = 0; p < LibraryScenarios.CataloguePages; p++)
        {
            if (p > 0)
            {
                section.AddPageBreak();
            }

            var table = section.AddTable();
            table.AddColumn(Unit.FromPoint(width + 12));
            table.AddColumn(Unit.FromPoint(width));
            for (var line = 0; line < 2; line++)
            {
                var row = table.AddRow();
                row.BottomPadding = Unit.FromPoint(12);
                for (var column = 0; column < 2; column++)
                {
                    var k = (p * 4) + (line * 2) + column;
                    var image = row.Cells[column].AddImage(paths[k % paths.Count]);
                    image.Width = Unit.FromPoint(width);
                    image.LockAspectRatio = true;
                    row.Cells[column].AddParagraph(string.Create(CultureInfo.InvariantCulture, $"Artikel {k + 1:000}"));
                }
            }
        }

        PageFooter(section);
    });

    private static byte[] Render(Action<Section> compose)
    {
        var document = new Document();
        var normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = "Noto Sans";
        normal.Font.Size = 10;
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.TopMargin = Unit.FromMillimeter(20);
        section.PageSetup.BottomMargin = Unit.FromMillimeter(20);
        section.PageSetup.LeftMargin = Unit.FromMillimeter(20);
        section.PageSetup.RightMargin = Unit.FromMillimeter(20);
        compose(section);

        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream);
        return stream.ToArray();
    }

    private static Table Columns(Section section, params (double Width, bool Right)[] columns)
    {
        var table = section.AddTable();
        foreach (var (width, right) in columns)
        {
            table.AddColumn(Unit.FromPoint(width)).Format.Alignment = right ? ParagraphAlignment.Right : ParagraphAlignment.Left;
        }

        return table;
    }

    private static void Header(Table table, params string[] headings)
    {
        var row = table.AddRow();
        row.HeadingFormat = true;
        row.Format.Font.Bold = true;
        row.Borders.Bottom.Width = 1;
        for (var i = 0; i < headings.Length; i++)
        {
            row.Cells[i].AddParagraph(headings[i]);
        }
    }

    private static void Row(Table table, params string[] cells)
    {
        var row = table.AddRow();
        for (var i = 0; i < cells.Length; i++)
        {
            row.Cells[i].AddParagraph(cells[i]);
        }
    }

    private static void PageFooter(Section section)
    {
        var footer = section.Footers.Primary.AddParagraph();
        footer.Format.Alignment = ParagraphAlignment.Center;
        footer.AddText("Seite ");
        footer.AddPageField();
        footer.AddText(" von ");
        footer.AddNumPagesField();
    }

    // The JPEGs as committed, and the PNGs in generated-images under the build output: one folder for every process, so
    // runs don't pile them up, and a clean removes it. A PNG is written only when it is missing or differs.
    private static IReadOnlyList<string> WriteImages()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "generated-images");
        Directory.CreateDirectory(folder);
        var paths = new List<string>(20);
        for (var n = 1; n <= 10; n++)
        {
            paths.Add(ScenarioImages.JpegPath(n));
        }

        for (var n = 1; n <= 10; n++)
        {
            var path = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"catalogue-{n:00}.png"));
            var png = ScenarioImages.All[9 + n];
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(png))
            {
                File.WriteAllBytes(path, png);
            }

            paths.Add(path);
        }

        return paths;
    }
}
