using SharpFuzz;

namespace Maviray.Pdf.Fuzz;

/// <summary>
/// The harness libFuzzer runs: <c>Maviray.Pdf.Fuzz font|jpeg|png|webp|gif|bmp|tiff</c> hands each input to that target (spec IM-09).
/// An exception that escapes the target fails the run, and libFuzzer keeps the input as a finding.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length != 1 || !FuzzTargets.Names.Contains(args[0]))
        {
            Console.Error.WriteLine($"Usage: Maviray.Pdf.Fuzz {string.Join('|', FuzzTargets.Names)}");
            return 2;
        }

        var target = args[0];
        Fuzzer.LibFuzzer.Run(data => FuzzTargets.Run(target, data));
        return 0;
    }
}
