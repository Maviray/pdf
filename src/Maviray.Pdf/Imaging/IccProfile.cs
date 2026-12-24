using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Maviray.Pdf.Imaging;

/// <summary>
/// A colour profile an image carries (spec IC-01), checked as IC-02 asks before it is used: no larger than 16 MiB, its
/// header whole and of version 2 or 4, its class one an image's profile may have, its connection space XYZ or Lab, its
/// colour space the image's, and its tag table and every tag within its bytes (ICC.1:2004-10, 7.2 and 7.3). It must
/// also have the tags that draw its colours, each of a type ICC.1 allows for it (IC-06): <c>A2B0</c>, which decides when
/// it is there, or else <c>kTRC</c> for grey and the matrix and curves for RGB. Only a tag's type is read.
/// </summary>
internal sealed class IccProfile
{
    /// <summary>The largest profile used, in bytes: 16 MiB.</summary>
    internal const int MaxLength = 16_777_216;

    private const int HeaderLength = 128;
    private const int TagTableStart = HeaderLength + 4;
    private const int TagEntryLength = 12;

    // The tags that draw grey and RGB colours without A2B0 (spec IC-06), each list in the order their absence is named,
    // with whether each is a column of the matrix, of type XYZ, or a curve, of type curv or para.
    private static readonly (string Name, bool Matrix)[] GreyTags = [("kTRC", false)];
    private static readonly (string Name, bool Matrix)[] RgbTags =
        [("rXYZ", true), ("gXYZ", true), ("bXYZ", true), ("rTRC", false), ("gTRC", false), ("bTRC", false)];

    // Every tag IC-06 reads, A2B0 and those above, each found here by its name, so their order doesn't matter.
    private static readonly string[] ColourTagNames =
        ["A2B0", .. GreyTags.Select(tag => tag.Name), .. RgbTags.Select(tag => tag.Name)];
    private static readonly byte[][] ColourTags = [.. ColourTagNames.Select(Encoding.ASCII.GetBytes)];

    private IccProfile(byte[] bytes, int components)
    {
        Bytes = bytes;
        Digest = Convert.ToHexStringLower(SHA256.HashData(bytes));
        Components = components;
    }

    /// <summary>The profile's bytes, as the file holds them.</summary>
    public ReadOnlyMemory<byte> Bytes { get; }

    /// <summary>The bytes' SHA-256, in lowercase hex. Images with the same profile share one copy of it (IC-03).</summary>
    public string Digest { get; }

    /// <summary>The number of colour components: 1, 3 or 4.</summary>
    public int Components { get; }

    /// <summary>Checks <paramref name="bytes"/> as the profile of an image with <paramref name="components"/> colour
    /// components.</summary>
    /// <param name="bytes">The profile's bytes, which the profile keeps.</param>
    /// <param name="components">The image's colour components: 1, 3 or 4.</param>
    /// <param name="problem">Why the profile can't be used, or null when it can.</param>
    /// <returns>The profile, or null when it can't be used.</returns>
    public static IccProfile? Check(byte[] bytes, int components, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (components is not (1 or 3 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(components), components, "An image has 1, 3 or 4 colour components.");
        }

        problem = Problem(bytes, components);
        return problem is null ? new IccProfile(bytes, components) : null;
    }

    private static string? Problem(ReadOnlySpan<byte> bytes, int components)
    {
        if (bytes.Length > MaxLength)
        {
            return "the profile is larger than 16 MiB";
        }

        if (bytes.Length < TagTableStart)
        {
            return "the profile is damaged: it is shorter than 132 bytes";
        }

        var size = BinaryPrimitives.ReadUInt32BigEndian(bytes);
        if (size != bytes.Length)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"the profile is damaged: its header gives a size of {size:N0} bytes, and it holds {bytes.Length:N0}");
        }

        if (!bytes.Slice(36, 4).SequenceEqual("acsp"u8))
        {
            return "the profile is damaged: it has no 'acsp' signature";
        }

        if (bytes[8] is not (2 or 4))
        {
            return string.Create(CultureInfo.InvariantCulture, $"the profile is of version {bytes[8]}, and PDF reads 2 and 4");
        }

        var profileClass = bytes.Slice(12, 4);
        if (!profileClass.SequenceEqual("scnr"u8) && !profileClass.SequenceEqual("mntr"u8)
            && !profileClass.SequenceEqual("prtr"u8) && !profileClass.SequenceEqual("spac"u8))
        {
            return $"the profile is of class {Signature(profileClass)}, and an image's must be scnr, mntr, prtr or spac";
        }

        var connection = bytes.Slice(20, 4);
        if (!connection.SequenceEqual("XYZ "u8) && !connection.SequenceEqual("Lab "u8))
        {
            return $"the profile's connection space is {Signature(connection)}, not XYZ or Lab";
        }

        var space = bytes.Slice(16, 4);
        var expected = components switch
        {
            1 => "GRAY"u8,
            3 => "RGB "u8,
            _ => "CMYK"u8,
        };
        if (!space.SequenceEqual(expected))
        {
            return $"the profile is for {SpaceName(space)} colours, and the image's are {SpaceName(expected)}";
        }

        long count = BinaryPrimitives.ReadUInt32BigEndian(bytes[HeaderLength..]);
        if (TagTableStart + (count * TagEntryLength) > bytes.Length)
        {
            return "the profile is damaged: its tag table runs past its end";
        }

        for (var entry = TagTableStart; entry < TagTableStart + (count * TagEntryLength); entry += TagEntryLength)
        {
            long offset = BinaryPrimitives.ReadUInt32BigEndian(bytes[(entry + 4)..]);
            long length = BinaryPrimitives.ReadUInt32BigEndian(bytes[(entry + 8)..]);
            if (offset + length > bytes.Length)
            {
                return $"the profile is damaged: its tag {Signature(bytes.Slice(entry, 4))} runs past its end";
            }
        }

        return ColourTagsProblem(bytes, count, components);
    }

    // IC-06, after every check of IC-02, so each tag lies within the profile (P4.5 plan, rulings 1 to 5). A2B0, when
    // the table has one, alone decides; without it, grey needs kTRC and RGB its matrix and curves, and CMYK has no other
    // way. Only the first entry of a signature counts.
    private static string? ColourTagsProblem(ReadOnlySpan<byte> bytes, long count, int components)
    {
        Span<int> entries = stackalloc int[ColourTags.Length];
        for (var entry = TagTableStart; entry < TagTableStart + (count * TagEntryLength); entry += TagEntryLength)
        {
            var slot = SlotOf(bytes.Slice(entry, 4));
            if (slot >= 0 && entries[slot] == 0)
            {
                entries[slot] = entry;
            }
        }

        var a2b0 = entries[Array.IndexOf(ColourTagNames, "A2B0")];
        if (a2b0 != 0)
        {
            var type = TypeOf(bytes, a2b0);
            return type.IsEmpty ? "the profile's 'A2B0' tag is too short to hold its type"
                : type.SequenceEqual("mft1"u8) || type.SequenceEqual("mft2"u8) || type.SequenceEqual("mAB "u8) ? null
                : $"the profile's 'A2B0' tag is of type {Signature(type)}, not 'mft1', 'mft2' or 'mAB'";
        }

        if (components == 4)
        {
            return "the profile has no 'A2B0' tag to draw its colours";
        }

        foreach (var (name, matrix) in components == 1 ? GreyTags : RgbTags)
        {
            var entry = entries[Array.IndexOf(ColourTagNames, name)];
            if (entry == 0)
            {
                return $"the profile has no '{name}' tag, and no 'A2B0' tag, to draw its colours";
            }

            var type = TypeOf(bytes, entry);
            if (type.IsEmpty)
            {
                return $"the profile's '{name}' tag is too short to hold its type, and it has no 'A2B0' tag";
            }

            var allowed = matrix ? type.SequenceEqual("XYZ "u8) : type.SequenceEqual("curv"u8) || type.SequenceEqual("para"u8);
            if (!allowed)
            {
                var types = matrix ? "'XYZ'" : "'curv' or 'para'";
                return $"the profile's '{name}' tag is of type {Signature(type)}, not {types}, and it has no 'A2B0' tag";
            }
        }

        return null;
    }

    // Where a signature is in ColourTags, or -1.
    private static int SlotOf(ReadOnlySpan<byte> signature)
    {
        for (var slot = 0; slot < ColourTags.Length; slot++)
        {
            if (signature.SequenceEqual(ColourTags[slot]))
            {
                return slot;
            }
        }

        return -1;
    }

    // A tag's type, its first 4 bytes, or nothing when it is shorter (P4.5 plan, ruling 5). IC-02 has checked that the
    // tag lies within the profile, so its offset fits in an int.
    private static ReadOnlySpan<byte> TypeOf(ReadOnlySpan<byte> bytes, int entry)
    {
        var offset = (int)BinaryPrimitives.ReadUInt32BigEndian(bytes[(entry + 4)..]);
        var size = BinaryPrimitives.ReadUInt32BigEndian(bytes[(entry + 8)..]);
        return size < 4 ? default : bytes.Slice(offset, 4);
    }

    // A colour space as a person names it: grey, RGB or CMYK, or its signature.
    private static string SpaceName(ReadOnlySpan<byte> space) =>
        space.SequenceEqual("GRAY"u8) ? "grey"
        : space.SequenceEqual("RGB "u8) ? "RGB"
        : space.SequenceEqual("CMYK"u8) ? "CMYK"
        : Signature(space);

    // A signature in quotes, without its trailing spaces, when it is printable ASCII with no quote and more than spaces;
    // otherwise its four bytes in hex, so that it never reads as '' or breaks its quotes.
    private static string Signature(ReadOnlySpan<byte> signature)
    {
        var text = signature.TrimEnd((byte)' ');
        return text.IsEmpty || text.ContainsAnyExceptInRange((byte)0x20, (byte)0x7E) || text.Contains((byte)'\'')
            ? "0x" + Convert.ToHexString(signature)
            : "'" + Encoding.ASCII.GetString(text) + "'";
    }
}
