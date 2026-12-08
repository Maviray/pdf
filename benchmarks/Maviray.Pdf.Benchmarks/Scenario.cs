namespace Maviray.Pdf.Benchmarks;

/// <summary>The design document's four benchmark scenarios (P3 kerning, ligatures and benchmarks spec, BM-01).</summary>
public enum Scenario
{
    /// <summary>A one-page invoice.</summary>
    Invoice,

    /// <summary>A 100-page text report with headers, footers and a running page total.</summary>
    Report,

    /// <summary>A table of 5,000 rows across pages, its header repeated.</summary>
    Table,

    /// <summary>An image-heavy catalogue of 50 pages.</summary>
    Catalogue,
}
