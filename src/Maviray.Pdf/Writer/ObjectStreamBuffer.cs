using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Writer;

/// <summary>
/// The object stream being filled (spec OS-01): up to <see cref="Capacity"/> objects that aren't streams, each serialised
/// as D-02 has it and followed by LF, with the number and offset of each. The file writer writes it when it is full, and
/// once more when the file closes, then clears it, so memory holds one object stream's objects at most.
/// </summary>
internal sealed class ObjectStreamBuffer : IDisposable
{
    /// <summary>The most objects an object stream holds (OS-01).</summary>
    public const int Capacity = 100;

    private static readonly PdfName ObjStm = new("ObjStm");
    private static readonly PdfName N = new("N");
    private static readonly PdfName First = new("First");

    private readonly MemoryStream _objects = new();
    private readonly PdfOutput _output;
    private readonly List<int> _numbers = [];
    private readonly List<long> _offsets = [];

    // The output's position where the objects of the stream being filled begin.
    private long _start;

    public ObjectStreamBuffer() => _output = new PdfOutput(_objects, bufferSize: 4096);

    public int Count => _numbers.Count;

    public bool IsFull => Count == Capacity;

    /// <summary>The numbers of the objects, in the order they were added.</summary>
    public IReadOnlyList<int> Numbers => _numbers;

    /// <summary>Serialises <paramref name="value"/> as object <paramref name="objectNumber"/> and returns its index.</summary>
    public int Add(int objectNumber, PdfObject value)
    {
        var offset = _output.Position - _start;
        value.WriteTo(_output);
        _output.WriteByte((byte)'\n');
        _numbers.Add(objectNumber);
        _offsets.Add(offset);
        return _numbers.Count - 1;
    }

    /// <summary>
    /// The object stream: <c>&lt;&lt;/Type /ObjStm /N n /First f&gt;&gt;</c>, whose data is the pairs of object number and
    /// offset, separated by spaces and ended by LF, then the objects (plan ruling 2).
    /// </summary>
    public PdfStream ToStream()
    {
        _output.Flush();

        var pairs = new StringBuilder();
        for (var i = 0; i < Count; i++)
        {
            pairs.Append(CultureInfo.InvariantCulture, $"{(i > 0 ? " " : "")}{_numbers[i]} {_offsets[i]}");
        }

        pairs.Append('\n');
        var header = Encoding.ASCII.GetBytes(pairs.ToString());
        var objects = _objects.GetBuffer().AsSpan(0, checked((int)_objects.Length));
        var data = new byte[header.Length + objects.Length];
        header.CopyTo(data, 0);
        objects.CopyTo(data.AsSpan(header.Length));

        var dictionary = new PdfDictionary()
            .Set(PdfName.Type, ObjStm)
            .Set(N, new PdfInteger(Count))
            .Set(First, new PdfInteger(header.Length));
        return new PdfStream(dictionary, data);
    }

    /// <summary>Drops the objects, so the buffer starts the next object stream.</summary>
    public void Clear()
    {
        _output.Flush();
        _objects.SetLength(0);
        _start = _output.Position;
        _numbers.Clear();
        _offsets.Clear();
    }

    public void Dispose()
    {
        _output.Dispose();
        _objects.Dispose();
    }
}
