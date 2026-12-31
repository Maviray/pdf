using Maviray.Pdf.Tests.Fluent;
using Maviray.Pdf.Tests.Text;

namespace Maviray.Pdf.Tests.Skill;

// The plugin's page of the public API (plugin spec, SK-03) is made from the listings that PublicApiTests compares with the
// assemblies. The variable that rewrites the listings rewrites the page.
public sealed class ApiPageTests
{
    private const string Page = "plugins/maviray-pdf/skills/maviray-pdf/references/api.md";

    [Fact]
    public void AMethodAndItsUnitOverloadShareALine() => AssertMembers(
        [
            "sealed class Maviray.Pdf.Builder",
            "  Maviray.Pdf.Builder Border(double width, Maviray.Pdf.Color color, bool stretch = true)",
            "  Maviray.Pdf.Builder Border(double width, Maviray.Pdf.Unit unit, Maviray.Pdf.Color color, bool stretch = true)",
            "  Maviray.Pdf.Builder Columns(int count, double gap = 0)",
            "  Maviray.Pdf.Builder Columns(int count, double gap, Maviray.Pdf.Unit unit)",
            "  Maviray.Pdf.Builder Only(double width, Maviray.Pdf.Unit unit)",
            "  Maviray.Pdf.Builder Size(double width, double height, Maviray.Pdf.Unit unit = Maviray.Pdf.Unit.Point)",
        ],
        "sealed class Builder",
        [
            "Builder Border(double width[, Unit unit], Color color, bool stretch = true)",
            "Builder Columns(int count, double gap = 0[, Unit unit])",
            "Builder Only(double width, Unit unit)",
            "Builder Size(double width, double height, Unit unit = Unit.Point)",
        ]);

    [Fact]
    public void AnExtensionMethodLosesItsContainer() => AssertMembers(
        [
            "static class Maviray.Pdf.Extensions",
            "  static Maviray.Pdf.FontRegistry Fill(this Maviray.Pdf.FontRegistry registry)",
            "  static Maviray.Pdf.IContainer AlignLeft(this Maviray.Pdf.IContainer container)",
            "  static int Count(string path)",
            "  static void Image(this Maviray.Pdf.IContainer container, string path, Maviray.Pdf.ImageFit fit = Maviray.Pdf.ImageFit.Width)",
        ],
        "static class Extensions",
        [
            "static FontRegistry Fill(this FontRegistry registry)",
            "IContainer AlignLeft()",
            "static int Count(string path)",
            "void Image(string path, ImageFit fit = ImageFit.Width)",
        ]);

    [Fact]
    public void AnEnumIsOneLine() => Assert.Equal(
        Around("### `enum Unit`\n\n`Inch`, `Point`\n"),
        ApiPage.From([("Maviray.Pdf", ["enum Maviray.Pdf.Unit : int", "  Inch = 3", "  Point = 0"])]));

    [Fact]
    public void EqualityMembersAreLeftOut() => AssertMembers(
        [
            "readonly struct Maviray.Pdf.Color : System.IEquatable<Maviray.Pdf.Color>",
            "  bool Equals(Maviray.Pdf.Color other)",
            "  byte R { get; }",
            "  override bool Equals(object? obj)",
            "  override int GetHashCode()",
            "  override string ToString()",
            "  static bool op_Equality(Maviray.Pdf.Color left, Maviray.Pdf.Color right)",
        ],
        "readonly struct Color",
        ["byte R { get; }"]);

    [Fact]
    public void NamespacesAreLeftOut() => AssertMembers(
        [
            "sealed class Maviray.Pdf.Catalog : System.Exception, System.Runtime.Serialization.ISerializable",
            "  .ctor()",
            "  .ctor(string message, System.Exception? innerException)",
            "  Maviray.Pdf.Catalog Level(System.Func<Maviray.Pdf.TextStyle, Maviray.Pdf.TextStyle> style)",
            "  static Maviray.Pdf.Catalog Scan(System.Collections.Generic.IEnumerable<string> folders)",
        ],
        "sealed class Catalog : Exception",
        [
            "new Catalog()",
            "new Catalog(string message, Exception? innerException)",
            "Catalog Level(Func<TextStyle, TextStyle> style)",
            "static Catalog Scan(IEnumerable<string> folders)",
        ]);

    [Fact]
    public void ATypeWithoutMembersIsAHeading() => Assert.Equal(
        Around("### `interface IContainer`\n"),
        ApiPage.From([("Maviray.Pdf", ["interface Maviray.Pdf.IContainer"])]));

    [Fact]
    public void TheApiPageMatchesTheListings()
    {
        var expected = ApiPage.From([.. ApiPage.Packages.Select(package => (package, PublicApiTests.ListingOf(package)))]);
        var path = RepositoryFiles.PathOf(Page);
        if (Environment.GetEnvironmentVariable(PublicApiTests.WriteVariable) == "true")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, expected);
        }

        Assert.True(File.Exists(path), $"{Page} is missing. Run the tests with {PublicApiTests.WriteVariable}=true to write it.");
        var want = expected.Split('\n');
        var shown = File.ReadAllText(path).ReplaceLineEndings("\n").Split('\n');
        for (var i = 0; i < Math.Max(want.Length, shown.Length); i++)
        {
            var api = i < want.Length ? want[i] : "(the API ends)";
            var page = i < shown.Length ? shown[i] : "(the page ends)";
            Assert.True(
                string.Equals(api, page, StringComparison.Ordinal),
                $"{Page}, line {i + 1}:\n  the page: {page}\n  the API:  {api}\nRun the tests with {PublicApiTests.WriteVariable}=true, and update the pages that describe what changed.");
        }
    }

    private static void AssertMembers(IReadOnlyList<string> listing, string heading, IReadOnlyList<string> members) => Assert.Equal(
        Around($"### `{heading}`\n\n```text\n{string.Join('\n', members)}\n```\n"),
        ApiPage.From([("Maviray.Pdf", listing)]));

    private static string Around(string types) => $"{ApiPage.Introduction}\n## Package `Maviray.Pdf`\n\n{types}";
}
