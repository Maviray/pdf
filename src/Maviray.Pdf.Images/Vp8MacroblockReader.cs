namespace Maviray.Pdf.Imaging;

/// <summary>Reads a WebP's lossy data, macroblock by macroblock, without building a picture of it. Nothing after it can
/// fail.</summary>
internal sealed class Vp8MacroblockReader
{
    private readonly Vp8BoolReader[] _partitions;
    private readonly Vp8Modes _modes;
    private readonly Vp8Coefficients _coefficients;
    private Vp8BoolReader _first;
    private int _partition;

    /// <summary>Reads the headers of <paramref name="data"/>, the whole of the lossy data.</summary>
    /// <exception cref="NotSupportedException">The data is of a version over 3.</exception>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public Vp8MacroblockReader(ReadOnlyMemory<byte> data)
    {
        var size = Vp8Header.Read(data.Span);
        (Width, Height) = (size.Width, size.Height);
        (Columns, Rows) = ((Width + 15) / 16, (Height + 15) / 16);
        data = data[Vp8Header.Length..];
        _first = new Vp8BoolReader(data[..size.FirstPartition]);
        Header = new Vp8FrameHeader(ref _first);
        ThrowIfImpossible(_first);
        _partitions = Partitions(data[size.FirstPartition..], Header.PartitionCount);
        _modes = new Vp8Modes(Header, Columns);
        _coefficients = new Vp8Coefficients(Header, Columns);
    }

    /// <summary>The image's width in pixels, from 1 to 16,383.</summary>
    public int Width { get; }

    /// <summary>The image's height in pixels, from 1 to 16,383.</summary>
    public int Height { get; }

    /// <summary>The macroblocks in a row, of which the last may go beyond the image.</summary>
    public int Columns { get; }

    /// <summary>The rows of macroblocks, of which the last may go beyond the image.</summary>
    public int Rows { get; }

    /// <summary>What the data says of the whole image.</summary>
    public Vp8FrameHeader Header { get; }

    /// <summary>Starts a row of macroblocks. They are read from the top, each whole.</summary>
    public void StartRow(int row)
    {
        _partition = row % _partitions.Length;
        _modes.StartRow();
        _coefficients.StartRow();
    }

    /// <summary>Reads the next macroblock of the row, which is in <paramref name="column"/>.</summary>
    /// <exception cref="InvalidDataException">The data ends before the macroblock's end, or isn't what an encoder
    /// writes.</exception>
    public void Read(int column, Vp8Macroblock macroblock)
    {
        ref var partition = ref _partitions[_partition];
        _modes.Read(ref _first, column, macroblock);
        _coefficients.Read(ref partition, column, macroblock);
        ThrowIfImpossible(partition);
        if (_first.IsPastEnd || partition.IsPastEnd)
        {
            throw WebPFile.EndsEarly();
        }
    }

    private static void ThrowIfImpossible(in Vp8BoolReader partition)
    {
        if (partition.IsImpossible)
        {
            throw WebPFile.Damaged("one of its image's partitions starts with 0xFF");
        }
    }

    // The partitions of coefficients (section 9.5): the length of each but the last, in 3 bytes, and then the partitions. One
    // that is longer than the data is read as far as it goes.
    private static Vp8BoolReader[] Partitions(ReadOnlyMemory<byte> data, int count)
    {
        var table = 3 * (count - 1);
        if (data.Length < table)
        {
            throw WebPFile.EndsEarly();
        }

        var lengths = data.Span[..table];
        data = data[table..];
        var partitions = new Vp8BoolReader[count];
        for (var i = 0; i < count; i++)
        {
            var length = i == count - 1
                ? data.Length
                : Math.Min(lengths[3 * i] | (lengths[(3 * i) + 1] << 8) | (lengths[(3 * i) + 2] << 16), data.Length);
            partitions[i] = new Vp8BoolReader(data[..length]);
            data = data[length..];
        }

        return partitions;
    }
}
