using System.Text;
using System.Text.RegularExpressions;

namespace Maviray.Pdf.Tests.Skill;

/// <summary>The plugin's page of the public API (plugin spec, SK-03), made from the packages' listings.</summary>
internal static class ApiPage
{
    /// <summary>The page's start, up to the first package.</summary>
    public const string Introduction =
        "# The public API\n\n"
        + "Every public type and member of the five packages. All of them are in the namespace `Maviray.Pdf`.\n\n"
        + "- `[, Unit unit]` marks a method that has an overload with a `Unit` after that length. Without it, lengths are in points.\n"
        + "- The extension methods of `IContainer` are shown as they are called, without their first parameter.\n"
        + "- A method that returns `IContainer` can be chained further. One that returns `void` ends the chain.\n"
        + "- For what a member does, its limits and its exceptions, search for its name in the XML documentation beside the\n"
        + "  assembly, such as `~/.nuget/packages/maviray.pdf/<version>/lib/net10.0/Maviray.Pdf.xml`.\n";

    private const string Container = "this IContainer container";

    private static readonly Regex Namespace = new(@"\b(?:Maviray\.Pdf|System(?:\.[A-Z]\w*)*)\.(?=[A-Z])");

    private static readonly Regex InterfaceName = new("^I[A-Z]");

    private static readonly Regex EqualityMember = new(@"\b(?:Equals|GetHashCode|ToString|op_\w+)\(");

    /// <summary>The five packages, in the page's order.</summary>
    public static IReadOnlyList<string> Packages { get; } =
        ["Maviray.Pdf", "Maviray.Pdf.Fonts.Default", "Maviray.Pdf.Fonts.System", "Maviray.Pdf.Hyphenation", "Maviray.Pdf.Images"];

    /// <summary>The whole page. A listing's lines are a type, and then its members, indented.</summary>
    public static string From(IReadOnlyList<(string Package, IReadOnlyList<string> Lines)> listings)
    {
        var page = new StringBuilder(Introduction);
        foreach (var (package, lines) in listings)
        {
            page.Append($"\n## Package `{package}`\n");
            for (var i = 0; i < lines.Count;)
            {
                var type = lines[i++];
                var members = new List<string>();
                while (i < lines.Count && lines[i].StartsWith(' '))
                {
                    members.Add(Short(lines[i++].Trim()));
                }

                Append(page, Short(type), members);
            }
        }

        return page.ToString();
    }

    private static void Append(StringBuilder page, string type, List<string> members)
    {
        // The interfaces and an enum's number type tell a reader nothing here. A base class does.
        var parts = type.Split(" : ");
        var bases = parts.Length > 1 && !type.StartsWith("enum", StringComparison.Ordinal)
            ? parts[1].Split(", ").Where(name => !InterfaceName.IsMatch(name)).ToList()
            : [];
        page.Append($"\n### `{parts[0]}{(bases.Count > 0 ? " : " + string.Join(", ", bases) : "")}`\n");
        if (type.StartsWith("enum", StringComparison.Ordinal))
        {
            page.Append($"\n{string.Join(", ", members.Select(member => $"`{member.Split(" = ")[0]}`"))}\n");
            return;
        }

        var name = parts[0].Split(' ')[^1];
        var shown = Folded(members.FindAll(member => !EqualityMember.IsMatch(member))).ConvertAll(member => AsCalled(member, name));
        if (shown.Count > 0)
        {
            page.Append($"\n```text\n{string.Join('\n', shown)}\n```\n");
        }
    }

    private static string Short(string line) => Namespace.Replace(line, "");

    // A method and its overload with a unit become one line, with the unit in brackets.
    private static List<string> Folded(List<string> members)
    {
        var folded = new List<string>(members);
        foreach (var member in members)
        {
            var parameters = Parameters(member);
            var unit = parameters.IndexOf("Unit unit");
            if (unit < 1)
            {
                continue;
            }

            parameters.RemoveAt(unit);
            var plain = members.Find(other => Without(other) == Without(With(member, parameters)));
            if (plain is null)
            {
                continue;
            }

            var marked = Parameters(plain);
            marked[unit - 1] += "[, Unit unit]";
            folded.Remove(member);
            folded[folded.IndexOf(plain)] = With(plain, marked);
        }

        return folded;

        static string Without(string member) => With(member, Parameters(member).ConvertAll(parameter => parameter.Split(" = ")[0]));
    }

    private static string AsCalled(string member, string type)
    {
        if (member.StartsWith(".ctor(", StringComparison.Ordinal))
        {
            return $"new {type}{member[".ctor".Length..]}";
        }

        var parameters = Parameters(member);
        return parameters is [Container, ..] ? With(member, parameters[1..])["static ".Length..] : member;
    }

    private static string With(string member, List<string> parameters) =>
        member.IndexOf('(', StringComparison.Ordinal) is var open and >= 0 ? $"{member[..open]}({string.Join(", ", parameters)})" : member;

    // The parameters of a method, split at the commas outside its generic types. A property has none.
    private static List<string> Parameters(string member)
    {
        var open = member.IndexOf('(', StringComparison.Ordinal);
        if (open < 0 || member.EndsWith("()", StringComparison.Ordinal))
        {
            return [];
        }

        var parameters = new List<string>();
        var depth = 0;
        var start = open + 1;
        for (var i = start; i < member.Length - 1; i++)
        {
            depth += member[i] switch { '<' => 1, '>' => -1, _ => 0 };
            if (member[i] == ',' && depth == 0)
            {
                parameters.Add(member[start..i]);
                start = i + 2;
            }
        }

        parameters.Add(member[start..^1]);
        return parameters;
    }
}
