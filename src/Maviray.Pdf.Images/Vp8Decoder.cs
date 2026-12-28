namespace Maviray.Pdf.Imaging;

/// <summary>
/// Decodes a WebP's lossy data into its luma and chroma (spec WP-03; RFC 6386), a row of macroblocks at a time, so a picture of
/// any size is read without being held. Every sample is what libwebp's <c>dwebp</c> gives.
/// </summary>
internal sealed class Vp8Decoder
{
    private const int MacroblockSize = 16;

    private readonly Vp8MacroblockReader _reader;
    private readonly Vp8Macroblock _macroblock = new();
    private readonly Vp8Plane _luma;
    private readonly Vp8Plane[] _chroma;
    private readonly Vp8LoopFilter _filter;

    // The rows of macroblocks that the planes have had, with one after the image's last.
    private int _rows;

    /// <summary>Reads the headers.</summary>
    /// <param name="data">The whole of the lossy data.</param>
    /// <exception cref="NotSupportedException">The data is of a version over 3.</exception>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public Vp8Decoder(ReadOnlyMemory<byte> data)
    {
        _reader = new Vp8MacroblockReader(data);
        var columns = _reader.Columns;
        _luma = new Vp8Plane(MacroblockSize, columns);
        _chroma = [new Vp8Plane(MacroblockSize / 2, columns), new Vp8Plane(MacroblockSize / 2, columns)];
        _filter = new Vp8LoopFilter(_reader.Header, _luma, _chroma[0], _chroma[1], columns);
    }

    /// <summary>The image's width in pixels, from 1 to 16,383.</summary>
    public int Width => _reader.Width;

    /// <summary>The image's height in pixels, from 1 to 16,383.</summary>
    public int Height => _reader.Height;

    /// <summary>Reads the data to its end without building the picture, and throws what decoding it would.</summary>
    /// <exception cref="NotSupportedException">The data is of a version over 3.</exception>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public static void Check(ReadOnlyMemory<byte> data)
    {
        var reader = new Vp8MacroblockReader(data);
        var macroblock = new Vp8Macroblock();
        for (var row = 0; row < reader.Rows; row++)
        {
            reader.StartRow(row);
            for (var column = 0; column < reader.Columns; column++)
            {
                reader.Read(column, macroblock);
            }
        }
    }

    /// <summary>A row of luma, from 16 for black to 235 for white. The rows are asked for from the top, and the 16 before the last
    /// one asked for can be asked for again. What was given for a row holds until a lower one is asked for.</summary>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public ReadOnlySpan<byte> Luma(int row)
    {
        Finish(row / MacroblockSize);
        return _luma.Line(row)[..Width];
    }

    /// <summary>A row of blue chroma, of plane 0, or red, of plane 1, which has a sample for each 2 by 2 pixels. The rows are asked
    /// for as luma's are, with 8 to ask for again.</summary>
    /// <exception cref="InvalidDataException">The data is damaged.</exception>
    public ReadOnlySpan<byte> Chroma(int plane, int row)
    {
        Finish(row / (MacroblockSize / 2));
        return _chroma[plane].Line(row)[..((Width + 1) / 2)];
    }

    // A row of macroblocks is finished when the one after it is filtered.
    private void Finish(int row)
    {
        while (_rows < row + 2)
        {
            _luma.StartRow();
            _chroma[0].StartRow();
            _chroma[1].StartRow();
            if (_rows < _reader.Rows)
            {
                BuildRow();
            }

            _rows++;
        }
    }

    private void BuildRow()
    {
        _reader.StartRow(_rows);
        for (var column = 0; column < _reader.Columns; column++)
        {
            _reader.Read(column, _macroblock);
            _filter.Set(column, _macroblock);
            BuildLuma(column);
            BuildChroma(_chroma[0], column, 16);
            BuildChroma(_chroma[1], column, 20);
        }

        _luma.EndRow();
        _chroma[0].EndRow();
        _chroma[1].EndRow();
        _filter.Filter(_rows > 0);
    }

    private void BuildLuma(int column)
    {
        _luma.StartBlock(column);
        var block = _luma.Block.AsSpan();
        var hasSubblocks = _macroblock.HasSubblocks;
        if (hasSubblocks)
        {
            // The last subblocks of the lower rows take the samples on their upper right from above the macroblock.
            var beyond = block.Slice(1 + MacroblockSize, 4);
            for (var y = 4; y < MacroblockSize; y += 4)
            {
                beyond.CopyTo(block[((y * Vp8Plane.BlockStride) + 1 + MacroblockSize)..]);
            }
        }
        else
        {
            Vp8Prediction.Whole(block, MacroblockSize, _macroblock.Luma, _rows > 0, column > 0);
        }

        for (var i = 0; i < 16; i++)
        {
            var at = ((1 + (i / 4 * 4)) * Vp8Plane.BlockStride) + 1 + (i % 4 * 4);
            if (hasSubblocks)
            {
                Vp8Prediction.Subblock(block, at, _macroblock.Subblocks[i]);
            }

            Add(block, at, i);
        }

        _luma.EndBlock(column);
    }

    private void BuildChroma(Vp8Plane plane, int column, int firstBlock)
    {
        plane.StartBlock(column);
        Vp8Prediction.Whole(plane.Block, MacroblockSize / 2, _macroblock.Chroma, _rows > 0, column > 0);
        for (var i = 0; i < 4; i++)
        {
            Add(plane.Block, ((1 + (i / 2 * 4)) * Vp8Plane.BlockStride) + 1 + (i % 2 * 4), firstBlock + i);
        }

        plane.EndBlock(column);
    }

    // Adds what a block's coefficients give to its prediction.
    private void Add(Span<byte> samples, int at, int block)
    {
        if ((_macroblock.Coded & (1 << block)) != 0)
        {
            var coefficients = _macroblock.Coefficients.AsSpan(block * Vp8Macroblock.BlockLength, Vp8Macroblock.BlockLength);
            Vp8Transforms.AddTo(samples, at, coefficients);
        }
    }
}
