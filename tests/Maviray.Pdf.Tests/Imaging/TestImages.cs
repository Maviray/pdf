namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The test JPEGs, WebPs, GIFs, BMPs and TIFFs that <c>Imaging/Images/make_images.py</c> made with Pillow (P2.11 plan, Task 5;
/// P4.10 plan, Task 2; P4.11 plan, Task 3; P4.13 plan, Task 4). They are read from the source tree, as the test fonts are, so a
/// build needs no copy of them.
/// </summary>
internal static class TestImages
{
    private const string Folder = "tests/Maviray.Pdf.Tests/Imaging/Images";

    /// <summary>The path of <paramref name="fileName"/> in the images folder.</summary>
    public static string FilePath(string fileName)
    {
        var relative = Path.Combine(Folder, fileName);
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"'{relative}' isn't in any parent of {AppContext.BaseDirectory}.", relative);
    }

    /// <summary>The bytes of <paramref name="fileName"/>.</summary>
    public static byte[] Bytes(string fileName) => File.ReadAllBytes(FilePath(fileName));
}
