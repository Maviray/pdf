namespace Maviray.Pdf.Imaging;

/// <summary>The fields of a TIFF's directory that are read, by the names that TIFF 6.0 gives them.</summary>
internal enum TiffTag
{
    NewSubfileType = 254,
    ImageWidth = 256,
    ImageLength = 257,
    BitsPerSample = 258,
    Compression = 259,
    PhotometricInterpretation = 262,
    FillOrder = 266,
    StripOffsets = 273,
    Orientation = 274,
    SamplesPerPixel = 277,
    RowsPerStrip = 278,
    StripByteCounts = 279,
    XResolution = 282,
    YResolution = 283,
    PlanarConfiguration = 284,
    T4Options = 292,
    ResolutionUnit = 296,
    Predictor = 317,
    ColorMap = 320,
    TileWidth = 322,
    TileLength = 323,
    TileOffsets = 324,
    TileByteCounts = 325,
    InkSet = 332,
    ExtraSamples = 338,
    SampleFormat = 339,

    /// <summary>JPEGTables, which Adobe's TIFF Technical Note 2 adds to TIFF.</summary>
    JpegTables = 347,

    /// <summary>The colour profile, which the ICC's specification adds to TIFF.</summary>
    IccProfile = 34_675,
}
