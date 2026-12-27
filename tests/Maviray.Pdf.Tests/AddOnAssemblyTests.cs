using System.Reflection;
using System.Runtime.CompilerServices;

namespace Maviray.Pdf.Tests;

// The rules of the packages that hold code of their own, system fonts (SF-01) and images (IF-01): they need nothing but the
// core and the .NET runtime, with no native calls, no processes and no registry, and are safe for trimming. IsAotCompatible,
// in src/Directory.Build.props, fails the build on any trimming or AOT warning.
public sealed class AddOnAssemblyTests
{
    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    public static TheoryData<string> Packages => ["Maviray.Pdf.Fonts.System", "Maviray.Pdf.Images"];

    [Theory]
    [MemberData(nameof(Packages))]
    public void ReferencesOnlyTheCoreAndTheRuntime(string package)
    {
        var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;

        var foreignReferences = Assembly.Load(package).GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name != "Maviray.Pdf" && !File.Exists(Path.Combine(runtimeDirectory, name + ".dll")))
            .ToList();

        Assert.Empty(foreignReferences);
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public void ReferencesNoRegistryProcessOrInterop(string package)
    {
        string[] forbidden = ["Microsoft.Win32.Registry", "System.Diagnostics.Process", "System.Runtime.InteropServices"];

        Assert.DoesNotContain(Assembly.Load(package).GetReferencedAssemblies(), reference => forbidden.Contains(reference.Name));
    }

    // Every method of every type, nested and compiler-made ones included, so a P/Invoke can't hide in a local function
    // or a generated class.
    [Theory]
    [MemberData(nameof(Packages))]
    public void CallsNoNativeCode(string package)
    {
        var native = Assembly.Load(package).GetTypes()
            .SelectMany(type => type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)))
            .Where(method => method.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
            .Select(method => $"{method.DeclaringType}.{method.Name}")
            .ToList();

        Assert.Empty(native);
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public void IsMarkedTrimmable(string package)
    {
        var isTrimmable = Assembly.Load(package).GetCustomAttributes<AssemblyMetadataAttribute>()
            .Any(attribute => attribute.Key == "IsTrimmable" && attribute.Value == "True");

        Assert.True(isTrimmable);
    }

    // So the system fonts package can reach only the core's public API. The images package's decoders are the core's
    // RasterImages, and it registers them with the core (IF-01).
    [Fact]
    public void TheCoreSharesItsInternalsOnlyWithItsTestsAndTheImagesPackage()
    {
        var friends = typeof(FontRegistry).Assembly.GetCustomAttributes<InternalsVisibleToAttribute>()
            .Select(attribute => attribute.AssemblyName)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["Maviray.Pdf.Fuzz", "Maviray.Pdf.Images", "Maviray.Pdf.Tests"], friends);
    }
}
