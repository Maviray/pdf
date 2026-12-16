using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Reads a PDF's links, named destinations and catalog back through qpdf's JSON (spec LK-04), so tests check what the
/// file holds, not what the writer meant to write. Fails unless qpdf reads the file without errors or warnings.
/// </summary>
internal static class PdfNavigation
{
    private static readonly Regex Reference = new(@"^(\d+) (\d+) R$", RegexOptions.CultureInvariant);

    /// <summary>The catalog's named destinations, in the order of the <c>/Dests</c> tree's keys, or none.</summary>
    public static IReadOnlyList<PdfNamedDestination> Destinations(string path)
    {
        using var json = Read(path);
        var objects = json.RootElement.GetProperty("qpdf")[1];
        var catalog = CatalogOf(objects);
        if (!catalog.TryGetProperty("/Names", out var names)
            || !Resolve(objects, names).TryGetProperty("/Dests", out var dests))
        {
            return [];
        }

        var pages = Pages(objects, catalog);
        var array = Resolve(objects, Resolve(objects, dests).GetProperty("/Names"));
        var destinations = new List<PdfNamedDestination>();
        for (var i = 0; i + 1 < array.GetArrayLength(); i += 2)
        {
            var destination = Resolve(objects, array[i + 1]);
            destinations.Add(new PdfNamedDestination(
                Text(array[i]),
                pages.IndexOf(destination[0].GetString()!) + 1,
                destination[3].GetDouble()));
        }

        return destinations;
    }

    /// <summary>Every link annotation, page by page, in the order of each page's <c>/Annots</c>.</summary>
    public static IReadOnlyList<PdfLinkAnnotation> Links(string path)
    {
        using var json = Read(path);
        var objects = json.RootElement.GetProperty("qpdf")[1];
        var pages = Pages(objects, CatalogOf(objects));
        var links = new List<PdfLinkAnnotation>();
        for (var p = 0; p < pages.Count; p++)
        {
            var page = Object(objects, pages[p]);
            if (!page.TryGetProperty("/Annots", out var annotations))
            {
                continue;
            }

            foreach (var reference in Resolve(objects, annotations).EnumerateArray())
            {
                var annotation = Resolve(objects, reference);
                if (annotation.GetProperty("/Subtype").GetString() != "/Link")
                {
                    continue;
                }

                var rect = annotation.GetProperty("/Rect");
                string? uri = null;
                if (annotation.TryGetProperty("/A", out var action))
                {
                    uri = Text(Resolve(objects, action).GetProperty("/URI"));
                }

                string? dest = null;
                int? destPage = null;
                double? destTop = null;
                if (annotation.TryGetProperty("/Dest", out var value) && Resolve(objects, value) is var destination)
                {
                    if (destination.ValueKind == JsonValueKind.Array)
                    {
                        destPage = pages.IndexOf(destination[0].GetString()!) + 1;
                        destTop = destination[3].GetDouble();
                    }
                    else
                    {
                        dest = Text(destination);
                    }
                }

                links.Add(new PdfLinkAnnotation(
                    p + 1, rect[0].GetDouble(), rect[1].GetDouble(), rect[2].GetDouble(), rect[3].GetDouble(), uri, dest, annotation.Clone(), destPage, destTop));
            }
        }

        return links;
    }

    /// <summary>The outline's items, depth first: each item, then its children (spec BK-02). None without <c>/Outlines</c>.</summary>
    public static IReadOnlyList<PdfOutlineItem> Outline(string path)
    {
        using var json = Read(path);
        var objects = json.RootElement.GetProperty("qpdf")[1];
        var catalog = CatalogOf(objects);
        var items = new List<PdfOutlineItem>();
        if (catalog.TryGetProperty("/Outlines", out var outlines) && Resolve(objects, outlines).TryGetProperty("/First", out var first))
        {
            AddItems(objects, Pages(objects, catalog), first, 0, items);
        }

        return items;
    }

    /// <summary>
    /// The outline's links (spec BK-02): the outline dictionary first, then every item depth first, as
    /// <see cref="Outline"/> walks them. None without <c>/Outlines</c>.
    /// </summary>
    public static IReadOnlyList<PdfOutlineLinks> OutlineLinks(string path)
    {
        using var json = Read(path);
        var objects = json.RootElement.GetProperty("qpdf")[1];
        var links = new List<PdfOutlineLinks>();
        if (CatalogOf(objects).TryGetProperty("/Outlines", out var outlines))
        {
            var root = outlines.GetString()!;
            links.Add(LinksOf(objects, root, root));
            if (Resolve(objects, outlines).TryGetProperty("/First", out var first))
            {
                AddLinks(objects, root, first, links);
            }
        }

        return links;
    }

    /// <summary>The outline's <c>/Count</c>, or null without <c>/Outlines</c>.</summary>
    public static int? OutlineCount(string path)
    {
        using var json = Read(path);
        var objects = json.RootElement.GetProperty("qpdf")[1];
        return CatalogOf(objects).TryGetProperty("/Outlines", out var outlines)
            ? Resolve(objects, outlines).GetProperty("/Count").GetInt32()
            : null;
    }

    /// <summary>The catalog's dictionary.</summary>
    public static JsonElement Catalog(string path)
    {
        using var json = Read(path);
        return CatalogOf(json.RootElement.GetProperty("qpdf")[1]).Clone();
    }

    private static JsonDocument Read(string path)
    {
        var result = ExternalTool.Run("qpdf", "--json=2", "--json-key=qpdf", "--json-stream-data=none", path);
        if (result.ExitCode != 0)
        {
            Assert.Fail($"qpdf --json exited with {result.ExitCode} for {path}:\n{result.StandardError}");
        }

        return JsonDocument.Parse(result.StandardOutput);
    }

    // An item and its siblings after it, each followed by its children.
    private static void AddItems(JsonElement objects, List<string> pages, JsonElement reference, int depth, List<PdfOutlineItem> items)
    {
        var next = reference;
        while (true)
        {
            var item = Resolve(objects, next);
            var destination = Resolve(objects, item.GetProperty("/Dest"));
            var count = item.TryGetProperty("/Count", out var value) ? value.GetInt32() : 0;
            items.Add(destination.ValueKind == JsonValueKind.Array
                ? new PdfOutlineItem(Text(item.GetProperty("/Title")), depth, pages.IndexOf(destination[0].GetString()!) + 1, destination[3].GetDouble(), null, count)
                : new PdfOutlineItem(Text(item.GetProperty("/Title")), depth, 0, 0, Text(destination), count));
            if (item.TryGetProperty("/First", out var child))
            {
                AddItems(objects, pages, child, depth + 1, items);
            }

            if (!item.TryGetProperty("/Next", out next))
            {
                return;
            }
        }
    }

    // An item's links and its siblings' after it, each followed by its children's.
    private static void AddLinks(JsonElement objects, string root, JsonElement reference, List<PdfOutlineLinks> links)
    {
        var next = reference;
        while (true)
        {
            links.Add(LinksOf(objects, root, next.GetString()!));
            var item = Resolve(objects, next);
            if (item.TryGetProperty("/First", out var child))
            {
                AddLinks(objects, root, child, links);
            }

            if (!item.TryGetProperty("/Next", out next))
            {
                return;
            }
        }
    }

    // One entry's links, each reference named by the title of the item it points at, or Outlines for the root.
    private static PdfOutlineLinks LinksOf(JsonElement objects, string root, string reference)
    {
        var entry = Object(objects, reference);
        string? Named(string key) => entry.TryGetProperty(key, out var value)
            ? value.GetString() == root ? "Outlines" : Text(Object(objects, value.GetString()!).GetProperty("/Title"))
            : null;
        return new PdfOutlineLinks(
            reference == root ? "Outlines" : Text(entry.GetProperty("/Title")),
            Named("/Parent"),
            Named("/Prev"),
            Named("/Next"),
            Named("/First"),
            Named("/Last"),
            entry.TryGetProperty("/Count", out var count) ? count.GetInt32() : null);
    }

    private static JsonElement CatalogOf(JsonElement objects) =>
        Resolve(objects, objects.GetProperty("trailer").GetProperty("value").GetProperty("/Root"));

    // The page tree's kids, which the library's writer keeps flat, as references such as "8 0 R".
    private static List<string> Pages(JsonElement objects, JsonElement catalog) =>
        [.. Resolve(objects, Resolve(objects, catalog.GetProperty("/Pages")).GetProperty("/Kids")).EnumerateArray().Select(kid => kid.GetString()!)];

    // A value, or the value of the object a reference such as "8 0 R" points at.
    private static JsonElement Resolve(JsonElement objects, JsonElement value) =>
        value.ValueKind == JsonValueKind.String && Reference.IsMatch(value.GetString()!)
            ? Object(objects, value.GetString()!)
            : value;

    private static JsonElement Object(JsonElement objects, string reference) => objects.GetProperty($"obj:{reference}").GetProperty("value");

    // qpdf writes a string as "u:" and its text, or as "b:" and its bytes in hex.
    private static string Text(JsonElement value)
    {
        var text = value.GetString()!;
        return text.StartsWith("u:", StringComparison.Ordinal)
            ? text[2..]
            : Encoding.Latin1.GetString(Convert.FromHexString(text[2..]));
    }
}
