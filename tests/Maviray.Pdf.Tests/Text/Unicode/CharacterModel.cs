namespace Maviray.Pdf.Tests.Text.Unicode;

/// <summary>
/// The character properties that T-07's glyph rules test: general category Cc and Zs, from <c>UnicodeData.txt</c>,
/// and <c>Default_Ignorable_Code_Point</c>, from <c>DerivedCoreProperties.txt</c>. Also the simple lowercase mappings
/// of <c>UnicodeData.txt</c>, by which hyphenation lowercases a word (HY-01). The generator writes the character and
/// lowercase tables from this model, and the tests check the tables against it.
/// </summary>
internal sealed class CharacterModel
{
    private static readonly Lazy<CharacterModel> Shared = new(() => new CharacterModel());

    private readonly bool[] defaultIgnorable = new bool[NormalizationModel.CodePointCount];
    private readonly Dictionary<int, int> lowercases = [];

    private CharacterModel()
    {
        foreach (var (_, fields) in UcdFiles.ReadRecords("DerivedCoreProperties.txt"))
        {
            if (fields[1] == "Default_Ignorable_Code_Point")
            {
                var (first, last) = UcdFiles.Range(fields[0]);
                defaultIgnorable.AsSpan(first, last - first + 1).Fill(true);
            }
        }

        // Field 13 is the simple lowercase mapping, empty where a code point lowercases to itself.
        foreach (var (_, fields) in UcdFiles.ReadRecords("UnicodeData.txt"))
        {
            if (fields[13].Length > 0)
            {
                lowercases.Add(UcdFiles.Range(fields[0]).First, UcdFiles.Range(fields[13]).First);
            }
        }

        LowercasedCodePoints = [.. lowercases.Keys.Order()];
    }

    public static IReadOnlyList<string> SourceFiles { get; } = ["UnicodeData.txt", "DerivedCoreProperties.txt"];

    /// <summary>The model, built once and shared: it is never changed after construction.</summary>
    public static CharacterModel Load() => Shared.Value;

    /// <summary>General category Cc. The general categories come from the line-break model, which reads them.</summary>
    public bool IsControl(int codePoint) => LineBreakModel.Load().GeneralCategory(codePoint) == "Cc";

    /// <summary>General category Zs.</summary>
    public bool IsSpaceSeparator(int codePoint) => LineBreakModel.Load().GeneralCategory(codePoint) == "Zs";

    public bool IsDefaultIgnorable(int codePoint) => defaultIgnorable[codePoint];

    /// <summary>The code points whose simple lowercase mapping is another code point, in ascending order.</summary>
    public IReadOnlyList<int> LowercasedCodePoints { get; }

    /// <summary>The simple lowercase mapping of a code point: itself where UnicodeData.txt gives none.</summary>
    public int SimpleLowercase(int codePoint) => lowercases.GetValueOrDefault(codePoint, codePoint);
}
