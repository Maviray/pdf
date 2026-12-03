namespace Maviray.Pdf.Imaging;

/// <summary>
/// What an Exif block says about drawing its image: the orientation, from 1 to 8, and the resolution in pixels per inch
/// of each stored axis, when it gives one in an absolute unit.
/// </summary>
internal readonly record struct ExifData(int Orientation, double? HorizontalResolution, double? VerticalResolution);
