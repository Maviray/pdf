using Maviray.Pdf.Tests.Text;

namespace Maviray.Pdf.Tests.HyphenationPackage;

// THIRD-PARTY-NOTICES.md has a section for each of the package's pattern files (HY-03): the copyright, quoted from the
// file's header, its licence, and the hyph-utf8 release it comes from (P3.12 plan, rulings 1 and 9).
public sealed class NoticesTests
{
    private const string Release = "2026-02-21";
    private const string Commit = "f813b21e7f3e7f6db811cac5899423b3607ad053";
    private const string MitStart = "Permission is hereby granted, free of charge";
    private const string MitWarranty = "THE SOFTWARE IS PROVIDED \u201CAS IS\u201D";

    public static TheoryData<string, string, string[]> Sections => new()
    {
        {
            "hyph-de-1996.tex",
            "Copyright (c) 2013-2024 Stephan Hennig, Werner Lemberg, G\u00FCnter Milde, Sander van Geloven, Georg Pfeiffer, Gisbert W. Selke, Tobias Wendorf, Keno Wehr",
            [MitStart, MitWarranty]
        },
        { "hyph-en-gb.tex", "Copyright (C) 1992, 1996, 2005, 2016 Dominik Wujastyk, Graham Toal", [MitStart, MitWarranty] },
        {
            "hyph-en-us.tex",
            "Copyright (C) 1990, 2004, 2005 Gerard D.C. Kuiken",
            ["Copying and distribution of this file, with or without modification, are permitted in any medium without royalty provided the copyright notice and this notice are preserved."]
        },
        { "hyph-ru.tex", "Copyright (C) 1999-2003 Alexander I. Lebedev", ["LPPL", "1.2 or later", "https://latex-project.org/lppl/"] },
        { "hyph-tr.tex", "Copyright (C) 1987 Pierre A. MacKay, 2008, 2011 TUG", ["LPPL", "1.0 or later", "https://latex-project.org/lppl/lppl-1-0.html"] },
    };

    [Theory]
    [MemberData(nameof(Sections))]
    public void EachFileHasItsSection(string fileName, string copyright, string[] licence)
    {
        var notices = File.ReadAllText(RepositoryFiles.PathOf("THIRD-PARTY-NOTICES.md"));
        var section = Collapse(Assert.Single(notices.Split("\n## ").Skip(1), part => part.Contains($"`{fileName}`", StringComparison.Ordinal)));

        Assert.Contains(Collapse(copyright), Collapse(Header(fileName)), StringComparison.Ordinal);
        Assert.Contains(Collapse(copyright), section, StringComparison.Ordinal);
        Assert.All(licence, phrase => Assert.Contains(Collapse(phrase), section, StringComparison.Ordinal));
        Assert.Contains(Release, section, StringComparison.Ordinal);
        Assert.Contains(Commit, section, StringComparison.Ordinal);
    }

    // The file's text, as the package holds it, with each line's leading comment marks removed.
    private static string Header(string fileName)
    {
        using var resource = typeof(DefaultHyphenationPatterns).Assembly.GetManifestResourceStream(fileName)!;
        using var reader = new StreamReader(resource);
        return string.Join('\n', reader.ReadToEnd().Split('\n').Select(line => line.TrimStart('%')));
    }

    private static string Collapse(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
