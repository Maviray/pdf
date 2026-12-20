namespace Maviray.Pdf.Fonts.Cff;

/// <summary>
/// One operator of a CFF DICT, with its operands' bytes as the font writes them and their values (P3.24 plan,
/// ruling 5). An escaped operator is <c>0x0C00 | b1</c>.
/// </summary>
internal sealed record CffDictEntry(int Operator, byte[] Operands, double[] Values);
