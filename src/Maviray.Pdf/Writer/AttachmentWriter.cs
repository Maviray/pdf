using System.Globalization;
using System.Text;

namespace Maviray.Pdf.Writer;

/// <summary>
/// Writes attached files (spec E-05): for each one its stream and its file specification, the name tree of all of them,
/// which goes into the catalog's <c>/Names</c>, and the array for <c>/AF</c>, which associates them with the document. The
/// document writer sets both in the catalog, with the named destinations (P3.6 review, minor 4).
/// </summary>
internal static class AttachmentWriter
{
    private const char Replacement = '_';

    /// <param name="file">The file they are written to.</param>
    /// <param name="attachments">The attachments, in the order of <c>/AF</c>. With none, nothing is written.</param>
    /// <param name="creationDate">The document's creation date, for an attachment without a date of its own, or null.</param>
    /// <param name="names">The catalog's <c>/Names</c>, which gets <c>/EmbeddedFiles</c>.</param>
    /// <returns>The array for the catalog's <c>/AF</c>, or null without attachments.</returns>
    public static PdfArray? Write(PdfFileWriter file, IReadOnlyList<PdfAttachment> attachments, DateTimeOffset? creationDate, PdfDictionary names)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(attachments);
        ArgumentNullException.ThrowIfNull(names);
        if (attachments.Count == 0)
        {
            return null;
        }

        var specifications = new PdfReference[attachments.Count];
        for (var i = 0; i < attachments.Count; i++)
        {
            var stream = file.Write(FileStream(attachments[i], creationDate));
            specifications[i] = file.Write(FileSpecification(attachments[i], stream));
        }

        var keys = Keys(attachments);
        var tree = new PdfArray();
        foreach (var i in Enumerable.Range(0, attachments.Count).OrderBy(i => keys[i], StringComparer.Ordinal))
        {
            tree.Add(PdfString.FromText(keys[i]));
            tree.Add(specifications[i]);
        }

        names.Set(new PdfName("EmbeddedFiles"), new PdfDictionary().Set(new PdfName("Names"), tree));
        return new PdfArray([.. specifications]);
    }

    private static PdfStream FileStream(PdfAttachment attachment, DateTimeOffset? creationDate)
    {
        var parameters = new PdfDictionary().Set(PdfName.Size, new PdfInteger(attachment.Content.Length));
        if ((attachment.ModificationDate ?? creationDate) is { } date)
        {
            parameters.Set(new PdfName("ModDate"), PdfString.FromText(PdfDate.Format(date)));
        }

        var dictionary = new PdfDictionary()
            .Set(PdfName.Type, new PdfName("EmbeddedFile"))
            .Set(PdfName.Subtype, new PdfName(attachment.MimeType))
            .Set(new PdfName("Params"), parameters);
        return new PdfStream(dictionary, attachment.Content);
    }

    private static PdfDictionary FileSpecification(PdfAttachment attachment, PdfReference stream)
    {
        var specification = new PdfDictionary()
            .Set(PdfName.Type, new PdfName("Filespec"))
            .Set(new PdfName("F"), PdfString.FromText(PrintableAscii(attachment.FileName)))
            .Set(new PdfName("UF"), PdfString.FromText(attachment.FileName));
        if (attachment.Description is { } description)
        {
            specification.Set(new PdfName("Desc"), PdfString.FromText(description));
        }

        return specification
            .Set(new PdfName("AFRelationship"), NameOf(attachment.Relationship))
            .Set(new PdfName("EF"), new PdfDictionary().Set(new PdfName("F"), stream).Set(new PdfName("UF"), stream));
    }

    /// <summary>
    /// The keys of the name tree. Viewers show a file's own name and not its key. They are ASCII, because ISO 32000 sorts
    /// them by their bytes and qpdf by the text they stand for, and only in ASCII both are the same. An ASCII name is its
    /// own key, so tools that look up <c>factur-x.xml</c> find it. Another name's key is its ASCII form, with a number if
    /// that is taken.
    /// </summary>
    private static string[] Keys(IReadOnlyList<PdfAttachment> attachments)
    {
        var keys = new string[attachments.Count];
        var taken = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < keys.Length; i++)
        {
            keys[i] = PrintableAscii(attachments[i].FileName);
            if (keys[i] == attachments[i].FileName)
            {
                taken.Add(keys[i]);
            }
        }

        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < keys.Length; i++)
        {
            var plain = keys[i];
            if (plain == attachments[i].FileName)
            {
                continue;
            }

            var number = numbers.GetValueOrDefault(plain, 1);
            while (!taken.Add(keys[i]))
            {
                number++;
                keys[i] = string.Create(CultureInfo.InvariantCulture, $"{plain}-{number}");
            }

            numbers[plain] = number;
        }

        return keys;
    }

    private static string PrintableAscii(string name)
    {
        var ascii = new StringBuilder(name.Length);
        foreach (var rune in name.EnumerateRunes())
        {
            ascii.Append(rune.Value is >= 0x20 and <= 0x7E ? (char)rune.Value : Replacement);
        }

        return ascii.ToString();
    }

    private static PdfName NameOf(AttachmentRelationship relationship) => new(relationship switch
    {
        AttachmentRelationship.Source => "Source",
        AttachmentRelationship.Data => "Data",
        AttachmentRelationship.Alternative => "Alternative",
        AttachmentRelationship.Supplement => "Supplement",
        _ => "Unspecified",
    });
}
