namespace Maviray.Pdf.Tests.Validation;

/// <summary>A file that readers we didn't write took out of a PDF: its name with qpdf, and its bytes with poppler.</summary>
internal sealed record EmbeddedFile(string Name, byte[] Content)
{
    /// <summary>Every attached file, in the order of the name tree. The test fails if the two readers disagree on how many
    /// there are.</summary>
    public static IReadOnlyList<EmbeddedFile> ReadAll(string path)
    {
        var names = Qpdf.AttachmentNames(path);
        var contents = Poppler.EmbeddedFiles(path);
        Assert.Equal(names.Count, contents.Count);
        return [.. names.Zip(contents, (name, content) => new EmbeddedFile(name, content))];
    }
}
