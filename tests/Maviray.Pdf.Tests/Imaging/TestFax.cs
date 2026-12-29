namespace Maviray.Pdf.Tests.Imaging;

/// <summary>One of the ways that a TIFF holds fax data (P4.14 plan, Task 1).</summary>
/// <param name="Compression">2 for modified Huffman, 3 for Group 3 and 4 for Group 4.</param>
/// <param name="TwoDimensional">Whether Group 3's rows but each fourth are coded by the row above.</param>
/// <param name="Fill">Whether Group 3's line ends end at a byte.</param>
/// <param name="LineEnds">Whether Group 3's rows start with a line end.</param>
/// <param name="Ends">Whether the data states its end after the last row.</param>
/// <param name="Turned">Whether the first bit is the lowest of its byte, as <c>FillOrder</c> 2 has it.</param>
internal sealed record TestFax(
    int Compression, bool TwoDimensional = false, bool Fill = false, bool LineEnds = true, bool Ends = true, bool Turned = false)
{
    /// <summary>Every way, with the bits in one order.</summary>
    public static IReadOnlyDictionary<string, TestFax> Kinds { get; } = new Dictionary<string, TestFax>
    {
        ["huffman"] = new(2),
        ["group 3"] = new(3),
        ["group 3, no end"] = new(3, Ends: false),
        ["group 3, fill"] = new(3, Fill: true),
        ["group 3, no line ends"] = new(3, LineEnds: false, Ends: false),
        ["group 3, two dimensions"] = new(3, TwoDimensional: true),
        ["group 3, two dimensions, fill, no end"] = new(3, TwoDimensional: true, Fill: true, Ends: false),
        ["group 4"] = new(4),
        ["group 4, no end"] = new(4, Ends: false),
    };

    /// <summary>What its <c>T4Options</c> say.</summary>
    public int Options => (TwoDimensional ? 1 : 0) + (Fill ? 4 : 0);
}
