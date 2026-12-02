using System.Buffers.Binary;
using System.Text;

namespace Maviray.Pdf.Tests.Writer;

/// <summary>
/// Calculates the sRGB profile (spec E-03): an ICC 2.1 matrix profile of class <c>mntr</c>, with the sRGB colorants
/// adapted to D50 and one curve of 1,024 points, which the three channels share.
/// </summary>
internal static class SrgbProfileCalculator
{
    private const int CurvePoints = 1024;

    public static byte[] Calculate()
    {
        (string Signature, byte[] Data)[] tags =
        [
            ("desc", Description("sRGB IEC61966-2.1")),
            ("cprt", Text("No copyright, use freely")),
            ("wtpt", Xyz(0.9642, 1, 0.8249)),
            ("rXYZ", Xyz(0.43607, 0.22249, 0.01392)),
            ("gXYZ", Xyz(0.38515, 0.71687, 0.09708)),
            ("bXYZ", Xyz(0.14307, 0.06061, 0.71410)),
            ("rTRC", Curve()),
            ("gTRC", []), // the same data as rTRC
            ("bTRC", []),
        ];

        var table = new List<byte>();
        var data = new List<byte>();
        var start = 128 + 4 + (12 * tags.Length);
        var (offset, length) = (0, 0);
        foreach (var (signature, bytes) in tags)
        {
            if (bytes.Length > 0)
            {
                (offset, length) = (start + data.Count, bytes.Length);
                data.AddRange(bytes);
                data.AddRange(new byte[(4 - (bytes.Length % 4)) % 4]);
            }

            table.AddRange([.. Encoding.ASCII.GetBytes(signature), .. Integer(offset), .. Integer(length)]);
        }

        return [.. Header(start + data.Count), .. Integer(tags.Length), .. table, .. data];
    }

    private static byte[] Header(int size)
    {
        byte[] used =
        [
            .. Integer(size),
            .. Integer(0),
            .. Integer(0x02100000),
            .. "mntrRGB XYZ "u8,
            .. Short(2026), .. Short(1), .. Short(1), .. Short(0), .. Short(0), .. Short(0),
            .. "acsp"u8,
            .. new byte[28],
            .. Fixed(0.9642), .. Fixed(1), .. Fixed(0.8249),
        ];
        return [.. used, .. new byte[128 - used.Length]];
    }

    private static byte[] Description(string text) =>
        [.. "desc"u8, .. Integer(0), .. Integer(text.Length + 1), .. Encoding.ASCII.GetBytes(text), 0, .. new byte[78]];

    private static byte[] Text(string text) => [.. "text"u8, .. Integer(0), .. Encoding.ASCII.GetBytes(text), 0];

    private static byte[] Xyz(double x, double y, double z) => [.. "XYZ "u8, .. Integer(0), .. Fixed(x), .. Fixed(y), .. Fixed(z)];

    private static byte[] Curve()
    {
        var points = Enumerable.Range(0, CurvePoints).Select(i => Transfer(i / (double)(CurvePoints - 1)));
        return [.. "curv"u8, .. Integer(0), .. Integer(CurvePoints), .. points.SelectMany(value => Short((int)Math.Round(value * 65535)))];
    }

    // The sRGB transfer function, from the encoded value to the linear one.
    private static double Transfer(double value) =>
        value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);

    private static byte[] Fixed(double value) => Integer((int)Math.Round(value * 65536));

    private static byte[] Integer(int value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        return bytes;
    }

    private static byte[] Short(int value)
    {
        var bytes = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, checked((ushort)value));
        return bytes;
    }
}
