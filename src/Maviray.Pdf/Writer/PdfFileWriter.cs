using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Maviray.Pdf.Writer;

/// <summary>
/// Writes the structure of one PDF file (spec D-05): the header, numbered indirect objects as they are completed, the
/// cross-reference table and the trailer. With object streams on (OS-01, OS-02), every object that isn't a stream goes
/// into an object stream, and a cross-reference stream takes the place of the table and the trailer. Only where each
/// object is is kept, and at most one object stream's objects, so memory doesn't grow with the objects' size. The caller
/// owns the destination stream: the writer never disposes it.
/// </summary>
internal sealed class PdfFileWriter : IDisposable
{
    /// <summary>The most objects a PDF/A file holds (spec E-04).</summary>
    internal const int MaxConformingObjects = 8_388_607;

    private const long MaxOffset = 9_999_999_999; // Ten digits: the widest offset an xref entry can hold.

    private static readonly PdfName XRef = new("XRef");
    private static readonly PdfName Info = new("Info");

    private readonly PdfOutput _output;
    private readonly PdfWriterOptions _options;
    private readonly byte[] _fileId;

    // Where each object is, indexed by object number. Index 0 stands for the free entry and is never written. An object
    // in the object stream being filled has stream number 0 until that stream is written and numbered.
    private readonly List<CrossReferenceEntry> _entries = [CrossReferenceEntry.Unwritten];

    // The object stream being filled, or null when object streams are off.
    private readonly ObjectStreamBuffer? _objectStream;
    private bool _closed;

    // Set when a write or close threw part-way. The file then holds a partial object, so nothing more may be written:
    // a Close that succeeded would hand back a broken file as if it were complete.
    private bool _faulted;

    /// <exception cref="ArgumentException"><see cref="PdfWriterOptions.FileId"/> is set but isn't 16 bytes long.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="PdfWriterOptions.CompressionLevel"/> or
    /// <see cref="PdfWriterOptions.Conformance"/> isn't a defined value.</exception>
    public PdfFileWriter(Stream destination, PdfWriterOptions options)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(options);
        if (options.FileId is { Length: not 16 })
        {
            throw new ArgumentException("The file ID must be exactly 16 bytes.", nameof(options));
        }

        if (options.HashedFileId && options.FileId is not null)
        {
            throw new ArgumentException("A file ID can't be both given and hashed.", nameof(options));
        }

        if (!Enum.IsDefined(options.CompressionLevel))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.CompressionLevel, "The compression level isn't a defined value.");
        }

        if (!Enum.IsDefined(options.Conformance))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Conformance, "The conformance isn't a defined value.");
        }

        _options = options;
        _fileId = options.FileId is null ? RandomNumberGenerator.GetBytes(16) : [.. options.FileId];
        _output = new PdfOutput(destination, hash: options.HashedFileId);
        _objectStream = options.ObjectStreams ? new ObjectStreamBuffer() : null;

        // The second line is a comment of four bytes above 127, so transfer tools treat the file as binary.
        _output.Write("%PDF-1.7\n%"u8);
        _output.Write([0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']);
    }

    /// <summary>Whether the file conforms to PDF/A, so what it holds must too (spec E-04).</summary>
    public bool Conforms => _options.Conformance != PdfConformance.None;

    /// <summary>The number of bytes written so far.</summary>
    public long Position => _output.Position;

    /// <summary>Hands out the next object number, so other objects can refer to it before it is written.</summary>
    /// <exception cref="InvalidOperationException">The file is closed, or it conforms to PDF/A and already has the most
    /// objects it may hold.</exception>
    public PdfReference Reserve()
    {
        ThrowIfClosed();
        if (Conforms && _entries.Count > MaxConformingObjects)
        {
            throw new InvalidOperationException("A PDF/A file holds at most 8,388,607 objects, and this document needs more.");
        }

        _entries.Add(CrossReferenceEntry.Unwritten);
        return new PdfReference(_entries.Count - 1);
    }

    /// <summary>Reserves the next object number and writes <paramref name="value"/> under it.</summary>
    /// <exception cref="InvalidOperationException">The file is closed, or it conforms to PDF/A and already has the most
    /// objects it may hold. With object streams on, also when the file conforms to PDF/A and no number is left for the
    /// object stream the object fills; a later reservation, write or close then throws too.</exception>
    public PdfReference Write(PdfObject value)
    {
        var reference = Reserve();
        Write(reference, value);
        return reference;
    }

    /// <summary>Writes <paramref name="value"/> as the indirect object <paramref name="reference"/>.</summary>
    /// <exception cref="InvalidOperationException">The reference wasn't reserved by this writer, its object has already
    /// been written, or the file is closed. With object streams on, also when the file conforms to PDF/A and no number
    /// is left for the object stream the object fills; a later reservation, write or close then throws too.</exception>
    public void Write(PdfReference reference, PdfObject value)
    {
        ThrowIfClosed();
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(value);

        var number = reference.ObjectNumber;
        if (number >= _entries.Count)
        {
            throw new InvalidOperationException($"Object {number} was never reserved by this writer.");
        }

        if (_entries[number].IsWritten)
        {
            throw new InvalidOperationException($"Object {number} has already been written.");
        }

        try
        {
            if (_objectStream is not null && value is not PdfStream)
            {
                _entries[number] = CrossReferenceEntry.InObjectStream(0, _objectStream.Add(number, value));
                if (_objectStream.IsFull)
                {
                    WriteObjectStream();
                }
            }
            else
            {
                WriteAtTopLevel(number, value);
            }
        }
        catch
        {
            _faulted = true;
            throw;
        }
    }

    /// <summary>
    /// <paramref name="stream"/> with its data compressed as <see cref="Write(PdfObject)"/> would compress it, to be
    /// written later, or <paramref name="stream"/> itself where its data would be written as it is.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is null.</exception>
    public PdfStream Encoded(PdfStream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!Compresses(stream))
        {
            return stream;
        }

        // As long as the data and what deflate adds to data it can't compress, so that the buffer doesn't grow, which would
        // hold it more than once.
        var length = (long)stream.Data.Length;
        using var compressed = new MemoryStream((int)Math.Min(length + (length >> 10) + 64, Array.MaxLength));
        Compress(stream, compressed);
        return new PdfStream(stream.Dictionary, compressed.GetBuffer().AsMemory(0, checked((int)compressed.Length))) { EncodedWith = PdfName.FlateDecode };
    }

    /// <summary>
    /// The same, with the compressed data added to <paramref name="buffer"/>, or null once that is more than it keeps. So
    /// streams can be compared with shorter ones without holding copies as long as themselves.
    /// </summary>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public PdfStream? Encoded(PdfStream stream, BoundedBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(buffer);
        if (!Compresses(stream))
        {
            return stream;
        }

        var start = buffer.Written;
        Compress(stream, buffer);
        return buffer.IsOver ? null : new PdfStream(stream.Dictionary, buffer.From(start)) { EncodedWith = PdfName.FlateDecode };
    }

    /// <summary>
    /// Writes the cross-reference table and the trailer with <paramref name="root"/> as the catalog and
    /// <paramref name="info"/> as the document information dictionary, then flushes the output and the destination.
    /// With object streams on, it first writes the object stream being filled, if it holds any object, then the
    /// cross-reference stream in place of the table and the trailer. Nothing can be written afterwards.
    /// </summary>
    /// <exception cref="InvalidOperationException">A reserved object was never written, or the file is already closed.
    /// With object streams on, also when the file conforms to PDF/A and no number is left for the last object stream or
    /// the cross-reference stream; a later reservation, write or close then throws too.</exception>
    public void Close(PdfReference root, PdfReference? info = null)
    {
        ThrowIfClosed();
        ArgumentNullException.ThrowIfNull(root);

        var unwritten = Enumerable.Range(1, _entries.Count - 1).Where(number => !_entries[number].IsWritten).ToList();
        if (unwritten.Count > 0)
        {
            throw new InvalidOperationException(
                $"Objects {string.Join(", ", unwritten)} were reserved but never written.");
        }

        if (root.ObjectNumber >= _entries.Count)
        {
            throw new InvalidOperationException($"The root, object {root.ObjectNumber}, was never written by this writer.");
        }

        try
        {
            if (_objectStream is null)
            {
                WriteCrossReferenceAndTrailer(root, info);
            }
            else
            {
                if (_objectStream.Count > 0)
                {
                    WriteObjectStream();
                }

                WriteCrossReferenceStream(root, info);
            }
        }
        catch
        {
            _faulted = true;
            throw;
        }

        _closed = true;
    }

    /// <summary>Returns the output's buffers. Disposing without <see cref="Close"/> leaves an incomplete file.</summary>
    public void Dispose()
    {
        _output.Dispose();
        _objectStream?.Dispose();
    }

    private void WriteAtTopLevel(int number, PdfObject value)
    {
        _entries[number] = CrossReferenceEntry.AtOffset(_output.Position);
        _output.WriteInteger(number);
        _output.Write(" 0 obj\n"u8);
        if (value is PdfStream stream && Compresses(stream))
        {
            WriteCompressed(stream);
        }
        else
        {
            value.WriteTo(_output);
        }

        _output.Write("\nendobj\n"u8);
    }

    // The object stream's number is reserved when it is written, so the limit of E-04 counts it (OS-01).
    private void WriteObjectStream()
    {
        var buffer = _objectStream!;
        var stream = buffer.ToStream();
        var number = Reserve().ObjectNumber;
        WriteAtTopLevel(number, stream);
        for (var index = 0; index < buffer.Count; index++)
        {
            _entries[buffer.Numbers[index]] = CrossReferenceEntry.InObjectStream(number, index);
        }

        buffer.Clear();
    }

    // The cross-reference stream is the last object, and lists itself at its own offset (OS-02).
    private void WriteCrossReferenceStream(PdfReference root, PdfReference? info)
    {
        var number = Reserve().ObjectNumber;
        var xref = _output.Position;
        _entries[number] = CrossReferenceEntry.AtOffset(xref);

        var width = FieldWidth();
        var entrySize = 1 + width + 2;
        var entries = new byte[checked(_entries.Count * entrySize)];
        entries[entrySize - 2] = 0xFF; // object 0: type 0, then 0, then 65535
        entries[entrySize - 1] = 0xFF;
        for (var objectNumber = 1; objectNumber < _entries.Count; objectNumber++)
        {
            var entry = _entries[objectNumber];
            var field = entries.AsSpan(objectNumber * entrySize, entrySize);
            field[0] = entry.IsInObjectStream ? (byte)2 : (byte)1;
            WriteBigEndian(field.Slice(1, width), entry.IsInObjectStream ? entry.StreamNumber : entry.Offset);
            WriteBigEndian(field.Slice(1 + width, 2), entry.IsInObjectStream ? entry.Index : 0);
        }

        // Deterministic mode hashes every byte before the cross-reference stream, then its entries (OS-02).
        ReadOnlyMemory<byte> fileId = _options.HashedFileId ? _output.HashSoFar(entries).AsMemory(0, 16) : _fileId;
        var id = new PdfString(fileId, PdfStringForm.Hex);
        var dictionary = new PdfDictionary()
            .Set(PdfName.Type, XRef)
            .Set(PdfName.Size, new PdfInteger(_entries.Count))
            .Set(PdfName.W, new PdfArray(new PdfInteger(1), new PdfInteger(width), new PdfInteger(2)))
            .Set(PdfName.Root, root);
        if (info is not null)
        {
            dictionary.Set(Info, info);
        }

        dictionary.Set(PdfName.Id, new PdfArray(id, id));

        WriteAtTopLevel(number, new PdfStream(dictionary, entries));
        _output.Write("startxref\n"u8);
        _output.WriteInteger(xref);
        _output.Write("\n%%EOF\n"u8);
        _output.Flush();
    }

    // The fewest bytes that hold the largest offset or object stream number (OS-02).
    private int FieldWidth()
    {
        long largest = 0;
        for (var number = 1; number < _entries.Count; number++)
        {
            var entry = _entries[number];
            largest = Math.Max(largest, entry.IsInObjectStream ? entry.StreamNumber : entry.Offset);
        }

        var width = 1;
        while (width < sizeof(long) && largest >> (8 * width) != 0)
        {
            width++;
        }

        return width;
    }

    private static void WriteBigEndian(Span<byte> field, long value)
    {
        for (var i = field.Length - 1; i >= 0; i--)
        {
            field[i] = (byte)value;
            value >>= 8;
        }
    }

    private void WriteCrossReferenceAndTrailer(PdfReference root, PdfReference? info)
    {
        var xref = _output.Position;
        _output.Write("xref\n0 "u8);
        _output.WriteInteger(_entries.Count);
        _output.Write("\n0000000000 65535 f \n"u8);
        for (var number = 1; number < _entries.Count; number++)
        {
            WriteOffset(_entries[number].Offset);
            _output.Write(" 00000 n \n"u8);
        }

        // Deterministic mode hashes every byte before the trailer, the cross-reference table included (L-13).
        ReadOnlyMemory<byte> fileId = _options.HashedFileId ? _output.HashSoFar().AsMemory(0, 16) : _fileId;
        var id = new PdfString(fileId, PdfStringForm.Hex);
        var trailer = new PdfDictionary()
            .Set(PdfName.Size, new PdfInteger(_entries.Count))
            .Set(PdfName.Root, root);
        if (info is not null)
        {
            trailer.Set(Info, info);
        }

        trailer.Set(PdfName.Id, new PdfArray(id, id));

        _output.Write("trailer\n"u8);
        trailer.WriteTo(_output);
        _output.Write("\nstartxref\n"u8);
        _output.WriteInteger(xref);
        _output.Write("\n%%EOF\n"u8);
        _output.Flush();
    }

    // Empty data stays as it is: the compressor would write nothing, and nothing isn't zlib data.
    private bool Compresses(PdfStream stream) =>
        stream is { Compress: true, EncodedWith: null, Data.IsEmpty: false } && _options.CompressionLevel != CompressionLevel.NoCompression;

    // Flate is zlib (RFC 1950) data, which is what ZLibStream writes (spec D-08). The data goes to it whole: in parts it would
    // be compressed to other bytes.
    private void Compress(PdfStream stream, Stream compressed)
    {
        using var deflater = new ZLibStream(compressed, _options.CompressionLevel, leaveOpen: true);
        deflater.Write(stream.Data.Span);
    }

    private void WriteCompressed(PdfStream stream)
    {
        using var compressed = new MemoryStream();
        Compress(stream, compressed);
        stream.WriteEncoded(_output, compressed.GetBuffer().AsSpan(0, checked((int)compressed.Length)), PdfName.FlateDecode);
    }

    private void WriteOffset(long offset)
    {
        if (offset > MaxOffset)
        {
            throw new InvalidOperationException("The file is larger than a cross-reference table can address (10 GB).");
        }

        Span<byte> digits = stackalloc byte[10];
        offset.TryFormat(digits, out _, "D10", CultureInfo.InvariantCulture);
        _output.Write(digits);
    }

    private void ThrowIfClosed()
    {
        if (_faulted)
        {
            throw new InvalidOperationException("An earlier write failed part-way, so the file is incomplete and can't be continued.");
        }

        if (_closed)
        {
            throw new InvalidOperationException("The file is closed.");
        }
    }
}
