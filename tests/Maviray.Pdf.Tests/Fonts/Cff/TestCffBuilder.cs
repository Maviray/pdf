using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Tests.Fonts.Cff;

/// <summary>
/// Builds <c>CFF </c> tables for the tests (P3.24 plan, Task 1). By default it is a name-keyed table of the four glyphs
/// of <see cref="TestFontBuilder"/>'s default font: <c>.notdef</c>, a space, A and B, with the SIDs 0, 1, 34 and 35,
/// no subroutines, and widths of 0 and 0. Every offset is written in DICT form 29, so the parts' places don't depend on
/// their offsets.
/// </summary>
internal sealed class TestCffBuilder
{
    private const int CharStringsOperator = 17;
    private const int PrivateOperator = 18;
    private const int SubrsOperator = 19;
    private const int CharsetOperator = 15;
    private const int RosOperator = 0x0C1E;
    private const int FdArrayOperator = 0x0C24;
    private const int FdSelectOperator = 0x0C25;

    private readonly List<(byte[] Program, ushort Sid, int FontDict)> _glyphs = [];
    private readonly List<FontDictSpec> _fontDicts = [new()];
    private readonly List<(int Op, byte[] Operands)> _topExtras = [];
    private readonly HashSet<int> _topWithout = [];
    private List<byte[]> _globalSubrs = [];
    private List<string> _names = ["TestFont-Regular"];
    private bool _cid;
    private bool _cidCharset;
    private int _charsetFormat;
    private int? _predefinedCharset;
    private byte[]? _charset;
    private int _fdSelectFormat = 3;
    private byte[]? _fdSelect;
    private bool _sharePrivate;
    private byte _major = 1;
    private byte _headerSize = 4;

    public TestCffBuilder()
    {
        Glyph(TestCharString.Of("0 0 rmoveto 500 0 rlineto 0 700 rlineto -500 0 rlineto endchar"), 0);
        Glyph(TestCharString.Of("endchar"), 1);
        Glyph(TestCharString.Of("0 0 rmoveto 600 0 rlineto -300 700 rlineto endchar"), 34);
        Glyph(TestCharString.Of("0 0 rmoveto 650 0 rlineto -325 700 rlineto endchar"), 35);
    }

    /// <summary>Makes the table CID-keyed, ROS Adobe-Identity-0, with <paramref name="fontDicts"/> Font DICTs.</summary>
    public TestCffBuilder CidKeyed(int fontDicts)
    {
        _cid = true;
        while (_fontDicts.Count < fontDicts)
        {
            _fontDicts.Add(new FontDictSpec());
        }

        return this;
    }

    /// <summary>Gives a CID-keyed table a charset, of the glyphs' SIDs taken as CIDs, which fontTools needs to read it.</summary>
    public TestCffBuilder CidCharset() => Set(() => _cidCharset = true);

    public TestCffBuilder ClearGlyphs()
    {
        _glyphs.Clear();
        return this;
    }

    /// <summary>Adds a glyph, with its SID in a name-keyed table and its Font DICT in a CID-keyed one.</summary>
    public TestCffBuilder Glyph(byte[] program, ushort sid = 0, int fontDict = 0)
    {
        _glyphs.Add((program, sid, fontDict));
        return this;
    }

    public TestCffBuilder GlobalSubrs(params byte[][] subrs)
    {
        _globalSubrs = [.. subrs];
        return this;
    }

    public TestCffBuilder LocalSubrs(int fontDict, params byte[][] subrs)
    {
        _fontDicts[fontDict].LocalSubrs = [.. subrs];
        return this;
    }

    public TestCffBuilder Widths(int fontDict, double defaultWidth, double nominalWidth)
    {
        (_fontDicts[fontDict].DefaultWidth, _fontDicts[fontDict].NominalWidth) = (defaultWidth, nominalWidth);
        return this;
    }

    /// <summary>Writes the glyphs' SIDs as a charset in format 0, 1 or 2; any other value is written as the format.</summary>
    public TestCffBuilder CharsetFormat(int format) => Set(() => _charsetFormat = format);

    /// <summary>Gives the charset as offset 0 (ISOAdobe), 1 (Expert) or 2 (ExpertSubset).</summary>
    public TestCffBuilder PredefinedCharset(int offset) => Set(() => _predefinedCharset = offset);

    /// <summary>Writes these bytes as the charset.</summary>
    public TestCffBuilder Charset(byte[] data) => Set(() => _charset = data);

    /// <summary>Writes the FDSelect in format 0 or 3; any other value is written as the format, alone.</summary>
    public TestCffBuilder FdSelectFormat(int format) => Set(() => _fdSelectFormat = format);

    /// <summary>Writes these bytes as the FDSelect.</summary>
    public TestCffBuilder FdSelect(byte[] data) => Set(() => _fdSelect = data);

    /// <summary>Adds an entry to the end of the Top DICT, after the builder's own.</summary>
    public TestCffBuilder TopDict(int op, byte[] operands)
    {
        _topExtras.Add((op, operands));
        return this;
    }

    /// <summary>Leaves the builder's own Top DICT entry for <paramref name="op"/> out.</summary>
    public TestCffBuilder Without(int op) => Set(() => _topWithout.Add(op));

    /// <summary>Leaves a Font DICT's Private DICT entry out.</summary>
    public TestCffBuilder WithoutPrivate(int fontDict) => Set(() => _fontDicts[fontDict].HasPrivate = false);

    /// <summary>Leaves a Font DICT's defaultWidthX and nominalWidthX out of its Private DICT.</summary>
    public TestCffBuilder WithoutWidths(int fontDict) => Set(() => _fontDicts[fontDict].HasWidths = false);

    /// <summary>Adds an entry to the end of a Private DICT.</summary>
    public TestCffBuilder PrivateEntry(int fontDict, int op, byte[] operands)
    {
        _fontDicts[fontDict].Extras.Add((op, operands));
        return this;
    }

    /// <summary>Adds an entry to a CID-keyed table's Font DICT, before its Private entry.</summary>
    public TestCffBuilder FontDictEntry(int fontDict, int op, byte[] operands)
    {
        _fontDicts[fontDict].DictExtras.Add((op, operands));
        return this;
    }

    /// <summary>Makes every Font DICT point to Font DICT 0's Private DICT.</summary>
    public TestCffBuilder SharePrivate() => Set(() => _sharePrivate = true);

    public TestCffBuilder Names(params string[] names) => Set(() => _names = [.. names]);

    public TestCffBuilder Header(byte major, byte size) => Set(() => (_major, _headerSize) = (major, size));

    /// <summary>DICT operands: whole numbers in their shortest integer form, others as reals.</summary>
    public static byte[] Operands(params double[] values)
    {
        var bytes = new List<byte>();
        foreach (var value in values)
        {
            bytes.AddRange(value == Math.Floor(value) && Math.Abs(value) <= int.MaxValue ? DictInteger((int)value) : Real(value));
        }

        return [.. bytes];
    }

    /// <summary>An integer in DICT form 29, five bytes.</summary>
    public static byte[] LongInteger(int value)
    {
        var bytes = new byte[5];
        bytes[0] = 29;
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(1), value);
        return bytes;
    }

    /// <summary>A real in DICT form 30.</summary>
    public static byte[] Real(double value)
    {
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        var nibbles = new List<int>();
        for (var i = 0; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '.': nibbles.Add(0xA); break;
                case '-': nibbles.Add(0xE); break;
                case 'E' when i + 1 < text.Length && text[i + 1] == '-': nibbles.Add(0xC); i++; break;
                case 'E' when i + 1 < text.Length && text[i + 1] == '+': nibbles.Add(0xB); i++; break;
                case 'E': nibbles.Add(0xB); break;
                default: nibbles.Add(text[i] - '0'); break;
            }
        }

        nibbles.Add(0xF);
        if (nibbles.Count % 2 == 1)
        {
            nibbles.Add(0xF);
        }

        var bytes = new List<byte> { 30 };
        for (var i = 0; i < nibbles.Count; i += 2)
        {
            bytes.Add((byte)((nibbles[i] << 4) | nibbles[i + 1]));
        }

        return [.. bytes];
    }

    /// <summary>An INDEX of <paramref name="items"/>, its offsets in the smallest size that holds them.</summary>
    public static byte[] Index(IReadOnlyList<byte[]> items)
    {
        if (items.Count == 0)
        {
            return [0, 0];
        }

        var dataLength = items.Sum(item => item.Length);
        var offSize = dataLength + 1 <= 0xFF ? 1 : dataLength + 1 <= 0xFFFF ? 2 : dataLength + 1 <= 0xFFFFFF ? 3 : 4;
        var bytes = new List<byte> { (byte)(items.Count >> 8), (byte)items.Count, (byte)offSize };
        var offset = 1;
        for (var i = 0; i <= items.Count; i++)
        {
            for (var b = offSize - 1; b >= 0; b--)
            {
                bytes.Add((byte)(offset >> (8 * b)));
            }

            if (i < items.Count)
            {
                offset += items[i].Length;
            }
        }

        foreach (var item in items)
        {
            bytes.AddRange(item);
        }

        return [.. bytes];
    }

    public TestCffFile Build()
    {
        // A first pass places every part with placeholder offsets, whose form has a fixed size; the second writes them.
        var places = new Dictionary<string, int>(StringComparer.Ordinal);
        var length = Lay(new Dictionary<string, int>(StringComparer.Ordinal), places).Length;
        var offsets = new Dictionary<string, int>(StringComparer.Ordinal);
        var data = Lay(places, offsets);
        if (data.Length != length)
        {
            throw new InvalidOperationException("The parts moved between the builder's two passes.");
        }

        return new TestCffFile(data, offsets);
    }

    private byte[] Lay(IReadOnlyDictionary<string, int> known, Dictionary<string, int> placed)
    {
        int At(string part) => known.TryGetValue(part, out var offset) ? offset : 0;

        var privates = new List<byte[]>();
        var subrs = new List<byte[]?>();
        for (var i = 0; i < _fontDicts.Count; i++)
        {
            var spec = _fontDicts[i];
            var entries = new List<byte>();
            if (spec.HasWidths)
            {
                entries.AddRange(Operands(spec.DefaultWidth));
                entries.Add(20);
                entries.AddRange(Operands(spec.NominalWidth));
                entries.Add(21);
            }

            foreach (var (op, operands) in spec.Extras)
            {
                AddEntry(entries, op, operands);
            }

            var withoutSubrs = entries.Count;
            if (spec.LocalSubrs is { } local)
            {
                AddEntry(entries, SubrsOperator, LongInteger(withoutSubrs + 6));
                subrs.Add(Index(local));
            }
            else
            {
                subrs.Add(null);
            }

            privates.Add([.. entries]);
        }

        var top = new List<byte>();
        if (_cid)
        {
            AddEntry(top, RosOperator, Operands(391, 392, 0));
        }

        if (!_topWithout.Contains(CharsetOperator) && (!_cid || _cidCharset))
        {
            AddEntry(top, CharsetOperator, _predefinedCharset is { } predefined ? Operands(predefined) : LongInteger(At("charset")));
        }

        if (!_topWithout.Contains(CharStringsOperator))
        {
            AddEntry(top, CharStringsOperator, LongInteger(At("CharStrings INDEX")));
        }

        if (_cid)
        {
            if (!_topWithout.Contains(FdArrayOperator))
            {
                AddEntry(top, FdArrayOperator, LongInteger(At("FDArray")));
            }

            if (!_topWithout.Contains(FdSelectOperator))
            {
                AddEntry(top, FdSelectOperator, LongInteger(At("FDSelect")));
            }
        }
        else if (!_topWithout.Contains(PrivateOperator) && _fontDicts[0].HasPrivate)
        {
            AddEntry(top, PrivateOperator, [.. LongInteger(privates[0].Length), .. LongInteger(At("Private DICT 0"))]);
        }

        foreach (var (op, operands) in _topExtras)
        {
            AddEntry(top, op, operands);
        }

        var file = new List<byte> { _major, 0, _headerSize, 4 };
        while (file.Count < Math.Max((int)_headerSize, 4))
        {
            file.Add(0);
        }

        void Place(string part, byte[] bytes)
        {
            placed[part] = file.Count;
            file.AddRange(bytes);
        }

        Place("Name INDEX", Index([.. _names.Select(name => Encoding.ASCII.GetBytes(name))]));
        Place("Top DICT INDEX", Index([[.. top]]));
        placed["Top DICT"] = file.Count - top.Count;
        Place("String INDEX", Index(_cid ? [Encoding.ASCII.GetBytes("Adobe"), Encoding.ASCII.GetBytes("Identity")] : []));
        Place("Global Subr INDEX", Index(_globalSubrs));
        Place("CharStrings INDEX", Index([.. _glyphs.Select(glyph => glyph.Program)]));
        if (_cid)
        {
            if (_cidCharset)
            {
                Place("charset", _charset ?? CharsetBytes());
            }

            Place("FDSelect", _fdSelect ?? FdSelectBytes());
            var fontDicts = new List<byte[]>();
            for (var i = 0; i < _fontDicts.Count; i++)
            {
                var entries = new List<byte>();
                foreach (var (op, operands) in _fontDicts[i].DictExtras)
                {
                    AddEntry(entries, op, operands);
                }

                if (_fontDicts[i].HasPrivate)
                {
                    var shared = _sharePrivate ? 0 : i;
                    AddEntry(entries, PrivateOperator, [.. LongInteger(privates[shared].Length), .. LongInteger(At($"Private DICT {shared}"))]);
                }

                fontDicts.Add([.. entries]);
            }

            Place("FDArray", Index(fontDicts));
            var fdArrayData = file.Count - fontDicts.Sum(dict => dict.Length);
            for (var i = 0; i < fontDicts.Count; i++)
            {
                placed[$"Font DICT {i}"] = fdArrayData;
                fdArrayData += fontDicts[i].Length;
            }
        }
        else if (_predefinedCharset is null)
        {
            Place("charset", _charset ?? CharsetBytes());
        }

        for (var i = 0; i < privates.Count; i++)
        {
            Place($"Private DICT {i}", privates[i]);
            if (subrs[i] is { } index)
            {
                Place($"local Subr INDEX {i}", index);
            }
        }

        return [.. file];
    }

    private byte[] CharsetBytes()
    {
        var sids = _glyphs.Skip(1).Select(glyph => glyph.Sid).ToList();
        var bytes = new List<byte> { (byte)_charsetFormat };
        switch (_charsetFormat)
        {
            case 0:
                foreach (var sid in sids)
                {
                    bytes.Add((byte)(sid >> 8));
                    bytes.Add((byte)sid);
                }

                break;
            case 1 or 2:
                for (var i = 0; i < sids.Count;)
                {
                    var end = i;
                    while (end + 1 < sids.Count && sids[end + 1] == sids[end] + 1 && (_charsetFormat == 2 || end - i < 255))
                    {
                        end++;
                    }

                    bytes.Add((byte)(sids[i] >> 8));
                    bytes.Add((byte)sids[i]);
                    if (_charsetFormat == 2)
                    {
                        bytes.Add((byte)((end - i) >> 8));
                    }

                    bytes.Add((byte)(end - i));
                    i = end + 1;
                }

                break;
        }

        return [.. bytes];
    }

    private byte[] FdSelectBytes()
    {
        var fds = _glyphs.Select(glyph => glyph.FontDict).ToList();
        var bytes = new List<byte> { (byte)_fdSelectFormat };
        switch (_fdSelectFormat)
        {
            case 0:
                bytes.AddRange(fds.Select(fd => (byte)fd));
                break;
            case 3:
                var starts = Enumerable.Range(0, fds.Count).Where(g => g == 0 || fds[g] != fds[g - 1]).ToList();
                bytes.Add((byte)(starts.Count >> 8));
                bytes.Add((byte)starts.Count);
                foreach (var start in starts)
                {
                    bytes.Add((byte)(start >> 8));
                    bytes.Add((byte)start);
                    bytes.Add((byte)fds[start]);
                }

                bytes.Add((byte)(fds.Count >> 8));
                bytes.Add((byte)fds.Count);
                break;
        }

        return [.. bytes];
    }

    private static byte[] DictInteger(int value) => value switch
    {
        >= -107 and <= 107 => [(byte)(value + 139)],
        >= 108 and <= 1131 => [(byte)(((value - 108) >> 8) + 247), (byte)((value - 108) & 0xFF)],
        >= -1131 and <= -108 => [(byte)(((-value - 108) >> 8) + 251), (byte)((-value - 108) & 0xFF)],
        >= short.MinValue and <= short.MaxValue => [28, (byte)(value >> 8), (byte)value],
        _ => LongInteger(value),
    };

    private static void AddEntry(List<byte> dict, int op, byte[] operands)
    {
        dict.AddRange(operands);
        if (op >= 0x0C00)
        {
            dict.Add(12);
        }

        dict.Add((byte)(op & 0xFF));
    }

    private TestCffBuilder Set(Action change)
    {
        change();
        return this;
    }

    private sealed class FontDictSpec
    {
        public List<byte[]>? LocalSubrs { get; set; }

        public double DefaultWidth { get; set; }

        public double NominalWidth { get; set; }

        public bool HasPrivate { get; set; } = true;

        public bool HasWidths { get; set; } = true;

        public List<(int Op, byte[] Operands)> Extras { get; } = [];

        public List<(int Op, byte[] Operands)> DictExtras { get; } = [];
    }
}
