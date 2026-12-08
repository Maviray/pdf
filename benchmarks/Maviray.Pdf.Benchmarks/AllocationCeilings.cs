using System.Text.Json;

namespace Maviray.Pdf.Benchmarks;

/// <summary>
/// Reads <c>benchmarks/allocation-ceilings.json</c>: each scenario's name, in lower case, and the most bytes one run of it
/// may allocate (BM-04; P3.1 plan, ruling 9).
/// </summary>
public static class AllocationCeilings
{
    /// <summary>The ceilings in the file at <paramref name="path"/>.</summary>
    /// <exception cref="InvalidDataException">The file isn't a JSON object whose values are whole numbers.</exception>
    public static IReadOnlyDictionary<string, long> Read(string path)
    {
        Dictionary<string, JsonElement>? values;
        try
        {
            values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(File.ReadAllText(path));
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"{path} isn't a JSON object of each scenario's ceiling: {error.Message}", error);
        }

        if (values is null)
        {
            throw new InvalidDataException($"{path} isn't a JSON object of each scenario's ceiling.");
        }

        var ceilings = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var (name, value) in values)
        {
            if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var ceiling))
            {
                throw new InvalidDataException($"{path} gives {name} the ceiling {value}, which isn't a whole number of bytes.");
            }

            ceilings[name] = ceiling;
        }

        return ceilings;
    }
}
