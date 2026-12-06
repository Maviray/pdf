namespace Maviray.Pdf.Fonts;

/// <summary>
/// How many entries a table's reader may read, from the table's size (spec OT-02; P3.2 plan, Task 4's ruling). A table
/// whose offsets repeat or overlap could make its parts be read again and again, so a small table would take gigabytes;
/// every count a reader reads is spent here first, and the table is refused when its budget runs out.
/// </summary>
internal sealed class ReadBudget
{
    /// <summary>
    /// What reading one structure costs beyond its entries, for the object that holds it (the P3.2 review's C1), so
    /// structures that overlap pay for what they keep.
    /// </summary>
    public const int Structure = 16;

    private long _spent;

    public ReadBudget(long allowance) => Allowance = allowance;

    /// <summary>The entries a table may read.</summary>
    public long Allowance { get; }

    /// <summary>The entries read so far.</summary>
    public long Spent => _spent;

    /// <summary>A budget for a table of <paramref name="tableLength"/> bytes: four entries for each byte, and 4,096 more.</summary>
    public static ReadBudget For(int tableLength) => new((4L * tableLength) + 4096);

    /// <summary>Spends <paramref name="entries"/>, and says whether the budget still holds.</summary>
    public bool TrySpend(long entries)
    {
        _spent += entries;
        return _spent <= Allowance;
    }
}
