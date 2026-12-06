using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Tests.Fonts.Layout;

/// <summary>
/// Builds a GSUB or GPOS table: its scripts with their default and language systems, its features and its lookups, laid
/// out as the header, the lookup list, the feature list and then the script list, so long lists still fit 16-bit
/// offsets. Version 1.1 writes a feature variations offset that points nowhere, which a reader must not follow.
/// </summary>
internal sealed class TestLayoutTable
{
    private readonly List<(string Tag, ushort[] Lookups)> _features = [];
    private readonly SortedDictionary<string, List<ushort>> _defaultSystems = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ushort> _requiredFeatures = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, SortedDictionary<string, List<ushort>>> _languageSystems = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _scriptRepeats = new(StringComparer.Ordinal);
    // Each entry is some lookup tables' bytes, and where in them each lookup the list names starts.
    private readonly List<(byte[] Bytes, int[] Starts)> _lookups = [];
    private ushort _major = 1;
    private ushort _minor;

    /// <summary>A feature that the default language system of each of <paramref name="scripts"/> names.</summary>
    public TestLayoutTable Feature(string tag, ushort[] lookups, params string[] scripts)
    {
        var index = Add(tag, lookups);
        foreach (var script in scripts)
        {
            DefaultSystem(script).Add(index);
        }

        return this;
    }

    /// <summary>A feature that only <paramref name="language"/>'s system of <paramref name="script"/> names.</summary>
    public TestLayoutTable LanguageFeature(string script, string language, string tag, ushort[] lookups)
    {
        var index = Add(tag, lookups);
        DefaultSystem(script);
        if (!_languageSystems.TryGetValue(script, out var languages))
        {
            _languageSystems[script] = languages = new SortedDictionary<string, List<ushort>>(StringComparer.Ordinal);
        }

        if (!languages.TryGetValue(language, out var features))
        {
            languages[language] = features = [];
        }

        features.Add(index);
        return this;
    }

    /// <summary>A feature that the default language system of <paramref name="script"/> requires.</summary>
    public TestLayoutTable RequiredFeature(string script, string tag, ushort[] lookups)
    {
        _requiredFeatures[script] = Add(tag, lookups);
        DefaultSystem(script);
        return this;
    }

    /// <summary>Adds <paramref name="featureIndex"/>, as it is, to the default language system of <paramref name="script"/>.</summary>
    public TestLayoutTable FeatureIndex(string script, ushort featureIndex)
    {
        DefaultSystem(script).Add(featureIndex);
        return this;
    }

    /// <summary>Lists <paramref name="script"/>'s record <paramref name="times"/> more times, each pointing to its one Script table.</summary>
    public TestLayoutTable RepeatScript(string script, int times)
    {
        DefaultSystem(script);
        _scriptRepeats[script] = times;
        return this;
    }

    public TestLayoutTable Lookup(ushort type, ushort flags, params byte[][] subtables) => AddLookup(type, flags, null, subtables);

    /// <summary>A lookup whose subtables lie in <paramref name="body"/>, at the offsets given from its start.</summary>
    public TestLayoutTable RawLookup(ushort type, ushort flags, byte[] body, params int[] subtableOffsets)
    {
        var headerLength = 6 + (2 * subtableOffsets.Length);
        _lookups.Add(([.. TestLayoutBytes.Words([type, flags, (ushort)subtableOffsets.Length, .. subtableOffsets.Select(o => Offset16(headerLength + o))]), .. body], [0]));
        return this;
    }

    /// <summary><paramref name="count"/> lookups, each with one subtable offset, all pointing to one copy of <paramref name="subtable"/>.</summary>
    public TestLayoutTable LookupsSharingOneSubtable(int count, ushort type, ushort flags, byte[] subtable)
    {
        var tables = Enumerable.Range(0, count).SelectMany(i => TestLayoutBytes.Words(type, flags, 1, Offset16(8 * (count - i))));
        _lookups.Add(([.. tables, .. subtable], [.. Enumerable.Range(0, count).Select(i => 8 * i)]));
        return this;
    }

    public TestLayoutTable Lookup(ushort type, ushort flags, ushort markFilteringSet, params byte[][] subtables) =>
        AddLookup(type, flags, markFilteringSet, subtables);

    /// <summary>A lookup whose <paramref name="times"/> subtable offsets all point to one copy of <paramref name="subtable"/>.</summary>
    public TestLayoutTable LookupRepeating(ushort type, ushort flags, byte[] subtable, int times)
    {
        var headerLength = 6 + (2 * times);
        _lookups.Add(([.. TestLayoutBytes.Words([type, flags, (ushort)times, .. Enumerable.Repeat(Offset16(headerLength), times)]), .. subtable], [0]));
        return this;
    }

    public TestLayoutTable Version(ushort major, ushort minor)
    {
        (_major, _minor) = (major, minor);
        return this;
    }

    public byte[] Build()
    {
        var headerLength = _minor >= 1 ? 14 : 10;
        var lookupList = LookupList();
        var featureList = FeatureList();
        var scriptList = ScriptList();
        var header = new byte[headerLength];
        BinaryPrimitives.WriteUInt16BigEndian(header, _major);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(2), _minor);
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(4), Offset16(headerLength + lookupList.Length + featureList.Length));
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(6), Offset16(headerLength + lookupList.Length));
        BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(8), Offset16(headerLength));
        if (_minor >= 1)
        {
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(10), 0xFFFFFFF0);
        }

        return [.. header, .. lookupList, .. featureList, .. scriptList];
    }

    private ushort Add(string tag, ushort[] lookups)
    {
        _features.Add((tag, lookups));
        return (ushort)(_features.Count - 1);
    }

    private List<ushort> DefaultSystem(string script)
    {
        if (!_defaultSystems.TryGetValue(script, out var features))
        {
            _defaultSystems[script] = features = [];
        }

        return features;
    }

    private TestLayoutTable AddLookup(ushort type, ushort flags, ushort? markFilteringSet, byte[][] subtables)
    {
        var headerLength = 6 + (2 * subtables.Length) + (markFilteringSet is null ? 0 : 2);
        var words = new List<ushort> { type, flags, (ushort)subtables.Length };
        var position = headerLength;
        foreach (var subtable in subtables)
        {
            words.Add(Offset16(position));
            position += subtable.Length;
        }

        if (markFilteringSet is { } set)
        {
            words.Add(set);
        }

        _lookups.Add(([.. TestLayoutBytes.Words([.. words]), .. subtables.SelectMany(s => s)], [0]));
        return this;
    }

    private byte[] LookupList()
    {
        var count = _lookups.Sum(l => l.Starts.Length);
        var position = 2 + (2 * count);
        var offsets = new List<ushort> { (ushort)count };
        foreach (var (bytes, starts) in _lookups)
        {
            offsets.AddRange(starts.Select(start => Offset16(position + start)));
            position += bytes.Length;
        }

        return [.. TestLayoutBytes.Words([.. offsets]), .. _lookups.SelectMany(l => l.Bytes)];
    }

    private byte[] FeatureList()
    {
        var features = _features.Select(f => TestLayoutBytes.Words([0, (ushort)f.Lookups.Length, .. f.Lookups])).ToList();
        return List(features, i => Tag(_features[i].Tag));
    }

    private byte[] ScriptList()
    {
        var tags = _defaultSystems.Keys.ToList();
        var records = tags.Select((tag, i) => (Tag: tag, Script: i)).ToList();
        foreach (var (tag, times) in _scriptRepeats)
        {
            records.AddRange(Enumerable.Repeat((tag, tags.IndexOf(tag)), times));
        }

        var scripts = tags.Select(Script).ToList();
        var starts = new List<int>();
        var position = 2 + (6 * records.Count);
        foreach (var script in scripts)
        {
            starts.Add(position);
            position += script.Length;
        }

        var bytes = new List<byte>(TestLayoutBytes.Words((ushort)records.Count));
        foreach (var (tag, script) in records)
        {
            bytes.AddRange(Tag(tag));
            bytes.AddRange(TestLayoutBytes.Words(Offset16(starts[script])));
        }

        return [.. bytes, .. scripts.SelectMany(s => s)];
    }

    // A Script table: its default language system, then each language's.
    private byte[] Script(string script)
    {
        var languages = _languageSystems.TryGetValue(script, out var named) ? named.ToList() : [];
        var systems = new List<byte[]> { LanguageSystem(_requiredFeatures.GetValueOrDefault(script, (ushort)0xFFFF), _defaultSystems[script]) };
        systems.AddRange(languages.Select(language => LanguageSystem(0xFFFF, language.Value)));
        var headerLength = 4 + (6 * languages.Count);
        var header = new List<byte>(TestLayoutBytes.Words(Offset16(headerLength), (ushort)languages.Count));
        var position = headerLength + systems[0].Length;
        for (var i = 0; i < languages.Count; i++)
        {
            header.AddRange(Tag(languages[i].Key));
            header.AddRange(TestLayoutBytes.Words(Offset16(position)));
            position += systems[i + 1].Length;
        }

        return [.. header, .. systems.SelectMany(s => s)];
    }

    private static byte[] LanguageSystem(ushort required, List<ushort> features) =>
        TestLayoutBytes.Words([0, required, (ushort)features.Count, .. features]);

    // A list of records, each a tag (when the list has them) and an offset from the list's start, then the items.
    private static byte[] List(List<byte[]> items, Func<int, byte[]>? tag)
    {
        var count = items.Count;
        var position = 2 + (count * (tag is null ? 2 : 6));
        var bytes = new List<byte>(TestLayoutBytes.Words((ushort)count));
        for (var i = 0; i < count; i++)
        {
            bytes.AddRange(tag?.Invoke(i) ?? []);
            bytes.AddRange(TestLayoutBytes.Words(Offset16(position)));
            position += items[i].Length;
        }

        return [.. bytes, .. items.SelectMany(item => item)];
    }

    private static byte[] Tag(string tag) => Encoding.Latin1.GetBytes(tag.PadRight(4));

    private static ushort Offset16(int position) =>
        position <= ushort.MaxValue ? (ushort)position : throw new InvalidOperationException($"Offset {position} doesn't fit 16 bits.");
}
