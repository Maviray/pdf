namespace Maviray.Pdf.Imaging;

/// <summary>
/// The pages of a TIFF (spec TF-01): the directories of its chain, without the previews and the masks among them. The whole
/// chain is walked, so a file that has lost pages is damaged, whichever page is asked for. Only the pages' places are kept: a
/// document that draws a file page by page walks it once for each.
/// </summary>
internal sealed class TiffPages
{
    private const int HeaderLength = 8;
    private const int BigTiffVersion = 43;

    // What NewSubfileType says of a directory: a smaller copy of another image, or the mask of one.
    private const long Preview = 1;
    private const long Mask = 4;

    private readonly TiffBytes _file;
    private readonly List<int> _starts;

    private TiffPages(TiffBytes file, List<int> starts)
    {
        _file = file;
        _starts = starts;
    }

    /// <summary>How many there are, at least one.</summary>
    public int Count => _starts.Count;

    /// <summary>A page's directory, from 0.</summary>
    public TiffDirectory this[int index] => new(_file, _starts[index]);

    /// <summary>Finds the pages of <paramref name="file"/>, which must start with TIFF's signature.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file is a BigTIFF.</exception>
    /// <exception cref="InvalidDataException">The chain is damaged.</exception>
    public static TiffPages Read(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var bytes = new TiffBytes(file);
        if (bytes.UInt16(2) == BigTiffVersion)
        {
            throw new NotSupportedException("The TIFF is a BigTIFF, which the library doesn't read.");
        }

        if (file.Length < HeaderLength)
        {
            throw Damaged("it ends inside its header");
        }

        // Where every directory is marked as made from another image, the mark says nothing.
        var starts = Starts(bytes, withPreviews: false);
        starts = starts.Count > 0 ? starts : Starts(bytes, withPreviews: true);
        return starts.Count > 0 ? new TiffPages(bytes, starts) : throw Damaged("it has no page");
    }

    /// <summary>The error for a damaged file, with what is wrong with it.</summary>
    internal static InvalidDataException Damaged(string problem) => new($"The TIFF is damaged: {problem}.");

    // Where the directories of the chain are.
    private static List<int> Starts(TiffBytes file, bool withPreviews)
    {
        var starts = new List<int>();
        var (number, total) = (0, 0L);
        for (var start = First(file); start != 0;)
        {
            number++;
            if (start + (long)sizeof(ushort) > file.Length || start + (long)TiffDirectory.LengthOf(file.UInt16((int)start)) > file.Length)
            {
                throw Damaged($"its directory {number} runs past the end of the file");
            }

            // So that a small file can't ask for much work by naming the same bytes many times.
            var directory = new TiffDirectory(file, (int)start);
            total += directory.Length;
            if (total > file.Length)
            {
                throw Damaged(ComesBack(file, number) ? "its chain of directories comes back on itself" : "its directories overlap");
            }

            if (withPreviews || (directory.Hint(TiffTag.NewSubfileType, 0) & (Preview | Mask)) == 0)
            {
                starts.Add((int)start);
            }

            start = directory.Next;
        }

        return starts;
    }

    private static uint First(TiffBytes file) => file.UInt32(HeaderLength - sizeof(uint));

    // Whether one of the chain's first directories is in it twice. All of them lie inside the file.
    private static bool ComesBack(TiffBytes file, int count)
    {
        var (start, seen) = (First(file), new HashSet<uint>());
        for (var i = 0; i < count; i++)
        {
            if (!seen.Add(start))
            {
                return true;
            }

            start = new TiffDirectory(file, (int)start).Next;
        }

        return false;
    }
}
