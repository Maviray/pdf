using System.Diagnostics;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// Finds a validator that is a Java program (spec E-09): its jar, which an environment variable names, and Java itself, in
/// <c>JAVA_HOME</c> or on <c>PATH</c>. A missing one skips the check, or fails it when
/// <c>MAVIRAY_PDF_REQUIRE_VALIDATORS</c> is <c>true</c>.
/// </summary>
internal static class JavaTool
{
    /// <summary>Java and the jar of <paramref name="name"/>, or skips or fails the test.</summary>
    public static (string Java, string Jar) Locate(string jarVariable, string name)
    {
        var jar = Environment.GetEnvironmentVariable(jarVariable);
        if (string.IsNullOrEmpty(jar) || !File.Exists(jar))
        {
            ExternalTool.Unavailable($"{name} is not installed. Set {jarVariable} to the path of its jar to run this check.");
            throw new UnreachableException();
        }

        if (FindJava() is not { } java)
        {
            ExternalTool.Unavailable($"{name} needs Java. Set JAVA_HOME, or put java on PATH, to run this check.");
            throw new UnreachableException();
        }

        return (java, jar);
    }

    private static string? FindJava()
    {
        var home = Environment.GetEnvironmentVariable("JAVA_HOME");
        var candidate = string.IsNullOrEmpty(home)
            ? null
            : Path.Combine(home, "bin", OperatingSystem.IsWindows() ? "java.exe" : "java");
        return File.Exists(candidate) ? candidate : ExternalTool.Find("java");
    }
}
