namespace Maviray.Pdf.Tests.Imaging;

/// <summary>What a VP8 frame's header says of its segments (RFC 6386, section 9.3).</summary>
/// <param name="Absolute">Whether their values replace the frame's, or are added to them.</param>
/// <param name="Quantizers">The four quantizer indices, or null where the header has no values.</param>
/// <param name="FilterLevels">The four levels of the loop filter, or null where the header has no values.</param>
/// <param name="Probabilities">The three probabilities that the macroblocks' segments are written by, each null where the
/// header leaves it out, or null where the macroblocks don't say their segments.</param>
internal sealed record TestVp8Segments(bool Absolute, int[]? Quantizers, int[]? FilterLevels, int?[]? Probabilities);
