using System.Text.RegularExpressions;
using Maviray.Pdf.Tests.Fluent;

namespace Maviray.Pdf.Tests.Skill;

// The names in the pages' prose are the library's (plugin spec, SK-06). A name is a word in code style that starts with a
// capital, follows a dot or is followed by a parenthesis. The listings of the public API hold it, or it is one of Others.
public sealed class SkillNamesTests
{
    private const string AspNet = "from ASP.NET Core";

    private const string DotNet = "from .NET";

    private const string NuGet = "an error of a NuGet restore";

    // Only in the left column of its table.
    private const string QuestPdf = "from QuestPDF";

    private const string ReadersOwn = "a method that the reader writes";

    private const string QuestPdfTable = "| QuestPDF |";

    private static readonly Dictionary<string, string> Others = new(StringComparer.Ordinal)
    {
        ["AppContext"] = DotNet,
        ["ArgumentException"] = DotNet,
        ["AutoItem"] = QuestPdf,
        ["BaseDirectory"] = DotNet,
        ["BeginPageNumberOfSection"] = QuestPdf,
        ["Blue"] = QuestPdf,
        ["Body"] = AspNet,
        ["BorderColor"] = QuestPdf,
        ["CellStyle"] = ReadersOwn,
        ["Colors"] = QuestPdf,
        ["ColumnSpan"] = QuestPdf,
        ["Combine"] = DotNet,
        ["ConstantColumn"] = QuestPdf,
        ["ConstantItem"] = QuestPdf,
        ["CurrentPageNumber"] = QuestPdf,
        ["DocumentOperation"] = QuestPdf,
        ["Element"] = QuestPdf,
        ["EnsureSpace"] = QuestPdf,
        ["Exception"] = DotNet,
        ["File"] = AspNet,
        ["FitArea"] = QuestPdf,
        ["GenerateImages"] = QuestPdf,
        ["GeneratePdf"] = QuestPdf,
        ["Globalization"] = DotNet,
        ["IDynamicComponent"] = QuestPdf,
        ["Inlined"] = QuestPdf,
        ["License"] = QuestPdf,
        ["LineHorizontal"] = QuestPdf,
        ["LineVertical"] = QuestPdf,
        ["Medium"] = QuestPdf,
        ["MultiColumn"] = QuestPdf,
        ["NU1100"] = NuGet,
        ["NU1101"] = NuGet,
        ["NU1301"] = NuGet,
        ["PageSizes"] = QuestPdf,
        ["PrimaryLayer"] = QuestPdf,
        ["RelativeColumn"] = QuestPdf,
        ["RelativeItem"] = QuestPdf,
        ["Response"] = AspNet,
        ["Results"] = AspNet,
        ["ScaleToFit"] = QuestPdf,
        ["SectionLink"] = QuestPdf,
        ["ShowEntire"] = QuestPdf,
        ["ShowOnce"] = QuestPdf,
        ["SkipOnce"] = QuestPdf,
        ["Svg"] = QuestPdf,
        ["TotalPages"] = QuestPdf,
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
            .Concat(Others.Where(other => other.Value != QuestPdf).Select(other => other.Key))
            .ToHashSet(StringComparer.Ordinal);
        var problems = new List<string>();
        foreach (var path in SkillPages.Paths)
        {
            var inTable = false;
            foreach (var (line, text) in SkillPages.Prose(path))
            {
                inTable = text.StartsWith(QuestPdfTable, StringComparison.Ordinal) || (inTable && text.StartsWith('|'));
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
                members = new HashSet<string>(StringComparer.Ordinal);
                types.Add(line.Split(" : ")[0].Split('.')[^1], members);
            }
        }

        return types;
    }
}
