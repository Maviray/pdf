namespace Maviray.Pdf.Imaging;

/// <summary>
/// The image that a WebP file draws (spec WP-01): the only one, or an animation's first frame. It isn't decoded yet.
/// </summary>
/// <param name="Width">Its width in pixels.</param>
/// <param name="Height">Its height in pixels.</param>
/// <param name="HasAlpha">Whether it can have transparency: a lossless image's alpha bit, or a lossy one's alpha chunk.</param>
/// <param name="IsLossy">Whether it is lossy, a key frame of VP8.</param>
/// <param name="Data">Lossless data after its header, or lossy data from its first byte.</param>
/// <param name="Alpha">A lossy image's <c>ALPH</c> chunk from its first byte, or empty.</param>
internal sealed record WebPFrame(
    int Width, int Height, bool HasAlpha, bool IsLossy, ReadOnlyMemory<byte> Data, ReadOnlyMemory<byte> Alpha);
