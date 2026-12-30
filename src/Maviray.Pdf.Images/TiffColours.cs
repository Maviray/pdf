namespace Maviray.Pdf.Imaging;

/// <summary>What a TIFF page's samples stand for (spec TF-03), by the numbers of its <c>PhotometricInterpretation</c>.</summary>
internal enum TiffColours
{
    /// <summary>Grey, or black and white, with 0 as white.</summary>
    WhiteIsZero = 0,

    /// <summary>Grey, or black and white, with 0 as black.</summary>
    BlackIsZero = 1,

    Rgb = 2,

    /// <summary>The index of a colour in the page's palette.</summary>
    Palette = 3,

    /// <summary>Four inks, with 0 as none.</summary>
    Cmyk = 5,

    /// <summary>Luma and chroma, in a JPEG. Its decoder gives them as red, green and blue.</summary>
    YCbCr = 6,
}
