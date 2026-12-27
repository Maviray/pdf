namespace Maviray.Pdf.Imaging;

/// <summary>What a JPEG's components hold, and so how its samples become the colours a viewer draws (spec JD-02).</summary>
internal enum JpegColours
{
    /// <summary>Grey, RGB, or CMYK as the file stores it, inverted as Adobe's is: nothing is converted.</summary>
    AsStored,

    /// <summary>Y, Cb and Cr, converted to RGB.</summary>
    YCbCr,

    /// <summary>Y, Cb and Cr that give the inverted C, M and Y, and K as stored.</summary>
    Ycck,
}
