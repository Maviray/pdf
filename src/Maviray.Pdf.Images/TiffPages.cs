namespace Maviray.Pdf.Imaging;

/// <summary>
/// The pages of a TIFF (spec TF-01): the directories of its chain, without the previews and the masks among them. The whole
/// chain is walked, so a file that has lost pages is damaged, whichever page is asked for.
/// </summary>
internal static class TiffPages
{
    private const int HeaderLength = 8;
    private const int BigTiffVersion = 43;

    // What NewSubfileType says of a directory: a smaller copy of another image, or the mask of one.
    private const long Preview = 1;
    private const long Mask = 4;

    /// <summary>The directories of the pages of <paramref name="file"/>, which must start with TIFF's signature.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="file"/> is null.</exception>
    /// <exception cref="NotSupportedException">The file is a BigTIFF.</exception>
    /// <exception cref="InvalidDataException">The chain is damaged.</exception>
    public static IReadOnlyList<TiffDirectory> Read(byte[] file)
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

        var directories = Directories(bytes);
        var pages = directories.Where(directory => (directory.Hint(TiffTag.NewSubfileType, 0) & (Preview | Mask)) == 0).ToList();

        // Where every directory is marked as made from another image, the mark says nothing.
        return pages.Count > 0 ? pages : directories.Count > 0 ? directories : throw Damaged("it has no page");
    }

    /// <summary>The error for a damaged file, with what is wrong with it.</summary>
    internal static InvalidDataException Damaged(string problem) => new($"The TIFF is damaged: {problem}.");

    private static List<TiffDirectory> Directories(TiffBytes file)
    {
        var directories = new List<TiffDirectory>();
        var starts = new HashSet<uint>();
        var total = 0L;
        for (var start = file.UInt32(HeaderLength - 4); start != 0;)
        {
            if (!starts.Add(start))
            {
                throw Damaged("its chain of directories comes back on itself");
            }

            var count = start + 2L <= file.Length ? file.UInt16((int)start) : int.MaxValue;
            var length = count == int.MaxValue ? long.MaxValue - start : TiffDirectory.Length(count);
            if (start + length > file.Length)
            {
                throw Damaged($"its directory {directories.Count + 1} runs past the end of the file");
            }

            // So that a small file can't ask for much work by naming the same bytes many times.
            total += length;
            if (total > file.Length)
            {
                throw Damaged("its directories overlap");
            }

            directories.Add(new TiffDirectory(file, (int)start + 2, count));
            start = file.UInt32((int)(start + length - 4));
        }

        return directories;
    }
}
