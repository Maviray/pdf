namespace Maviray.Pdf.Benchmarks;

/// <summary>The report's German prose: paragraphs of five sentences, each starting one sentence later than the last.</summary>
public static class ScenarioText
{
    private static readonly string[] Sentences =
    [
        "Der Auftragnehmer erbringt die vereinbarten Leistungen sorgfältig und nach dem Stand der Technik.",
        "Änderungen des Leistungsumfangs bedürfen der Schriftform und werden gesondert vergütet, soweit sie über den ursprünglichen Auftrag hinausgehen.",
        "Die Rechnungsstellung erfolgt monatlich nach Leistungsfortschritt, und Zahlungen sind innerhalb von dreißig Tagen ohne Abzug fällig.",
        "Bei Zahlungsverzug werden Verzugszinsen in gesetzlicher Höhe berechnet, und weitere Lieferungen können bis zum Ausgleich zurückgehalten werden.",
        "Mängel sind unverzüglich schriftlich anzuzeigen, spätestens jedoch innerhalb von vierzehn Tagen nach ihrer Entdeckung.",
        "Die Haftung für leichte Fahrlässigkeit ist ausgeschlossen, soweit nicht Leben, Körper oder Gesundheit betroffen sind.",
        "Gerichtsstand ist der Sitz des Auftragnehmers, und es gilt ausschließlich das Recht der Bundesrepublik Deutschland.",
    ];

    /// <summary>Paragraph <paramref name="n"/>: five of the sentences, from sentence <paramref name="n"/>, in turn.</summary>
    public static string Paragraph(int n) =>
        string.Join(' ', Enumerable.Range(0, 5).Select(i => Sentences[(n + i) % Sentences.Length]));

    /// <summary>The words of <paramref name="text"/>, separated by spaces.</summary>
    public static int Words(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
}
