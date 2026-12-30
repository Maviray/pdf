using System.Runtime.CompilerServices;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Registers the images package before any test runs, so that no test's result depends on another's (P4.10 plan, ruling 3).
/// <see cref="ImageFormatsTests"/> has the core without the package, in a second copy.
/// </summary>
internal static class RegisteredImageFormats
{
    [ModuleInitializer]
    internal static void Register() => ImageFormats.Register();
}
