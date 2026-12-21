using System.IO.Compression;
using System.Text;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// Puts a colour profile into an image file, as ICC.1:2004-10's Annex B.4 does for a JPEG and PNG 11.3.2.4 for a PNG
/// (P4.2 plan, ruling 9), so tests make images with profiles in memory.
/// </summary>
internal static class ProfiledImages
{
    /// <summary>
    /// <paramref name="jpeg"/> with <paramref name="profile"/> in <c>APP2</c> chunks of at most
    /// <paramref name="chunkSize"/> bytes, right after <c>SOI</c>, written in the sequence numbers of
    /// <paramref name="order"/> when it is given, and in sequence otherwise.
    /// </summary>
    public static byte[] Jpeg(byte[] jpeg, byte[] profile, int chunkSize = 65_519, int[]? order = null)
    {
        var count = Math.Max(1, (profile.Length + chunkSize - 1) / chunkSize);
        var segments = new List<byte>();
        foreach (var sequence in order ?? [.. Enumerable.Range(1, count)])
        {
            var start = (sequence - 1) * chunkSize;
            var part = profile.AsSpan(start, Math.Min(chunkSize, profile.Length - start));
            segments.AddRange(App2(IccChunk(sequence, count, part)));
        }

        return [.. jpeg.AsSpan(0, 2), .. segments, .. jpeg.AsSpan(2)];
    }

    /// <summary>
    /// <paramref name="png"/> with an <c>iCCP</c> chunk of <paramref name="profile"/> right after <c>IHDR</c>, where a PNG
    /// places it.
    /// </summary>
    public static byte[] Png(byte[] png, byte[] profile) =>
        [.. png.AsSpan(0, 33), .. TestPngBuilder.ChunkBytes("iCCP", IccpData(profile)), .. png.AsSpan(33)];

    /// <summary>
    /// An <c>iCCP</c> chunk's data: the profile's name, a zero byte, the compression method, and the profile as zlib data
    /// at the smallest size.
    /// </summary>
    public static byte[] IccpData(byte[] profile, string name = "ICC profile", byte method = 0)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.SmallestSize))
        {
            zlib.Write(profile);
        }

        return [.. Encoding.Latin1.GetBytes(name), 0, method, .. output.ToArray()];
    }

    /// <summary>An <c>ICC_PROFILE</c> chunk's payload: the identifier, the sequence number, the count and the part.</summary>
    public static byte[] IccChunk(int sequence, int count, ReadOnlySpan<byte> part) =>
        [.. "ICC_PROFILE\0"u8, (byte)sequence, (byte)count, .. part];

    // An APP2 segment holding the payload.
    private static byte[] App2(byte[] payload) =>
        [0xFF, 0xE2, (byte)((payload.Length + 2) >> 8), (byte)(payload.Length + 2), .. payload];
}
