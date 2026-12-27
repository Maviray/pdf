using System.Reflection;
using System.Runtime.CompilerServices;

namespace Maviray.Pdf.Tests.FontsSystem;

// The system fonts package's rules (SF-01): it reads files and folders through the core's public API and the .NET
// runtime, with no native calls, no processes and no registry, and is safe for trimming. IsAotCompatible, in
// src/Directory.Build.props, fails the build on any trimming or AOT warning.
public sealed class SystemFontsAssemblyTests
{
    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Assembly Package = Assembly.Load("Maviray.Pdf.Fonts.System");

    [Fact]
    public void ReferencesOnlyTheCoreAndTheRuntime()
    {
        var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;

        var foreignReferences = Package.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => name != "Maviray.Pdf" && !File.Exists(Path.Combine(runtimeDirectory, name + ".dll")))
            .ToList();

        Assert.Empty(foreignReferences);
    }

    [Fact]
    public void ReferencesNoRegistryProcessOrInterop()
    {
        string[] forbidden = ["Microsoft.Win32.Registry", "System.Diagnostics.Process", "System.Runtime.InteropServices"];

        Assert.DoesNotContain(Package.GetReferencedAssemblies(), reference => forbidden.Contains(reference.Name));
    }

    // Every method of every type, nested and compiler-made ones included, so a P/Invoke can't hide in a local function
    // or a generated class.
    [Fact]
    public void CallsNoNativeCode()
    {
        var native = Package.GetTypes()
            .SelectMany(type => type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)))
            .Where(method => method.Attributes.HasFlag(MethodAttributes.PinvokeImpl))
            .Select(method => $"{method.DeclaringType}.{method.Name}")
            .ToList();

        Assert.Empty(native);
    }

    [Fact]
    public void IsMarkedTrimmable()
    {
        var isTrimmable = Package.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Any(attribute => attribute.Key == "IsTrimmable" && attribute.Value == "True");

        Assert.True(isTrimmable);
    }

    // So the package can reach only the core's public API. The images package's decoders are the core's RasterImages (IF-01).
    [Fact]
    public void TheCoreSharesItsInternalsOnlyWithItsTestsAndTheImagesPackage()
    {
        var friends = typeof(FontRegistry).Assembly.GetCustomAttributes<InternalsVisibleToAttribute>()
            .Select(attribute => attribute.AssemblyName)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["Maviray.Pdf.Fuzz", "Maviray.Pdf.Images", "Maviray.Pdf.Tests"], friends);
    }
}
