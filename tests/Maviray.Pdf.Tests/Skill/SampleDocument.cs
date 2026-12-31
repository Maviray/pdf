using System.Runtime.CompilerServices;
using Maviray.Pdf.Tests.Validation;

namespace Maviray.Pdf.Tests.Skill;

/// <summary>Saves the documents of the skill's samples, each checked by qpdf, and reads their text.</summary>
internal static class SampleDocument
{
    /// <summary>A text of a few sentences, for a sample to break into lines.</summary>
    public const string Terms =
        "The contractor performs the agreed services with due care. Changes to their scope must be agreed in writing, and are "
        + "invoiced separately. Invoices are due within thirty days of receipt, without deduction. ";

    /// <summary>The path of the saved document.</summary>
    public static string Save(
        Action<DocumentBuilder> compose, [CallerFilePath] string file = "", [CallerMemberName] string name = "")
    {
        FontRegistry.Default.RegisterNotoSans();
        var path = GeneratedFiles.Save(Document.Create(compose).ToBytes(), file, name);
        Qpdf.Check(path);
        return path;
    }

    /// <summary>The path of the saved document, of A5 pages with margins of 40 points and this content.</summary>
    public static string SaveContent(
        Action<IContainer> compose, [CallerFilePath] string file = "", [CallerMemberName] string name = "") =>
        Save(
            document => document.Page(page =>
            {
                page.Size(PageSize.A5);
                page.Margin(40);
                page.DefaultTextStyle(style => style.FontSize(10));
                compose(page.Content());
            }),
            file,
            name);

    /// <summary>The text of each page, with one space between words.</summary>
    public static IReadOnlyList<string> Pages(string path) =>
    [
        .. Poppler.ExtractText(path, physicalLayout: true)
            .Split('\f')
            .Select(page => string.Join(' ', page.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))),
    ];

    /// <summary>The left edge of the first <paramref name="word"/> of a page.</summary>
    public static double LeftOf(string path, string word, int page = 1) =>
        Poppler.Words(path, page).First(found => found.Text == word).XMin;
}
