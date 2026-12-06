using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fonts.Layout;

namespace Maviray.Pdf.Tests.Fonts.Layout;

// The read budget (P3 kerning, ligatures and benchmarks spec, OT-02; P3.2 plan, Task 4's ruling and the review's C1): each
// structure a reader reads pays a fixed 16 entries besides its own, so structures that overlap pay for the objects they
// keep. Two empty structures spend 32 of a budget of 20.
public sealed class ReadBudgetTests
{
    [Fact]
    public void EachCoveragePaysAFixedCost()
    {
        var budget = new ReadBudget(20);
        var empty = TestLayoutBytes.Coverage();

        CoverageTable.Read(new FontTableReader(empty, "GPOS", budget), 0);

        Assert.Throws<InvalidDataException>(() => CoverageTable.Read(new FontTableReader(empty, "GPOS", budget), 0));
        Assert.Equal(32, budget.Spent);
    }

    [Fact]
    public void EachClassDefinitionPaysAFixedCost()
    {
        var budget = new ReadBudget(20);
        var empty = TestLayoutBytes.ClassRanges();

        ClassDefinitionTable.Read(new FontTableReader(empty, "GPOS", budget), 0);

        Assert.Throws<InvalidDataException>(() => ClassDefinitionTable.Read(new FontTableReader(empty, "GPOS", budget), 0));
        Assert.Equal(32, budget.Spent);
    }
}
