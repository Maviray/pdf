using Maviray.Pdf.Writer;

namespace Maviray.Pdf.Tests.Validation;

/// <summary>
/// The version of a build that sets none, as pull requests and local runs build. Every PDF's <c>/Producer</c> and XMP name
/// the version, so a file's bytes, and a hash pinned from them, hold only for a build of this version. The publish
/// workflow builds with the release's version, and writes other bytes (issue #147). So does the build workflow's job that
/// tests a pull request into <c>main</c> as a release build.
/// </summary>
internal static class DevelopmentBuild
{
    /// <summary>The version a build that sets none gets.</summary>
    public const string Version = "0.0.0-dev";

    /// <summary>Skips a test that pins a file's hash, unless this build's version is <see cref="Version"/>.</summary>
    public static void SkipUnless() =>
        Assert.SkipWhen(
            PackageVersion.Value != Version,
            $"The pinned hash is of a development build's bytes, whose producer is 'Maviray.Pdf {Version}', and this build's is '{PdfDocumentInfo.Producer}'.");
}
