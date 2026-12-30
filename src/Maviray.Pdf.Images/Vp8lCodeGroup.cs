namespace Maviray.Pdf.Imaging;

/// <summary>
/// The five prefix codes that some of an image's blocks are read with (RFC 9649, section 3.7.2): green, which also has the
/// lengths of copies and the colour cache's codes; red, blue and alpha; and the distances of copies.
/// </summary>
internal sealed class Vp8lCodeGroup
{
    /// <summary>The symbols of a colour: its values.</summary>
    internal const int Values = 256;

    /// <summary>Green's symbols before those of the colour cache: its values and the lengths of copies.</summary>
    internal const int ValuesAndLengths = Values + 24;

    /// <summary>The most symbols a code has: green's, with the largest colour cache.</summary>
    internal const int MostSymbols = ValuesAndLengths + (1 << Vp8lPixels.MostCacheBits);

    private const int Distances = 40;

    /// <summary>Reads the codes, for a colour cache of <paramref name="cacheLength"/> pixels.</summary>
    /// <exception cref="InvalidDataException">One of them is damaged.</exception>
    public Vp8lCodeGroup(Vp8lBitReader bits, int cacheLength)
    {
        Green = Vp8lCode.ReadCode(bits, ValuesAndLengths + cacheLength);
        Red = Vp8lCode.ReadCode(bits, Values);
        Blue = Vp8lCode.ReadCode(bits, Values);
        Alpha = Vp8lCode.ReadCode(bits, Values);
        Distance = Vp8lCode.ReadCode(bits, Distances);
        if (Green.OnlySymbol is { } green && green < Values
            && Red.OnlySymbol is { } red && Blue.OnlySymbol is { } blue && Alpha.OnlySymbol is { } alpha)
        {
            OnlyPixel = Pixel(alpha, red, green, blue);
        }
    }

    public Vp8lCode Green { get; }

    public Vp8lCode Red { get; }

    public Vp8lCode Blue { get; }

    public Vp8lCode Alpha { get; }

    public Vp8lCode Distance { get; }

    /// <summary>The pixel that all are which these codes give, where they take no bits, or null.</summary>
    public uint? OnlyPixel { get; }

    /// <summary>About how many bytes of memory the codes take.</summary>
    public int Size => Green.Size + Red.Size + Blue.Size + Alpha.Size + Distance.Size;

    /// <summary>A pixel of its four values, with alpha in the highest byte.</summary>
    public static uint Pixel(int alpha, int red, int green, int blue) =>
        ((uint)alpha << 24) | ((uint)red << 16) | ((uint)green << 8) | (uint)blue;
}
