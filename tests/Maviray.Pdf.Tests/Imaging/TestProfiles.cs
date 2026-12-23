using System.Buffers.Binary;

namespace Maviray.Pdf.Tests.Imaging;

/// <summary>
/// The test colour profiles, from the Compact ICC Profiles project under CC0 1.0 (P4.2 plan, ruling 1). They are read
/// from the source tree, as the test images are, so a build needs no copy of them.
/// </summary>
internal static class TestProfiles
{
    private const string Folder = "tests/Maviray.Pdf.Tests/Imaging/Profiles";

    /// <summary>Display P3, an RGB monitor profile of version 2.1.</summary>
    public static byte[] DisplayP3V2 => Bytes("DisplayP3-v2-micro.icc");

    /// <summary>Display P3, an RGB monitor profile of version 4.2.</summary>
    public static byte[] DisplayP3V4 => Bytes("DisplayP3-v4.icc");

    /// <summary>sGrey, a grey monitor profile of version 4.2.</summary>
    public static byte[] Grey => Bytes("sGrey-v4.icc");

    /// <summary>
    /// sGrey with a linear curve: its <c>kTRC</c>, at 328, becomes a parametric curve of type 0 with gamma 1.0, of 16
    /// bytes, and its profile ID zero. A grey read through it isn't that grey read as sRGB, as one read through sGrey is.
    /// </summary>
    public static byte[] LinearGrey
    {
        get
        {
            var profile = Grey;

            // The tag table's fifth entry, at 180, is kTRC at 328, of 32 bytes; TestProfilesTests pins the file.
            if (!profile.AsSpan(180, 4).SequenceEqual("kTRC"u8))
            {
                throw new InvalidDataException("sGrey's fifth tag isn't kTRC.");
            }

            profile.AsSpan(84, 16).Clear();
            profile.AsSpan(328, 32).Clear();
            "para"u8.CopyTo(profile.AsSpan(328));
            profile[341] = 1;
            BinaryPrimitives.WriteUInt32BigEndian(profile.AsSpan(188), 16);
            return profile;
        }
    }

    /// <summary>A CMYK press profile of version 2.1, of the CGATS TR 001 condition, with a Lab connection space.</summary>
    public static byte[] Cmyk => Bytes("CGATS001Compat-v2-micro.icc");

    /// <summary>The bytes of <paramref name="fileName"/> in the profiles folder.</summary>
    public static byte[] Bytes(string fileName)
    {
        var relative = Path.Combine(Folder, fileName);
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, relative);
            if (File.Exists(candidate))
            {
                return File.ReadAllBytes(candidate);
            }
        }

        throw new FileNotFoundException($"'{relative}' isn't in any parent of {AppContext.BaseDirectory}.", relative);
    }
}
