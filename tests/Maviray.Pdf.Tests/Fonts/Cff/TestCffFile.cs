namespace Maviray.Pdf.Tests.Fonts.Cff;

/// <summary>
/// A <c>CFF </c> table <see cref="TestCffBuilder"/> made, with the offset of each part, so a test can damage one part
/// in place. The parts are named "Name INDEX", "Top DICT INDEX", "Top DICT", "String INDEX", "Global Subr INDEX",
/// "CharStrings INDEX", "charset", "FDSelect", "FDArray", and for each Font DICT <c>n</c>, "Font DICT n",
/// "Private DICT n" and "local Subr INDEX n".
/// </summary>
internal sealed record TestCffFile(byte[] Data, IReadOnlyDictionary<string, int> Offsets);
