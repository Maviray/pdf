namespace Maviray.Pdf.Writer;

/// <summary>
/// The sRGB ICC profile of the output intent (spec E-03). It is our own: calculated once, committed as a resource, and
/// checked by a test, because calculating it here could give another last bit on another platform.
/// </summary>
internal static class SrgbProfile
{
    private const string ResourceName = "sRGB.icc";

    private static readonly Lazy<byte[]> Bytes = new(Read);

    /// <summary>The profile's bytes.</summary>
    public static ReadOnlyMemory<byte> Data => Bytes.Value;

    private static byte[] Read()
    {
        using var resource = typeof(SrgbProfile).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The assembly has no resource named {ResourceName}.");
        var bytes = new byte[resource.Length];
        resource.ReadExactly(bytes);
        return bytes;
    }
}
