namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// An operand on a Type 2 program's stack (P3.24 plan, ruling 11): where its bytes lie in the <c>CFF </c> table, so it
/// can be copied as the source writes it, and its value in 1/65536 units.
/// </summary>
/// <param name="Offset">The position of its first byte in the table.</param>
/// <param name="Length">Its bytes: 1 to 3 for the integer forms, and 5 for 16.16.</param>
/// <param name="Units">Its value in 1/65536 units.</param>
internal readonly record struct CharStringOperand(int Offset, int Length, long Units)
{
    /// <summary>Whether it is in one of Type 2's integer forms, rather than 16.16.</summary>
    public bool IsInteger => Length != 5;
}
