using System.Buffers.Binary;
using Maviray.Pdf.Fonts;
using Maviray.Pdf.Fuzz;

namespace Maviray.Pdf.Tests.Fonts;

/// <summary>
/// Fonts are untrusted input (spec F-02): whatever the bytes, loading, every lookup and building a subset either work
/// or throw <see cref="InvalidDataException"/> or <see cref="NotSupportedException"/>, a font that loads keeps its
/// mapping contract, and a subset that builds is a readable file. These tests damage two small built fonts, one per
/// <c>cmap</c> format, in every way one truncation or one changed byte can, which is cheap and deterministic; fuzzing
/// follows in P2.
/// </summary>
public sealed class DamagedFontTests
{
    private static readonly byte[] Format4Font = new TestFontBuilder()
        .CompositeGlyph(700, new TestComponent(2, 0x0001), new TestComponent(3, 0x0008))
        .Build();

    private static readonly byte[] Format12Font = new TestFontBuilder()
        .CmapFormat12()
        .Map(0x1F600, 4)
        .CompositeGlyph(700, new TestComponent(2, 0x00C9), new TestComponent(3, 0x0040), new TestComponent(1, 0x0180))
        .CompositeGlyph(800, new TestComponent(4, 0x0002), new TestComponent(2, 0x0002))
        .Build();

    public static TheoryData<string> Fonts => new() { "format 4", "format 12" };

    [Theory]
    [MemberData(nameof(Fonts))]
    public void EveryTruncationThrowsInvalidData(string kind)
    {
        var valid = FontOf(kind);
        var end = EndOfLastTable(valid);

        for (var length = 0; length < end; length++)
        {
            var file = valid[..length];
            Assert.Throws<InvalidDataException>(() => TrueTypeFont.Load(file));
        }

        for (var length = end; length <= valid.Length; length++)
        {
            FuzzTargets.ExerciseFont(TrueTypeFont.Load(valid[..length]));
        }
    }

    [Theory]
    [MemberData(nameof(Fonts))]
    public void EveryByteChangeLoadsOrThrowsTheDocumentedExceptions(string kind)
    {
        var valid = FontOf(kind);
        var escapes = new List<string>();
        for (var offset = 0; offset < valid.Length; offset++)
        {
            foreach (var value in new byte[] { 0x00, 0x7F, 0x80, 0xFF })
            {
                var file = (byte[])valid.Clone();
                file[offset] = value;
                TrueTypeFont font;
                try
                {
                    font = TrueTypeFont.Load(file);
                }
                catch (Exception error) when (error is InvalidDataException or NotSupportedException)
                {
                    continue; // documented
                }
#pragma warning disable CA1031 // every other exception is the finding this test reports
                catch (Exception error)
                {
                    escapes.Add($"byte {offset} = 0x{value:X2}, loading: {error.GetType().Name}: {error.Message}");
                    continue;
                }

                try
                {
                    FuzzTargets.ExerciseFont(font);
                }
                catch (Exception error)
                {
                    escapes.Add($"byte {offset} = 0x{value:X2}, lookups: {error.GetType().Name}: {error.Message}");
                }
#pragma warning restore CA1031
            }
        }

        Assert.True(escapes.Count == 0, $"{escapes.Count} changes escaped. The first: {string.Join(" | ", escapes.Take(5))}");
    }

    internal static byte[] FontOf(string kind) => kind == "format 4" ? Format4Font : Format12Font;

    private static int EndOfLastTable(byte[] file)
    {
        var count = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(4));
        var end = 0;
        for (var i = 0; i < count; i++)
        {
            var record = file.AsSpan(12 + (16 * i));
            end = Math.Max(end, (int)(BinaryPrimitives.ReadUInt32BigEndian(record[8..]) + BinaryPrimitives.ReadUInt32BigEndian(record[12..])));
        }

        return end;
    }
}
