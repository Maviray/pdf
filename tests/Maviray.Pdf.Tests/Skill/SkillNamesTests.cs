using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Fluent;

namespace Maviray.Pdf.Tests.Skill;

// The names in the pages' prose are the library's (plugin spec, SK-06). A name is a word in code style that starts with a
// capital, follows a dot or is followed by a parenthesis. The listings of the public API hold it, or it is one of Others.
public sealed class SkillNamesTests
{
    private const string ASP_NET = "from ASP.NET Core";

    private const string DOT_NET = "from .NET";

    private const string NU_GET = "an error of a NuGet restore";

    // Only in the left column of its table.
    private const string OTHER_LIBRARY = "from another PDF library";

    private const string OTHER_LIBRARY_TABLE = "| Another library |";

    private const string READERS_OWN = "a method that the reader writes";

    private static readonly Dictionary<string, string> Others = new(StringComparer.Ordinal)
    {
        ["AppContext"] = DOT_NET,
        ["ArgumentException"] = DOT_NET,
        ["AutoItem"] = OTHER_LIBRARY,
        ["BaseDirectory"] = DOT_NET,
        ["BeginPageNumberOfSection"] = OTHER_LIBRARY,
        ["Blue"] = OTHER_LIBRARY,
        ["Body"] = ASP_NET,
        ["BorderColor"] = OTHER_LIBRARY,
        ["CellStyle"] = READERS_OWN,
        ["Colors"] = OTHER_LIBRARY,
        ["ColumnSpan"] = OTHER_LIBRARY,
        ["Combine"] = DOT_NET,
        ["ConstantColumn"] = OTHER_LIBRARY,
        ["ConstantItem"] = OTHER_LIBRARY,
        ["CurrentPageNumber"] = OTHER_LIBRARY,
        ["DocumentOperation"] = OTHER_LIBRARY,
        ["Element"] = OTHER_LIBRARY,
        ["EnsureSpace"] = OTHER_LIBRARY,
        ["Exception"] = DOT_NET,
        ["File"] = ASP_NET,
        ["FitArea"] = OTHER_LIBRARY,
        ["GenerateImages"] = OTHER_LIBRARY,
        ["GeneratePdf"] = OTHER_LIBRARY,
        ["Globalization"] = DOT_NET,
        ["IDynamicComponent"] = OTHER_LIBRARY,
        ["Inlined"] = OTHER_LIBRARY,
        ["License"] = OTHER_LIBRARY,
        ["LineHorizontal"] = OTHER_LIBRARY,
        ["LineVertical"] = OTHER_LIBRARY,
        ["Medium"] = OTHER_LIBRARY,
        ["MultiColumn"] = OTHER_LIBRARY,
        ["NU1100"] = NU_GET,
        ["NU1101"] = NU_GET,
        ["NU1301"] = NU_GET,
        ["PageSizes"] = OTHER_LIBRARY,
        ["PrimaryLayer"] = OTHER_LIBRARY,
        ["RelativeColumn"] = OTHER_LIBRARY,
        ["RelativeItem"] = OTHER_LIBRARY,
        ["Response"] = ASP_NET,
        ["Results"] = ASP_NET,
        ["ScaleToFit"] = OTHER_LIBRARY,
        ["SectionLink"] = OTHER_LIBRARY,
        ["ShowEntire"] = OTHER_LIBRARY,
        ["ShowOnce"] = OTHER_LIBRARY,
        ["SkipOnce"] = OTHER_LIBRARY,
        ["Svg"] = OTHER_LIBRARY,
        ["TotalPages"] = OTHER_LIBRARY,
    };

    private static readonly Regex Code = new("`(?<code>[^`]+)`");

    private static readonly Regex Quoted = new("\"[^\"]*\"");

    private static readonly Regex FileName =
        new(@"^[\w./<>~*-]*\.(?:config|cs|csproj|dockerignore|json|md|otc|otf|pdf|props|tex|ttc|ttf|txt|xml|yml)$");

    private static readonly Regex Name = new(@"(?:\b(?<type>[A-Z]\w*)\.)?(?<![\w-])(?<name>[A-Za-z]\w*)(?<call>\()?");

    private static readonly Regex Member = new(@"(?<name>\w+)(?:\(| \{| = )");

    [Fact]
    public void EveryNameInThePagesExists()
    {
        var types = Types();
        var known = types.Keys
            .Concat(types.Values.SelectMany(members => members))
            .Concat(ApiPage.Packages.SelectMany(package => package.Split('.')))
            .Concat(Others.Where(other => other.Value != OTHER_LIBRARY).Select(other => other.Key))
            .ToHashSet(StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var path in SkillPages.Paths)
        {
            var inTable = false;
            foreach (var (line, text) in SkillPages.Prose(path))
            {
                inTable = text.StartsWith(OTHER_LIBRARY_TABLE, StringComparison.Ordinal) || (inTable && text.StartsWith('|'));
                var column = inTable ? text.IndexOf(" | ", StringComparison.Ordinal) : 0;
                problems.AddRange(Names(text[..column])
                    .Where(name => !known.Contains(name.Member) && !Others.ContainsKey(name.Member))
                    .Concat(Names(text[column..]).Where(name => !known.Contains(name.Member) || IsMissing(types, name)))
                    .Select(name => $"{path}, line {line}: {(name.Type.Length > 0 ? name.Type + "." : "")}{name.Member}"));
            }
        }

        Assert.True(problems.Count == 0, "These names aren't in the public API:\n" + string.Join('\n', problems));
    }

    [Fact]
    public void EveryOtherNameIsUsed()
    {
        var used = SkillPages.Paths
            .SelectMany(path => SkillPages.Prose(path).SelectMany(line => Names(line.Text)))
            .Select(name => name.Member)
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(Others.Keys, name => Assert.Contains(name, used));
    }

    // A type of the library before the dot has the member itself, so Color.Red isn't excused by another type's Red.
    private static bool IsMissing(Dictionary<string, HashSet<string>> types, (string Type, string Member) name) =>
        types.TryGetValue(name.Type, out var members) && !members.Contains(name.Member);

    private static IEnumerable<(string Type, string Member)> Names(string line)
    {
        foreach (var code in Code.Matches(line).Select(match => Quoted.Replace(match.Groups["code"].Value, "")))
        {
            if (FileName.IsMatch(code))
            {
                continue;
            }

            foreach (Match match in Name.Matches(code))
            {
                var type = match.Groups["type"].Value;
                if (type.Length > 0)
                {
                    yield return ("", type);
                }

                var name = match.Groups["name"];
                if (char.IsAsciiLetterUpper(name.Value[0]) || match.Groups["call"].Success || (name.Index > 0 && code[name.Index - 1] == '.'))
                {
                    yield return (type, name.Value);
                }
            }
        }
    }

    // The public types, each with the names of its members. A listing's lines are a type, and then its members, indented.
    private static Dictionary<string, HashSet<string>> Types()
    {
        var types = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        HashSet<string> members = [];
        foreach (var line in ApiPage.Packages.SelectMany(PublicApiTests.ListingOf))
        {
            if (line.StartsWith(' '))
            {
                members.Add(Member.Match(line).Groups["name"].Value);
            }
            else
            {
                members = new(StringComparer.Ordinal);
                types.Add(line.Split(" : ")[0].Split('.')[^1], members);
            }
        }

        return types;
    }
}
